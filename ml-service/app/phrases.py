import csv
from dataclasses import dataclass
from pathlib import Path

from spacy.language import Language
from spacy.tokens import Doc, Token

from fabula_features import CefrLexicon
from fabula_features.lexicon import LEVEL_INDEX, WORDLIST_FILES

VERB_POS = {"verb", "modal auxiliary"}
LITERAL_MAX_LEVEL = LEVEL_INDEX["A2"]


@dataclass(frozen=True)
class CefrPhrase:
    words: tuple[str, ...]
    level: int
    pos: str


@dataclass(frozen=True)
class PhraseMatch:
    start: int
    end: int
    level: int


def _part_matches(token: Token, word: str) -> bool:
    return token.lower_ == word or token.lemma_.lower() == word


def _passive(token: Token) -> bool:
    return any(child.dep_ in ("auxpass", "nsubjpass") for child in token.children)


class PhraseLexicon:
    def __init__(self, phrases: list[CefrPhrase]) -> None:
        self.by_first: dict[str, list[CefrPhrase]] = {}
        for phrase in sorted(phrases, key=lambda p: -len(p.words)):
            self.by_first.setdefault(phrase.words[0], []).append(phrase)

    @classmethod
    def load(cls, wordlist_dir: Path, nlp: Language, lexicon: CefrLexicon) -> "PhraseLexicon":
        best: dict[tuple[str, ...], CefrPhrase] = {}
        for file_name in WORDLIST_FILES:
            with open(wordlist_dir / file_name, encoding="utf-8-sig", newline="") as handle:
                for row in csv.DictReader(handle):
                    level = LEVEL_INDEX.get(row["CEFR"].strip())
                    pos = row["pos"].strip().lower()
                    if level is None:
                        continue
                    for variant in row["headword"].split("/"):
                        text = " ".join(variant.split()).lower()
                        if " " not in text:
                            continue
                        words = tuple(token.lower_ for token in nlp.tokenizer(text))
                        if pos in VERB_POS and _literal(words, lexicon):
                            continue
                        current = best.get(words)
                        if current is None or level < current.level:
                            best[words] = CefrPhrase(words, level, pos)
        return cls(list(best.values()))

    def find(self, doc: Doc) -> list[PhraseMatch]:
        matches = []
        index = 0
        while index < len(doc):
            match = self._match_at(doc, index)
            if match is None:
                index += 1
                continue
            matches.append(match)
            index = match.end
        return matches

    def _match_at(self, doc: Doc, index: int) -> PhraseMatch | None:
        token = doc[index]
        candidates = self.by_first.get(token.lower_, []) + self.by_first.get(token.lemma_.lower(), [])
        for phrase in sorted(candidates, key=lambda p: -len(p.words)):
            end = index + len(phrase.words)
            if end > len(doc):
                continue
            if not all(_part_matches(doc[index + offset], word) for offset, word in enumerate(phrase.words)):
                continue
            if phrase.pos in VERB_POS and _passive(token):
                continue
            return PhraseMatch(index, end, phrase.level)
        return None


def _literal(words: tuple[str, ...], lexicon: CefrLexicon) -> bool:
    levels = [lexicon.by_word.get(word) for word in words]
    return all(level is not None and level <= LITERAL_MAX_LEVEL for level in levels)
