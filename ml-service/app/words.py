from dataclasses import dataclass, field

from nltk.corpus import wordnet
from spacy.tokens import Doc, Token
from wordfreq import zipf_frequency

from . import settings
from .simplifier import ContextualSimplifier
from fabula_features import CefrLexicon

STORY_LEVELS = ["A1", "A2", "B1", "B2", "C"]


def story_level_index(word_level: int) -> int:
    return min(word_level, len(STORY_LEVELS) - 1)


@dataclass
class WordInfo:
    text: str
    start: int
    end: int
    lemma: str
    level: str | None
    above_target: bool
    rare: bool
    simpler: list[str] = field(default_factory=list)


class WordAnalyzer:
    def __init__(self, lexicon: CefrLexicon) -> None:
        self.lexicon = lexicon
        wordnet.ensure_loaded()
        self.simplifier = ContextualSimplifier(lexicon)

    def analyze(self, doc: Doc, leveled: list[tuple[Token, int | None]], target: str) -> list[WordInfo]:
        target_index = STORY_LEVELS.index(target)
        result = []
        for token, level in leveled:
            index = None if level is None else story_level_index(level)
            rare = level is None and zipf_frequency(token.text.lower(), "en") < settings.RARE_WORD_ZIPF
            above = (index is not None and index > target_index) or rare
            result.append(
                WordInfo(
                    text=token.text,
                    start=token.idx,
                    end=token.idx + len(token.text),
                    lemma=token.lemma_.lower(),
                    level=None if index is None else STORY_LEVELS[index],
                    above_target=above,
                    rare=rare,
                    simpler=self.simpler(token, target_index) if above else [],
                )
            )
        return result

    def simpler(self, token: Token, target_index: int) -> list[str]:
        sentence = token.sent
        start = token.idx - sentence.start_char
        return self.simplifier.simpler(sentence.text, start, start + len(token.text), token.lemma_.lower(), token.pos_, target_index)
