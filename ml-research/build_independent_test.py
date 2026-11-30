import hashlib
import json
import random
import re
from pathlib import Path

import pandas as pd

ROOT = Path(__file__).resolve().parent
EGP_FILE = ROOT / "data" / "raw" / "egp" / "EGP_examples.json"
COLA_FILE = ROOT / "data" / "raw" / "cola" / "CoLA_grammatical_annotations_minor_features.txt"
PAIRS_FILE = ROOT / "annotation" / "grammar_pairs.csv"
UD_FILES = [ROOT / "data" / "processed" / f"grammar_{split}.csv" for split in ("train", "validation", "test")]
OUTPUT = ROOT / "data" / "processed" / "grammar_independent_test.csv"
MANIFEST = ROOT / "results" / "10" / "10_independent_test_manifest.json"
SEED = 42
SYNTHETIC_PER_TAG = 50

EGP_TAGS = {
    ("PRESENT", "present simple"): "present_simple",
    ("PRESENT", "present continuous"): "present_continuous",
    ("PAST", "past simple"): "past_simple",
    ("PAST", "past continuous"): "past_continuous",
    ("PAST", "present perfect simple"): "present_perfect",
    ("PAST", "past perfect simple"): "past_perfect",
    ("FUTURE", "future with will and shall"): "future_will",
    ("FUTURE", "future with be going to"): "going_to",
    **{("MODALITY", name): "modal_verbs" for name in ("can", "could", "may", "might", "must", "should", "would", "shall", "ought", "need", "have (got) to")},
    ("PASSIVES", "passives: form"): "passive",
    ("CLAUSES", "conditional"): "conditionals",
    ("ADJECTIVES", "comparatives"): "comparison",
    ("ADJECTIVES", "superlatives"): "comparison",
    ("CLAUSES", "comparatives"): "comparison",
    ("CLAUSES", "relative"): "relative_clauses",
    ("CLAUSES", "imperatives"): "imperative",
    **{("QUESTIONS", name): "questions" for name in ("alternatives", "tags", "wh-", "yes/no")},
    ("VERBS", "there is/are"): "there_is",
}

COLA_TAGS = {
    "Passive": "passive",
    "Imperative": "imperative",
    "Matrix Q": "questions",
    "Modal": "modal_verbs",
    "RC": "relative_clauses",
}
COLA_MODAL_WORDS = re.compile(r"\b(can|could|may|might|must|should|would|shall|ought|need|cannot|can't|couldn't|mustn't|shouldn't|wouldn't|needn't|mightn't)\b", re.IGNORECASE)

ORIGIN_ORDER = {"human": 0, "constructed": 1, "synthetic": 2}


def normalize(text: str) -> str:
    text = re.sub(r"\s+", " ", str(text)).strip()
    text = re.sub(r"\s+([.,!?;:%)])", r"\1", text)
    text = re.sub(r"([(])\s+", r"\1", text)
    text = re.sub(r"\s+(n't|'s|'re|'ve|'ll|'d|'m)\b", r"\1", text)
    return text


def key(text: str) -> str:
    return re.sub(r"\s+", " ", text.lower()).strip()


def egp_rows(rng: random.Random) -> list[dict]:
    egp = pd.read_json(EGP_FILE)
    egp = egp[["#", "SuperCategory", "SubCategory", "Level", "Example", "augmented_examples"]]
    rows = []
    synthetic: dict[str, list[tuple[str, int]]] = {}
    for record in egp.itertuples(index=False):
        tag = EGP_TAGS.get((record.SuperCategory, record.SubCategory))
        if tag is None:
            continue
        number = int(record[0])
        for example in str(record.Example or "").split("\n\n"):
            text = normalize(re.sub(r"\[[^\]]*\]", " ", example))
            if len(text.split()) >= 2:
                rows.append({"text": text, "tag": tag, "label": 1, "origin": "human", "source": f"EGP #{number} {record.Level}"})
        if isinstance(record.augmented_examples, list):
            synthetic.setdefault(tag, []).extend((normalize(text), number) for text in record.augmented_examples if isinstance(text, str))
    for tag in sorted(synthetic):
        unique = list(dict.fromkeys(pair for pair in synthetic[tag] if len(pair[0].split()) >= 2))
        seen: set[str] = set()
        candidates = []
        for text, number in unique:
            if key(text) not in seen:
                seen.add(key(text))
                candidates.append((text, number))
        for text, number in rng.sample(candidates, min(SYNTHETIC_PER_TAG, len(candidates))):
            rows.append({"text": text, "tag": tag, "label": 1, "origin": "synthetic", "source": f"EGP-GPT #{number}"})
    return rows


def cola_rows() -> list[dict]:
    cola = pd.read_csv(COLA_FILE, sep="\t", quoting=3)
    cola = cola[cola["Acceptability"] == 1]
    rows = []
    for index, record in cola.iterrows():
        text = normalize(record["Sentence"])
        for column, tag in COLA_TAGS.items():
            label = int(record[column])
            if tag == "modal_verbs" and label == 1 and not COLA_MODAL_WORDS.search(text):
                continue
            rows.append({"text": text, "tag": tag, "label": label, "origin": "human", "source": f"CoLA {record['Source']} #{index}"})
    return rows


def pair_rows() -> list[dict]:
    pairs = pd.read_csv(PAIRS_FILE, dtype=str, keep_default_na=False)
    pairs = pairs[pairs["keep"].str.strip().str.lower() != "no"]
    return [
        {"text": normalize(record.text), "tag": record.tag, "label": int(record.label), "origin": "constructed", "source": record.source}
        for record in pairs.itertuples(index=False)
    ]


def build() -> pd.DataFrame:
    rng = random.Random(SEED)
    ud_texts = set()
    for path in UD_FILES:
        ud_texts.update(key(normalize(text)) for text in pd.read_csv(path, usecols=["text"])["text"])
    frame = pd.DataFrame(egp_rows(rng) + cola_rows() + pair_rows())
    frame = frame[~frame["text"].map(key).isin(ud_texts)]
    frame["order"] = frame["origin"].map(ORIGIN_ORDER)
    frame["key"] = frame["text"].map(key)
    conflicts = frame.groupby(["key", "tag"])["label"].nunique()
    conflicting = set(conflicts[conflicts > 1].index)
    frame = frame[~frame.set_index(["key", "tag"]).index.isin(conflicting)]
    frame = frame.sort_values(["order", "source"], kind="stable").drop_duplicates(["key", "tag"])
    frame = frame.drop(columns=["order", "key"]).sort_values(["tag", "origin", "label", "source"], kind="stable").reset_index(drop=True)
    return frame[["text", "tag", "label", "origin", "source"]]


def main() -> None:
    frame = build()
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    frame.to_csv(OUTPUT, index=False, encoding="utf-8")
    digest = hashlib.sha256(OUTPUT.read_bytes()).hexdigest()
    counts = frame.groupby(["tag", "origin", "label"]).size().rename("n").reset_index()
    MANIFEST.parent.mkdir(parents=True, exist_ok=True)
    MANIFEST.write_text(json.dumps({
        "seed": SEED,
        "synthetic_per_tag": SYNTHETIC_PER_TAG,
        "rows": len(frame),
        "sha256": digest,
        "counts": counts.to_dict(orient="records"),
    }, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"{len(frame)} rows -> {OUTPUT}")
    print(counts.pivot_table(index="tag", columns=["origin", "label"], values="n", fill_value=0).to_string())
    print(f"sha256 {digest}")


if __name__ == "__main__":
    main()
