import json
from contextlib import asynccontextmanager
from functools import lru_cache
from threading import Lock
from typing import Literal

from fastapi import FastAPI, Request
from pydantic import BaseModel, Field

from . import settings
import nltk

nltk.data.path.insert(0, str(settings.NLTK_DATA_DIR))

from fabula_features import FeatureExtractor
from .cefr_model import CefrModel
from .grammar import GrammarModel
from .known_words import Phrase, normalize, simplify
from .moderation import ImageModerator, TextModerator
from .phrases import PhraseLexicon
from .words import WordAnalyzer

Level = Literal["A1", "A2", "B1", "B2", "C"]
state: dict = {}
analysis_lock = Lock()


@asynccontextmanager
async def lifespan(_: FastAPI):
    extractor = FeatureExtractor(settings.WORDLIST_DIR)
    state["extractor"] = extractor
    state["model"] = CefrModel()
    state["grammar"] = GrammarModel()
    state["words"] = WordAnalyzer(extractor.lexicon, PhraseLexicon.load(settings.WORDLIST_DIR, extractor.nlp, extractor.lexicon))
    state["moderator"] = TextModerator()
    state["images"] = ImageModerator()
    yield
    state.clear()


app = FastAPI(title="Fabula ML Service", lifespan=lifespan)


class AnalyzeRequest(BaseModel):
    texts: list[str] = Field(max_length=100)
    target_level: Level = Field(default="B2", alias="targetLevel")
    narration: list[bool] | None = Field(default=None, max_length=100)
    known_words: list[str] = Field(default_factory=list, max_length=400, alias="knownWords")


class WordResult(BaseModel):
    text: str
    start: int
    end: int
    lemma: str
    level: str | None
    above_target: bool = Field(serialization_alias="aboveTarget")
    rare: bool
    simpler: list[str]
    phrase: bool = False


class SentenceResult(BaseModel):
    start: int
    end: int
    level: str
    score: float


class FlaggedWordResult(BaseModel):
    text: str
    start: int
    end: int
    kind: Literal["mild", "strong", "sexual", "hate"]


class TextModerationResult(BaseModel):
    age: Literal["6+", "12+", "16+"]
    verdict: Literal["ok", "review", "blocked"]
    reasons: list[str]
    words: list[FlaggedWordResult]


class ModerateTextsRequest(BaseModel):
    texts: list[str] = Field(max_length=300)


class ModerateTextsResponse(BaseModel):
    results: list[TextModerationResult]


class ImageModerationResult(BaseModel):
    age: Literal["6+", "12+", "16+"]
    verdict: Literal["ok", "review", "blocked"]
    reasons: list[str]
    detections: list[dict]


class GrammarSpan(BaseModel):
    start: int
    end: int


class GrammarResult(BaseModel):
    tag: str
    probability: float
    spans: list[GrammarSpan]
    uncertain: bool = False
    has_example: bool = Field(default=True, serialization_alias="hasExample")


class LineResult(BaseModel):
    moderation: TextModerationResult | None = None
    level: str | None
    score: float | None
    confidence: float | None
    scale: Literal["dialogue", "narration"]
    too_short: bool = Field(serialization_alias="tooShort")
    sentences: list[SentenceResult]
    words: list[WordResult]
    grammar: list[GrammarResult] = []
    ignored_words: list[str] = Field(default_factory=list, serialization_alias="ignoredWords")


class AnalyzeResponse(BaseModel):
    model: str
    grammar_model: str = Field(serialization_alias="grammarModel")
    results: list[LineResult]


def word_count(features: dict[str, float]) -> int:
    return int(features["n_words"])


@lru_cache(maxsize=8192)
def moderate_one(text: str) -> TextModerationResult:
    verdict = state["moderator"].judge(text[: settings.MAX_TEXT_CHARS])
    return TextModerationResult(
        age=verdict.age,
        verdict=verdict.verdict,
        reasons=verdict.reasons,
        words=[FlaggedWordResult(**vars(word)) for word in verdict.words],
    )


@lru_cache(maxsize=256)
def known_phrases(words: tuple[str, ...]) -> frozenset[Phrase]:
    return normalize(state["extractor"].nlp, list(words))


def level_unit(span, known: frozenset[Phrase], hard_starts: frozenset[int]) -> tuple[str, dict[str, float], list[str]]:
    extractor: FeatureExtractor = state["extractor"]
    if not known:
        return span.text, extractor.features(span.as_doc()), []
    text, replaced = simplify(span, known, hard_starts)
    if not replaced:
        return span.text, extractor.features(span.as_doc()), []
    return text, extractor.features(extractor.nlp(text)), [original for original, _ in replaced]


@lru_cache(maxsize=4096)
def analyze_one(text: str, target: str, narration: bool, known: frozenset[Phrase] = frozenset()) -> LineResult:
    extractor: FeatureExtractor = state["extractor"]
    doc = extractor.nlp(text[: settings.MAX_TEXT_CHARS])
    words = [WordResult(**vars(word)) for word in state["words"].analyze(doc, extractor.word_levels(doc), target)]
    scale = "narration" if narration else "dialogue"
    whole = extractor.features(doc)
    split = narration or word_count(whole) > settings.MAX_WORDS_WHOLE_DIALOGUE
    spans = list(doc.sents) if split else [doc[:]]
    hard_starts = frozenset(word.start for word in words if word.level is None or word.level == target or word.above_target)
    units = [(span.start_char, span.end_char, *level_unit(span, known, hard_starts)) for span in spans]
    ignored = sorted({word for unit in units for word in unit[4]}, key=str.lower)
    units = [unit for unit in units if word_count(unit[3]) >= settings.MIN_WORDS_FOR_LEVEL]
    moderation = moderate_one(text)
    grammar = [
        GrammarResult(
            tag=hit.tag,
            probability=hit.probability,
            spans=[GrammarSpan(start=start, end=end) for start, end in hit.spans],
            uncertain=hit.uncertain,
            has_example=hit.has_example,
        )
        for hit in state["grammar"].analyze(doc)
    ]
    if not units:
        return LineResult(
            moderation=moderation,
            level=None,
            score=None,
            confidence=None,
            scale=scale,
            too_short=True,
            sentences=[],
            words=words,
            grammar=grammar,
            ignored_words=ignored,
        )
    predictions = state["model"].predict(
        [unit_text for _, _, unit_text, _, _ in units], [features for _, _, _, features, _ in units], [not narration] * len(units)
    )
    hardest = max(predictions, key=lambda p: (p.index, p.score))
    sentences = [
        SentenceResult(start=start, end=end, level=p.level, score=round(p.score, 4))
        for (start, end, _, _, _), p in zip(units, predictions)
    ]
    return LineResult(
        moderation=moderation,
        level=hardest.level,
        score=round(hardest.score, 4),
        confidence=round(hardest.confidence, 4),
        scale=scale,
        too_short=False,
        sentences=sentences if split else [],
        words=words,
        grammar=grammar,
        ignored_words=ignored,
    )


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok", "service": "fabula-ml", "model": state["model"].name if "model" in state else "loading"}


@app.get("/grammar")
def grammar_info() -> dict:
    model: GrammarModel = state["grammar"]
    return {"model": model.name, "tags": model.tags, "baseRates": model.base_rates()}


@app.get("/calibration")
def calibration() -> dict:
    model: CefrModel = state["model"]
    table = json.loads(settings.CERTAINTY_FILE.read_text(encoding="utf-8"))
    return {
        "levels": model.levels,
        "redFrom": table["redFrom"],
        "scales": {
            scale: {
                "edges": model.boundaries(scale == "dialogue")[1:-1],
                "bins": [{"maxMargin": row["maxMargin"], "certainty": row["certainty"]} for row in table[scale]["bins"]],
            }
            for scale in ("dialogue", "narration")
        },
    }


@app.post("/moderate/texts", response_model=ModerateTextsResponse)
def moderate_texts(request: ModerateTextsRequest) -> ModerateTextsResponse:
    with analysis_lock:
        results = [moderate_one(text.strip()) for text in request.texts]
    return ModerateTextsResponse(results=results)


@app.post("/moderate/image", response_model=ImageModerationResult)
async def moderate_image(request: Request) -> ImageModerationResult:
    data = await request.body()
    with analysis_lock:
        verdict = state["images"].judge(data)
    return ImageModerationResult(**vars(verdict))


@app.post("/analyze", response_model=AnalyzeResponse, response_model_by_alias=True)
def analyze(request: AnalyzeRequest) -> AnalyzeResponse:
    flags = request.narration or [False] * len(request.texts)
    with analysis_lock:
        known = known_phrases(tuple(sorted({word.strip().lower() for word in request.known_words if word.strip()})))
        results = [
            analyze_one(text.strip(), request.target_level, bool(flags[index]) if index < len(flags) else False, known)
            for index, text in enumerate(request.texts)
        ]
    return AnalyzeResponse(model=state["model"].name, grammar_model=state["grammar"].name, results=results)
