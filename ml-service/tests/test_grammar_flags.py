import pytest
import spacy

from app.grammar import UNCERTAIN_TAGS, GrammarModel
from app.normalize import normalize_apostrophes


@pytest.fixture(scope="module")
def nlp():
    return spacy.load("en_core_web_sm")


def stub_model(tags, probability, seen):
    model = object.__new__(GrammarModel)
    model.tags = tags
    model.thresholds = [0.5] * len(tags)

    def probabilities(texts):
        seen.extend(texts)
        return [[probability] * len(tags) for _ in texts]

    model.probabilities = probabilities
    return model


@pytest.mark.parametrize(
    ("text", "expected"),
    [
        ("I dont know", "I don't know"),
        ("Dont worry, Im here", "Don't worry, I'm here"),
        ("Ive got it and youre late", "I've got it and you're late"),
        ("DONT", "DON'T"),
        ("You can’t stay", "You can't stay"),
        ("Thats what hes saying", "That's what he's saying"),
    ],
)
def test_missing_apostrophes_are_restored(text, expected):
    assert normalize_apostrophes(text) == expected


@pytest.mark.parametrize("text", ["its fine", "We were late", "I feel ill", "Well, lets go", "Id card", "I don't know"])
def test_ordinary_words_are_not_changed(text):
    assert normalize_apostrophes(text) == text


def test_only_passive_and_relative_clauses_are_uncertain():
    assert UNCERTAIN_TAGS == {"passive", "relative_clauses"}


def test_hits_carry_uncertain_and_example_flags(nlp):
    text = "The letter was written by my brother. Open the door."
    model = stub_model(["passive", "imperative", "relative_clauses"], 0.9, [])
    hits = {hit.tag: hit for hit in model.analyze(nlp(text))}

    assert hits["passive"].uncertain and hits["passive"].has_example
    assert not hits["imperative"].uncertain and hits["imperative"].has_example
    assert hits["relative_clauses"].uncertain and not hits["relative_clauses"].has_example
    assert hits["relative_clauses"].spans == []


def test_model_reads_normalized_text_but_spans_stay_on_original(nlp):
    text = "I dont think he was invited."
    seen = []
    hits = {hit.tag: hit for hit in stub_model(["passive"], 0.9, seen).analyze(nlp(text))}

    assert seen == ["I don't think he was invited."]
    assert [text[start:end] for start, end in hits["passive"].spans] == ["was", "invited"]
