import pytest
import spacy

from app.known_words import normalize, simplify


@pytest.fixture(scope="module")
def nlp():
    return spacy.load("en_core_web_sm")


def simplified(nlp, text, words):
    doc = nlp(text)
    return simplify(doc[:], normalize(nlp, words))


def test_words_are_replaced_by_part_of_speech(nlp):
    text, replaced = simplified(nlp, "Eccentric artists hired a security guard.", ["eccentric", "to hire", "security guard"])

    assert text == "Nice artists did a thing."
    assert replaced == [("Eccentric", "Nice"), ("hired", "did"), ("security guard", "thing")]


def test_plural_and_ing_forms_keep_their_form(nlp):
    text, _ = simplified(nlp, "She is improvising with her credentials.", ["improvise", "credentials"])

    assert text == "She is doing with her things."


def test_without_known_words_text_is_unchanged(nlp):
    text, replaced = simplified(nlp, "I like trains.", [])

    assert text == "I like trains."
    assert replaced == []


def test_only_hard_words_are_replaced_when_levels_are_given(nlp):
    doc = nlp("The eccentric guard took my ticket.")
    hard = frozenset(token.idx for token in doc if token.text == "eccentric")
    text, replaced = simplify(doc[:], normalize(nlp, ["eccentric", "ticket"]), hard)

    assert text == "The nice guard took my ticket."
    assert replaced == [("eccentric", "nice")]
