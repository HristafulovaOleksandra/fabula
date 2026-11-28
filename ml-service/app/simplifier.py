from dataclasses import dataclass

import torch
from nltk.corpus import wordnet
from transformers import AutoModelForMaskedLM, AutoTokenizer
from wordfreq import zipf_frequency

from . import settings
from fabula_features import CefrLexicon

WORDNET_POS = {"NOUN": ["n"], "VERB": ["v"], "ADJ": ["a", "s"], "ADV": ["r"]}


@dataclass
class Candidate:
    text: str
    relation: str
    probability: float
    from_model: bool


class ContextualSimplifier:
    def __init__(self, lexicon: CefrLexicon) -> None:
        self.lexicon = lexicon
        self.tokenizer = AutoTokenizer.from_pretrained(settings.SIMPLER_MODEL)
        self.model = AutoModelForMaskedLM.from_pretrained(settings.SIMPLER_MODEL).eval()

    def simpler(self, sentence: str, start: int, end: int, lemma: str, spacy_pos: str, target_index: int) -> list[str]:
        related = self.related(lemma, spacy_pos)
        if not related:
            return []
        predicted = self.predict(sentence, start, end, spacy_pos)
        min_zipf = max(settings.MIN_SIMPLER_ZIPF, zipf_frequency(lemma, "en"))
        candidates = []
        for phrase, relation in related.items():
            level = self.phrase_level(phrase, spacy_pos)
            if level is None or min(level, 4) > target_index or zipf_frequency(phrase, "en") < min_zipf:
                continue
            if phrase in predicted:
                form, probability = predicted[phrase]
                if probability >= settings.SIMPLER_MIN_PROBABILITY:
                    candidates.append(Candidate(form, relation, probability, True))
            elif relation == "synonym" and spacy_pos == "VERB" and " " in phrase:
                candidates.append(Candidate(phrase, relation, 0.0, False))
        if not candidates:
            return []
        similarities = self.similarities(sentence, start, end, [candidate.text for candidate in candidates])
        kept = [
            (candidate, similarity)
            for candidate, similarity in zip(candidates, similarities)
            if similarity >= (settings.SIMPLER_MIN_SIMILARITY if candidate.from_model else settings.SIMPLER_PHRASE_MIN_SIMILARITY)
        ]
        kept.sort(key=lambda item: -item[1])
        result: list[str] = []
        for candidate, _ in kept:
            if candidate.text not in result:
                result.append(candidate.text)
        return result[: settings.MAX_SIMPLER_WORDS]

    def related(self, lemma: str, spacy_pos: str) -> dict[str, str]:
        found: dict[str, str] = {}
        for pos in WORDNET_POS.get(spacy_pos, []):
            for synset in wordnet.synsets(lemma, pos=pos)[: settings.SIMPLER_WORD_SENSES]:
                groups = [([synset], "synonym"), (synset.similar_tos() + synset.also_sees(), "similar"), (synset.hypernyms(), "broader")]
                for synsets, relation in groups:
                    for related_synset in synsets:
                        for name in related_synset.lemma_names():
                            phrase = name.lower().replace("_", " ")
                            if phrase == lemma or "-" in phrase or len(phrase.split()) > settings.MAX_SIMPLER_PARTS:
                                continue
                            if relation == "synonym" and related_synset not in wordnet.synsets(name, pos=related_synset.pos())[: settings.SIMPLER_MAIN_SENSES]:
                                continue
                            found.setdefault(phrase, relation)
        return found

    def phrase_level(self, phrase: str, spacy_pos: str) -> int | None:
        parts = phrase.split()
        levels = [self.lexicon.level_of(part, part, spacy_pos if index == 0 else "ADP") for index, part in enumerate(parts)]
        return None if any(level is None for level in levels) else max(levels)

    def base_form(self, word: str, spacy_pos: str) -> str:
        for pos in WORDNET_POS.get(spacy_pos, []):
            base = wordnet.morphy(word, pos)
            if base:
                return base
        return word

    @torch.inference_mode()
    def predict(self, sentence: str, start: int, end: int, spacy_pos: str) -> dict[str, tuple[str, float]]:
        masked = sentence[:start] + self.tokenizer.mask_token + sentence[end:]
        encoded = self.tokenizer(sentence, masked, return_tensors="pt", truncation=True, max_length=settings.SIMPLER_MAX_TOKENS)
        positions = (encoded["input_ids"][0] == self.tokenizer.mask_token_id).nonzero()
        if len(positions) == 0:
            return {}
        logits = self.model(**encoded).logits[0, positions[0, 0]]
        top = logits.softmax(-1).topk(settings.SIMPLER_TOP_K)
        predicted: dict[str, tuple[str, float]] = {}
        for probability, token_id in zip(top.values.tolist(), top.indices.tolist()):
            word = self.tokenizer.convert_ids_to_tokens(token_id)
            if not word.isalpha():
                continue
            base = self.base_form(word, spacy_pos)
            form, total = predicted.get(base, (word, 0.0))
            predicted[base] = (form, total + probability)
        return predicted

    @torch.inference_mode()
    def similarities(self, sentence: str, start: int, end: int, replacements: list[str]) -> list[float]:
        texts = [sentence] + [sentence[:start] + replacement + sentence[end:] for replacement in replacements]
        spans = [(start, end)] + [(start, start + len(replacement)) for replacement in replacements]
        encoded = self.tokenizer(
            texts, return_tensors="pt", padding=True, truncation=True, max_length=settings.SIMPLER_MAX_TOKENS, return_offsets_mapping=True
        )
        offsets = encoded.pop("offset_mapping")
        hidden = self.model.base_model(**encoded).last_hidden_state
        vectors = []
        for row, (span_start, span_end) in enumerate(spans):
            pieces = [index for index, (a, b) in enumerate(offsets[row].tolist()) if b > a and a >= span_start and b <= span_end]
            vectors.append(hidden[row, pieces].mean(0) if pieces else hidden[row, 0])
        stacked = torch.stack(vectors)
        return torch.nn.functional.cosine_similarity(stacked[1:], stacked[0:1]).tolist()
