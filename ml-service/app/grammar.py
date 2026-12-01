import csv
from dataclasses import dataclass, field

import torch
from spacy.tokens import Doc
from transformers import AutoTokenizer

from . import settings
from .normalize import normalize_apostrophes
from fabula_grammar import TAG_TITLES, from_spacy, tag_words
from fabula_grammar_transformer import GrammarTagger

UNCERTAIN_TAGS = frozenset({"passive", "relative_clauses"})


@dataclass
class GrammarHit:
    tag: str
    probability: float
    spans: list[tuple[int, int]] = field(default_factory=list)
    uncertain: bool = False
    has_example: bool = True


class GrammarModel:
    def __init__(self) -> None:
        checkpoint = torch.load(settings.GRAMMAR_MODEL_FILE, map_location="cpu", weights_only=False)
        self.tags: list[str] = checkpoint["tags"]
        self.thresholds: list[float] = checkpoint["thresholds"]
        self.max_length: int = checkpoint["max_length"]
        self.name = f"G2v2-seed{checkpoint['seed']}"
        self.tokenizer = AutoTokenizer.from_pretrained(checkpoint["model_name"])
        self.model = GrammarTagger(checkpoint["model_name"], len(self.tags))
        self.model.load_state_dict({key: value.float() if value.is_floating_point() else value for key, value in checkpoint["state"].items()})
        self.model.eval()

    def base_rates(self) -> dict[str, float]:
        with open(settings.GRAMMAR_BASE_RATES_FILE, encoding="utf-8") as handle:
            rows = {row["Тег"]: float(row["13 118 реплік"]) for row in csv.DictReader(handle)}
        return {tag: round(rows[TAG_TITLES[tag]], 4) for tag in self.tags}

    @torch.no_grad()
    def probabilities(self, texts: list[str]) -> list[list[float]]:
        encoded = self.tokenizer(texts, padding=True, truncation=True, max_length=self.max_length, return_tensors="pt")
        return torch.sigmoid(self.model(encoded["input_ids"], encoded["attention_mask"]).float()).tolist()

    def analyze(self, doc: Doc) -> list[GrammarHit]:
        sentences = [sentence for sentence in doc.sents if sentence.text.strip()]
        if not sentences:
            return []
        hits: dict[str, GrammarHit] = {}
        for sentence, row in zip(sentences, self.probabilities([normalize_apostrophes(sentence.text) for sentence in sentences])):
            rule_words = tag_words(from_spacy(sentence))
            for tag, probability, threshold in zip(self.tags, row, self.thresholds):
                if probability < threshold:
                    continue
                hit = hits.setdefault(tag, GrammarHit(tag=tag, probability=0.0))
                hit.probability = max(hit.probability, probability)
                hit.spans += [(word.start, word.end) for word in rule_words.get(tag, [])]
        return [
            GrammarHit(
                tag=tag,
                probability=round(hits[tag].probability, 4),
                spans=sorted(set(hits[tag].spans)),
                uncertain=tag in UNCERTAIN_TAGS,
                has_example=bool(hits[tag].spans),
            )
            for tag in self.tags
            if tag in hits
        ]
