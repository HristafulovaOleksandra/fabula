from spacy.language import Language
from spacy.tokens import Span

PLACEHOLDERS = {
    "NN": "thing",
    "NNP": "thing",
    "NNS": "things",
    "NNPS": "things",
    "JJ": "nice",
    "JJR": "nicer",
    "JJS": "nicest",
    "RB": "well",
    "RBR": "better",
    "RBS": "best",
    "VB": "do",
    "VBP": "do",
    "VBZ": "does",
    "VBD": "did",
    "VBG": "doing",
    "VBN": "done",
    "UH": "oh",
}

Phrase = tuple[str, ...]


def normalize(nlp: Language, words: list[str]) -> frozenset[Phrase]:
    phrases = set()
    for word in words:
        text = word.strip().lower()
        if text.startswith("to "):
            text = text[3:]
        if not text:
            continue
        lemmas = tuple(token.lemma_.lower() for token in nlp(text) if not token.is_punct)
        if lemmas:
            phrases.add(lemmas)
    return frozenset(phrases)


def _matches(tokens: list, start: int, phrase: Phrase) -> bool:
    if start + len(phrase) > len(tokens):
        return False
    return all(tokens[start + offset].lemma_.lower() == part or tokens[start + offset].lower_ == part for offset, part in enumerate(phrase))


def _placeholder(original: str, tag: str) -> str | None:
    word = PLACEHOLDERS.get(tag)
    if word is None:
        return None
    return word.capitalize() if original[:1].isupper() else word


def simplify(span: Span, known: frozenset[Phrase], hard_starts: frozenset[int] | None = None) -> tuple[str, list[tuple[str, str]]]:
    tokens = list(span)
    phrases = sorted(known, key=len, reverse=True)
    parts: list[str] = []
    replaced: list[tuple[str, str]] = []
    index = 0
    while index < len(tokens):
        phrase = next((p for p in phrases if _matches(tokens, index, p)), None)
        hard = phrase is not None and (hard_starts is None or any(token.idx in hard_starts for token in tokens[index : index + len(phrase)]))
        if hard:
            last = tokens[index + len(phrase) - 1]
            first = tokens[index]
            new = _placeholder(first.text, last.tag_)
            if new is not None:
                original = span.doc.text[first.idx : last.idx + len(last.text)]
                parts.append(new + last.whitespace_)
                replaced.append((original, new))
                index += len(phrase)
                continue
        parts.append(tokens[index].text_with_ws)
        index += 1
    return "".join(parts).strip(), replaced
