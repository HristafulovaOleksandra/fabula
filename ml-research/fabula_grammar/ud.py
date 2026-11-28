from collections.abc import Iterator
from pathlib import Path

from .rules import Sentence, Word


def _parse_misc(value: str) -> dict[str, str]:
    if value == "_":
        return {}
    pairs = {}
    for item in value.split("|"):
        key, _, rest = item.partition("=")
        pairs[key] = rest
    return pairs


def read_conllu(path: Path) -> Iterator[dict]:
    meta: dict[str, str] = {}
    rows: list[list[str]] = []
    with open(path, encoding="utf-8") as handle:
        for line in handle:
            line = line.rstrip("\n")
            if not line:
                if rows:
                    yield _build(meta, rows)
                meta, rows = {}, []
                continue
            if line.startswith("#"):
                key, _, value = line[1:].partition("=")
                meta[key.strip()] = value.strip()
                continue
            columns = line.split("\t")
            if "-" in columns[0] or "." in columns[0]:
                continue
            rows.append(columns)
    if rows:
        yield _build(meta, rows)


def _build(meta: dict[str, str], rows: list[list[str]]) -> dict:
    words = []
    imperative = False
    constructions = set()
    for columns in rows:
        index, form, lemma, upos, xpos, feats, head, deprel, _, misc = columns
        if "Mood=Imp" in feats:
            imperative = True
        construction = _parse_misc(misc).get("Cxn")
        if construction:
            constructions.add(construction)
        words.append(Word(index=int(index), text=form, lemma=lemma.lower(), upos=upos, xpos=xpos, head=int(head) if head != "0" else -1, deprel=deprel))
    sentence = Sentence(text=meta.get("text", " ".join(word.text for word in words)), words=words, gold_imperative=imperative)
    return {"sent_id": meta.get("sent_id", ""), "sentence": sentence, "constructions": constructions}
