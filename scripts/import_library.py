import hashlib
import subprocess
import sys
import tempfile
import uuid
import zipfile
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
UPLOADS = ROOT / "uploads" / "library"
NAMESPACE = uuid.UUID("6f1d2c1e-8a51-4f6b-9a7e-0c3f1b5d2e47")
BACKGROUND_MAX_SIDE = 1920
CHARACTER_MAX_HEIGHT = 900

CATEGORIES = {"Education": "Навчання", "Fantasy": "Фентезі", "Travel": "Подорожі", "Other": None}

CHARACTER_NAMES = {
    "18973705_8bfl_8us6_190728-Photoroom.png": "Lily",
    "20-208081_student-full-png-transparent-png-no-bg.png": "Emma",
    "24079607_b5hy_64u7_220223.png": "Jack",
    "4918134_30349-Photoroom.png": "Tommy",
    "86388847_0jba_yzx3_231107.png": "Oliver",
    "Firefly.png": "Sophie",
    "full-length-portrait-happy-confident-man.png": "Mr Brown",
    "pngtree-smiling-female-teacher-with-book-isolated-on-transparent-background-png-image_16553255.png": "Ms Clark",
    "purepng.com-studentmanpeoplepersonsmalestudent-1121525087133bkpbc.png": "Ben",
    "vecteezy_businessman-smile-happy-flat-style-cartoon_24856832.png": "Mr Smith",
    "vecteezy_digital-data-protection-illustration-with-cyber-security_22924759.png": "Max",
    "vecteezy_entrepreneur-avatar-man-professional-isolated_65425355.png": "Leo",
    "teacher full body cartoon_15771076.png": "Mrs Green",
    "019e709f-f514-7894-9a6d-53a24cfecd50.png": "Mage",
    "019eae52-636f-7d43-84db-e6881cf6198e.png": "Dark Knight",
    "elf-5868969_960_720.png": "Old Goblin",
    "goblin-7206384_1280.png": "Goblin",
    "jill-present-S4HK9XDDg.png": "Silver Elf",
    "pngtree-mysterious-autumn-rogue-female-character-in-full-body-png-image_15718269.png": "Rogue",
    "fantasy character anime_18651274.png": "Dwarf",
    "1614117915_622285.png": "Rapunzel",
    "1618919590_282685_url.png": "Flynn",
    "29787636_2207_w026_n002_2168b_p1_2168.png": "Mia",
    "7-74020_finn-the-human-cartoon-character-adventure-time.png": "Finn",
    "Aladdin_Disney_pose.png": "Aladdin",
    "Belle_disney.png": "Belle",
    "cartoon-girl-front-back-view-animation-character.png": "Zoe",
    "Jake_the_Dog_character.svg.webp": "Jake",
    "magnific_hipster-character-1045-698_rgoHD2Fxtc (1).png": "Hipster",
    "magnific_hipster-character-with-fantastic-accessories-1045-129_WDUZr2ncXe.png": "Mr Hat",
    "Snow_white_disney.png": "Snow White",
    "urban-shaman-10018082_1280.png": "Shaman",
    "urban-shaman-10018393_1280.png": "Hunter",
    "urban-shaman-10018394_1280.png": "Elder",
    "image-Photoroom (1).png": "Flight Attendant",
    "image-Photoroom.png": "Receptionist",
    "werfghjk.png": "Backpacker",
}

CAT_STATES = {
    "CatBasic.png": "neutral",
    "CatCelebrate.png": "happy",
    "CatSad.png": "sad",
    "CatThinking.png": "thinking",
    "Gemini_Generated_Image_l1e5jzl1e5jzl1e5.png": "detective",
}


def name_for(file_name: str) -> str | None:
    for key, name in CHARACTER_NAMES.items():
        if file_name.endswith(key):
            return name
    return None


def sql_text(value: str | None) -> str:
    return "NULL" if value is None else "'" + value.replace("'", "''") + "'"


def save_background(source: Path) -> str:
    digest = hashlib.sha1(source.read_bytes()).hexdigest()[:20]
    target = UPLOADS / "backgrounds" / f"{digest}.webp"
    if not target.exists():
        image = Image.open(source).convert("RGB")
        image.thumbnail((BACKGROUND_MAX_SIDE, BACKGROUND_MAX_SIDE), Image.LANCZOS)
        image.save(target, "WEBP", quality=82, method=6)
    return f"/uploads/library/backgrounds/{target.name}"


def save_character(source: Path) -> str:
    digest = hashlib.sha1(source.read_bytes()).hexdigest()[:20]
    target = UPLOADS / "characters" / f"{digest}.webp"
    if not target.exists():
        image = Image.open(source).convert("RGBA")
        box = image.getchannel("A").point(lambda alpha: 255 if alpha > 8 else 0).getbbox()
        if box:
            image = image.crop(box)
        if image.height > CHARACTER_MAX_HEIGHT:
            image = image.resize((round(image.width * CHARACTER_MAX_HEIGHT / image.height), CHARACTER_MAX_HEIGHT), Image.LANCZOS)
        image.save(target, "WEBP", quality=88, method=6)
    return f"/uploads/library/characters/{target.name}"


def build_sql(root: Path) -> tuple[list[str], dict[str, int]]:
    statements = []
    counts = {"backgrounds": 0, "characters": 0, "states": 0}
    for folder in sorted(p for p in root.iterdir() if p.is_dir()):
        category = CATEGORIES.get(folder.name, folder.name)
        label = category or "Без теми"
        backgrounds = sorted((folder / "Backgrounds").glob("*"), key=lambda p: p.name.lower())
        for number, source in enumerate(backgrounds, start=1):
            path = save_background(source)
            row_id = uuid.uuid5(NAMESPACE, path)
            statements.append(
                'INSERT INTO "Backgrounds" ("Id", "Name", "ImagePath", "OwnerId", "Category", "Archived", "CreatedAt") '
                f"VALUES ('{row_id}', {sql_text(f'{label} {number:02d}')}, {sql_text(path)}, NULL, {sql_text(category)}, false, now()) "
                'ON CONFLICT ("Id") DO NOTHING;')
            counts["backgrounds"] += 1

        cat_states = []
        for source in sorted((folder / "Characters").glob("*"), key=lambda p: p.name.lower()):
            if source.name in CAT_STATES:
                cat_states.append((CAT_STATES[source.name], save_character(source)))
                continue
            name = name_for(source.name)
            if name is None:
                raise SystemExit(f"Немає імені для {folder.name}/{source.name}")
            add_character(statements, name, category, [("neutral", save_character(source))])
            counts["characters"] += 1
            counts["states"] += 1

        if cat_states:
            order = list(CAT_STATES.values())
            cat_states.sort(key=lambda state: order.index(state[0]))
            add_character(statements, "Cat", category, cat_states)
            counts["characters"] += 1
            counts["states"] += len(cat_states)
    return statements, counts


def add_character(statements: list[str], name: str, category: str | None, states: list[tuple[str, str]]) -> None:
    character_id = uuid.uuid5(NAMESPACE, states[0][1])
    statements.append(
        'INSERT INTO "LibraryCharacters" ("Id", "Name", "Category", "CreatedAt") '
        f"VALUES ('{character_id}', {sql_text(name)}, {sql_text(category)}, now()) ON CONFLICT (\"Id\") DO NOTHING;")
    for order, (key, path) in enumerate(states):
        state_id = uuid.uuid5(NAMESPACE, f"{character_id}:{key}")
        statements.append(
            'INSERT INTO "LibraryCharacterStates" ("Id", "LibraryCharacterId", "Key", "ImagePath", "Order") '
            f"VALUES ('{state_id}', '{character_id}', {sql_text(key)}, {sql_text(path)}, {order}) ON CONFLICT (\"Id\") DO NOTHING;")


def main() -> None:
    if len(sys.argv) != 2:
        raise SystemExit("Використання: python scripts/import_library.py \"Basic pictures.zip\"")
    (UPLOADS / "backgrounds").mkdir(parents=True, exist_ok=True)
    (UPLOADS / "characters").mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as temporary:
        zipfile.ZipFile(sys.argv[1]).extractall(temporary)
        roots = [p for p in Path(temporary).iterdir() if p.is_dir()]
        root = roots[0] if len(roots) == 1 and not (roots[0] / "Backgrounds").exists() else Path(temporary)
        statements, counts = build_sql(root)
    script = "BEGIN;\n" + "\n".join(statements) + "\nCOMMIT;\n"
    subprocess.run(
        ["docker", "exec", "-i", "fabula-postgres", "sh", "-c", 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -q -v ON_ERROR_STOP=1'],
        input=script.encode("utf-8"), check=True)
    print(f"Фонів: {counts['backgrounds']}, персонажів: {counts['characters']}, станів: {counts['states']}")


if __name__ == "__main__":
    main()
