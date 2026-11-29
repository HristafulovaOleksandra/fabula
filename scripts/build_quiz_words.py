import csv
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
WORDLISTS = ROOT / "ml-research" / "data" / "raw" / "cefr-j"
DICTIONARY = ROOT / "backend" / "Fabula.Api" / "Resources" / "en-uk.tsv"
OUTPUT = ROOT / "backend" / "Fabula.Api" / "Resources" / "quiz-words.tsv"
FILES = ("cefrj-vocabulary-profile-1.5.csv", "octanove-vocabulary-profile-c1c2-1.0.csv")
POS = {"noun": "noun", "verb": "verb", "adjective": "adjective", "adverb": "adverb"}
LEVELS = {"A1": "A1", "A2": "A2", "B1": "B1", "B2": "B2", "C1": "C", "C2": "C"}


def main() -> None:
    translations = {}
    with open(DICTIONARY, encoding="utf-8") as handle:
        for line in handle:
            word, _, values = line.rstrip("\n").partition("\t")
            if values:
                translations[word] = values.split("|")[0]

    rows = {}
    for name in FILES:
        with open(WORDLISTS / name, encoding="utf-8-sig", newline="") as handle:
            for row in csv.DictReader(handle):
                pos = POS.get(row["pos"].strip().lower())
                level = LEVELS.get(row["CEFR"].strip())
                if pos is None or level is None:
                    continue
                for variant in row["headword"].split("/"):
                    word = variant.strip().lower()
                    if not word.isalpha() or len(word) < 3 or word not in translations:
                        continue
                    key = (word, pos)
                    if key not in rows or level < rows[key]:
                        rows[key] = level

    with open(OUTPUT, "w", encoding="utf-8", newline="\n") as handle:
        for (word, pos), level in sorted(rows.items()):
            handle.write(f"{word}\t{pos}\t{level}\n")
    print(f"{len(rows)} words -> {OUTPUT}")


if __name__ == "__main__":
    main()
