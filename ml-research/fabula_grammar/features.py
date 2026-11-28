import pandas as pd
from sklearn.compose import ColumnTransformer
from sklearn.feature_extraction.text import TfidfVectorizer


def tag_string(doc) -> str:
    return " ".join(token.tag_ for token in doc if not token.is_space)


def model_inputs(texts: list[str], tags: list[str]) -> pd.DataFrame:
    return pd.DataFrame({"text": texts, "tags": tags})


def input_vectorizer() -> ColumnTransformer:
    words = TfidfVectorizer(lowercase=True, token_pattern=r"[A-Za-z]+(?:'[A-Za-z]+)?|'[A-Za-z]+|[?!]", ngram_range=(1, 2), min_df=2, sublinear_tf=True)
    tags = TfidfVectorizer(lowercase=False, token_pattern=r"\S+", ngram_range=(1, 3), min_df=2, sublinear_tf=True)
    return ColumnTransformer([("words", words, "text"), ("tags", tags, "tags")])
