from .rules import GRAMMAR_TAGS, TAG_TITLES, Sentence, Word, from_spacy, sentence_tags, tag_vector, tag_words
from .ud import read_conllu

LAZY_FEATURES = {"input_vectorizer", "model_inputs", "tag_string"}


def __getattr__(name: str):
    if name in LAZY_FEATURES:
        from . import features

        return getattr(features, name)
    raise AttributeError(name)


__all__ = [
    "GRAMMAR_TAGS",
    "TAG_TITLES",
    "Sentence",
    "Word",
    "from_spacy",
    "input_vectorizer",
    "model_inputs",
    "read_conllu",
    "sentence_tags",
    "tag_string",
    "tag_vector",
    "tag_words",
]
