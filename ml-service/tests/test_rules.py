import numpy as np
import pytest

from app import settings
from app.cefr_model import CefrModel
from app.moderation import AGE_ORDER, VERDICT_ORDER, ImageModerator, TextModerator, stricter

LEVELS = ["A1", "A2", "B1", "B2", "C"]
CLEAN = {
    "toxicity": 0.01, "severe_toxicity": 0.0, "obscene": 0.0, "identity_attack": 0.0,
    "insult": 0.0, "threat": 0.0, "sexual_explicit": 0.0,
}


def cefr_model() -> CefrModel:
    model = object.__new__(CefrModel)
    model.levels = LEVELS
    model.thresholds = np.asarray([0.911, 1.2478, 1.9034, 2.5])
    return model


class FakeTextModerator(TextModerator):
    def __init__(self, **overrides: float) -> None:
        self.fake_scores = {**CLEAN, **overrides}
        self.seen: list[str] = []

    def scores(self, texts: list[str]) -> list[dict[str, float]]:
        self.seen.extend(texts)
        return [dict(self.fake_scores) for _ in texts]

    def flag_words(self, text: str, scores: dict[str, float]) -> list:
        return []


class FakeDetector:
    def __init__(self, detections: list[tuple[str, float]]) -> None:
        self.detections = detections

    def detect(self, _: bytes) -> list[dict]:
        return [{"class": label, "score": score, "box": [0, 0, 1, 1]} for label, score in self.detections]


def image_moderator(*detections: tuple[str, float]) -> ImageModerator:
    moderator = object.__new__(ImageModerator)
    moderator.detector = FakeDetector(list(detections))
    return moderator


@pytest.mark.parametrize(
    ("score", "level"),
    [(0.2, "A1"), (0.911, "A2"), (1.1, "A2"), (1.5, "B1"), (2.0, "B2"), (2.49, "B2"), (2.5, "C"), (3.9, "C")],
)
def test_dialogue_scale_uses_calibrated_thresholds(score, level):
    model = cefr_model()

    assert model.levels[model.level_index(score, True)] == level


@pytest.mark.parametrize(
    ("score", "level"),
    [(0.49, "A1"), (0.5, "A2"), (1.49, "A2"), (2.4, "B1"), (2.6, "B2"), (3.6, "C"), (4.0, "C")],
)
def test_narration_scale_rounds_expected_level(score, level):
    model = cefr_model()

    assert model.levels[model.level_index(score, False)] == level


def test_boundaries_of_both_scales():
    model = cefr_model()

    assert model.boundaries(False) == [0.0, 0.5, 1.5, 2.5, 3.5, 4.0]
    assert model.boundaries(True) == [0.0, 0.911, 1.2478, 1.9034, 2.5, 4.0]


@pytest.mark.parametrize(
    ("score", "use_thresholds", "expected"),
    [(2.0, False, 1.0), (1.5, False, 0.5), (2.5, False, 0.5), (0.0, False, 1.0), (4.0, False, 1.0), (2.2017, True, 1.0), (4.0, True, 1.0)],
)
def test_confidence_is_full_in_the_middle_and_half_on_the_border(score, use_thresholds, expected):
    model = cefr_model()
    index = model.level_index(score, use_thresholds)

    assert model.confidence(score, index, use_thresholds) == pytest.approx(expected)


def test_confidence_never_leaves_half_to_one():
    model = cefr_model()

    for score in np.linspace(0, 4, 81):
        for use_thresholds in (True, False):
            confidence = model.confidence(float(score), model.level_index(float(score), use_thresholds), use_thresholds)
            assert 0.5 <= confidence <= 1.0


def test_stricter_takes_the_harder_value():
    assert stricter("6+", "16+", AGE_ORDER) == "16+"
    assert stricter("16+", "12+", AGE_ORDER) == "16+"
    assert stricter("review", "ok", VERDICT_ORDER) == "review"
    assert stricter("review", "blocked", VERDICT_ORDER) == "blocked"


@pytest.mark.parametrize(("word", "strong"), [("fuck", True), ("Shit", True), ("BITCH", True), ("damn", False), ("idiot", False)])
def test_strong_profanity_list(word, strong):
    assert TextModerator.is_strong(word) is strong


@pytest.mark.parametrize(
    ("scores", "verdict"),
    [
        ({}, "ok"),
        ({"sexual_explicit": 0.55}, "review"),
        ({"sexual_explicit": 0.8}, "blocked"),
        ({"identity_attack": 0.45}, "review"),
        ({"identity_attack": 0.6}, "blocked"),
        ({"toxicity": 0.99, "insult": 0.99}, "ok"),
    ],
)
def test_only_sexual_content_and_hate_change_the_verdict(scores, verdict):
    assert TextModerator.verdict(None, {**CLEAN, **scores})[0] == verdict


@pytest.mark.parametrize(
    ("scores", "age", "verdict"),
    [
        ({}, "6+", "ok"),
        ({"toxicity": 0.6}, "12+", "ok"),
        ({"insult": 0.5}, "12+", "ok"),
        ({"threat": 0.7}, "12+", "ok"),
        ({"toxicity": 0.9, "severe_toxicity": 0.15}, "16+", "ok"),
        ({"sexual_explicit": 0.6}, "16+", "review"),
        ({"sexual_explicit": 0.9}, "16+", "blocked"),
        ({"identity_attack": 0.7}, "16+", "blocked"),
    ],
)
def test_age_rating_of_a_text(scores, age, verdict):
    result = FakeTextModerator(**scores).judge("Some line of a story.")

    assert (result.age, result.verdict) == (age, verdict)


def test_sexual_word_from_the_list_sends_clean_text_to_review():
    result = FakeTextModerator().judge("He looked at it with the naked eye.")

    assert result.verdict == "review"
    assert result.age == "16+"
    assert [(word.text, word.kind) for word in result.words] == [("naked", "sexual")]


def test_words_in_capitals_are_lowered_before_the_model():
    moderator = FakeTextModerator()

    result = moderator.judge("I said SEX, OK?")

    assert moderator.seen == ["I said sex, ok?"]
    assert [(word.text, word.start) for word in result.words] == [("SEX", 7)]


def test_clean_image_is_for_everyone():
    result = image_moderator().judge(b"")

    assert (result.age, result.verdict, result.reasons) == ("6+", "ok", [])


@pytest.mark.parametrize(
    ("detection", "age", "verdict"),
    [
        (("FEMALE_GENITALIA_EXPOSED", 0.7), "16+", "blocked"),
        (("MALE_GENITALIA_EXPOSED", settings.IMAGE_BLOCK_THRESHOLD), "16+", "blocked"),
        (("FEMALE_BREAST_EXPOSED", 0.5), "16+", "review"),
        (("BUTTOCKS_EXPOSED", 0.3), "6+", "ok"),
        (("FEMALE_BREAST_COVERED", 0.6), "16+", "ok"),
        (("BUTTOCKS_COVERED", 0.4), "6+", "ok"),
        (("FACE_FEMALE", 0.95), "6+", "ok"),
    ],
)
def test_image_rules(detection, age, verdict):
    result = image_moderator(detection).judge(b"")

    assert (result.age, result.verdict) == (age, verdict)


def test_image_takes_the_strictest_detection():
    result = image_moderator(("FEMALE_BREAST_COVERED", 0.9), ("FEMALE_BREAST_EXPOSED", 0.45), ("ANUS_EXPOSED", 0.65)).judge(b"")

    assert result.verdict == "blocked"
    assert result.reasons == ["відверта оголеність", "відверте вбрання", "можлива оголеність"]
