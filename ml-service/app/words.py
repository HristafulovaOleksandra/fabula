from dataclasses import dataclass, field

from nltk.corpus import wordnet
from spacy.tokens import Doc, Token
from wordfreq import zipf_frequency

from . import settings
from .phrases import PhraseLexicon, PhraseMatch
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
    phrase: bool = False


class WordAnalyzer:
    def __init__(self, lexicon: CefrLexicon, phrases: PhraseLexicon | None = None) -> None:
        self.lexicon = lexicon
        self.phrases = phrases
        wordnet.ensure_loaded()
        self.simplifier = ContextualSimplifier(lexicon)

    def analyze(self, doc: Doc, leveled: list[tuple[Token, int | None]], target: str) -> list[WordInfo]:
        target_index = STORY_LEVELS.index(target)
        result = []
        in_phrase: dict[int, PhraseMatch] = {}
        for match in self.phrases.find(doc) if self.phrases else []:
            for position in range(match.start, match.end):
                in_phrase[position] = match
        emitted: set[int] = set()
        for token, level in leveled:
            match = in_phrase.get(token.i)
            if match is not None:
                if match.start not in emitted:
                    emitted.add(match.start)
                    result.append(self._phrase_info(doc, match, target_index))
                continue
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

    def _phrase_info(self, doc: Doc, match: PhraseMatch, target_index: int) -> WordInfo:
        span = doc[match.start : match.end]
        index = story_level_index(match.level)
        return WordInfo(
            text=span.text,
            start=span.start_char,
            end=span.end_char,
            lemma=" ".join(token.lemma_.lower() if token.pos_ in ("NOUN", "VERB") else token.lower_ for token in span),
            level=STORY_LEVELS[index],
            above_target=index > target_index,
            rare=False,
            phrase=True,
        )

    def simpler(self, token: Token, target_index: int) -> list[str]:
        sentence = token.sent
        start = token.idx - sentence.start_char
        return self.simplifier.simpler(sentence.text, start, start + len(token.text), token.lemma_.lower(), token.pos_, target_index)
