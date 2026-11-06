#!/usr/bin/env python3
"""Generate docs/items/weapons.csv from the area corpus the server boots.

The server reads only the files ROT1_4Src/area/area.lst names, so this script
reads exactly that list. An area file that is not listed never reaches a running
world, and its objects are therefore not in-game, which is why the default set is
the boot list rather than every *.are file on disk. Run from the repository root:

    python3 tools/generate_weapon_table.py
    python3 tools/generate_weapon_table.py --check

--check writes nothing and exits 1 if the CSV on disk differs from what the
script would emit.

The record layout is the new-format #OBJECTS branch of db2.c:load_objects, and
the field handling matches AreaLoader.ReadObjectValues. Two source behaviours
worth naming:

  * A C block on a weapon rewrites value[1] and value[2] to 1, level to 1, and
    cost to 0, so the dice in the file are not the dice the item has in play.
  * An F block carries a flag vector instead of a location and modifier, and
    the vector is printed with the same names handler.c:bit_name uses.

Dice and average damage are separated so the sheet can be sorted numerically. The
average is the mean of the dice alone (count * (size + 1) / 2); damage roll
affects stay in the affects column rather than being folded into it. The value
column is the prototype cost, the field the source calls cost. Weight is the raw
area-file number, which the engine reads in tenths of a pound.

One transform is applied to the name column, the same one the help manual uses:
ROT brace colour tokens are removed ({x, {G, and {{ for a literal brace), so the
sheet sorts and reads without terminal escape noise.
"""

import csv
import io
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
AREA_DIR = ROOT / "ROT1_4Src" / "area"
AREA_LIST = AREA_DIR / "area.lst"
OUT = ROOT / "docs" / "items" / "weapons.csv"

COLUMNS = [
    "vnum",
    "name",
    "type",
    "level",
    "dice",
    "avg_damage",
    "attack",
    "flags",
    "affects",
    "weight",
    "value",
    "area",
]

# AreaLookups.Weapons, in table order, because the lookup is a prefix match and
# the first row wins. "staff" is the file's spelling of WEAPON_SPEAR.
WEAPON_TYPES = [
    ("sword", "sword"),
    ("mace", "mace"),
    ("dagger", "dagger"),
    ("axe", "axe"),
    ("staff", "staff"),
    ("flail", "flail"),
    ("whip", "whip"),
    ("polearm", "polearm"),
]

# AreaLookups.Attacks, indexed by the number in value[3].
ATTACKS = [
    "none", "slice", "stab", "slash", "whip", "claw", "blast", "pound",
    "crush", "grep", "bite", "pierce", "suction", "beating", "digestion",
    "charge", "slap", "punch", "wrath", "magic", "divine", "cleave",
    "scratch", "peck", "peckb", "chop", "sting", "smash", "shbite",
    "flbite", "frbite", "acbite", "chomp", "drain", "thrust", "slime",
    "shock", "thwack", "flame", "chill", "typo",
]

# FlagNames.Weapon, in the display order handler.c uses.
WEAPON_FLAGS = [
    (0, "flaming"),
    (1, "frost"),
    (2, "vampiric"),
    (3, "sharp"),
    (4, "vorpal"),
    (5, "two-handed"),
    (6, "shocking"),
    (7, "poison"),
]

# ApplyLocations.NameOf.
APPLY_NAMES = {
    0: "none",
    1: "strength",
    2: "dexterity",
    3: "intelligence",
    4: "wisdom",
    5: "constitution",
    6: "sex",
    7: "class",
    8: "level",
    9: "age",
    10: "height",
    11: "weight",
    12: "mana",
    13: "hp",
    14: "moves",
    15: "gold",
    16: "experience",
    17: "armor class",
    18: "hit roll",
    19: "damage roll",
    20: "saves",
    21: "save vs rod",
    22: "save vs petrification",
    23: "save vs breath",
    24: "save vs spell",
    25: "spell affect",
}

# FlagNames.Affected, the affect_bit_name order. The source leaves a few bits
# unnamed (weaken, swim, regeneration), so those are not printed either.
AFFECT_FLAGS = [
    (0, "blind"),
    (2, "detect_evil"),
    (6, "detect_good"),
    (3, "detect_invis"),
    (4, "detect_magic"),
    (5, "detect_hidden"),
    (11, "farsight"),
    (8, "faerie_fire"),
    (9, "infrared"),
    (10, "curse"),
    (12, "poison"),
    (17, "sleep"),
    (15, "sneak"),
    (16, "hide"),
    (18, "charm"),
    (19, "flying"),
    (20, "pass_door"),
    (26, "berserk"),
    (22, "calm"),
    (21, "haste"),
    (29, "slow"),
    (23, "plague"),
    (25, "dark_vision"),
]

# FlagNames.Immunity, Resistance, and Vulnerability share one order.
DAMAGE_FLAGS = [
    (0, "summon"),
    (1, "charm"),
    (2, "magic"),
    (3, "weapon"),
    (4, "bash"),
    (5, "pierce"),
    (6, "slash"),
    (7, "fire"),
    (8, "cold"),
    (9, "lightning"),
    (10, "acid"),
    (11, "poison"),
    (12, "negative"),
    (13, "holy"),
    (14, "energy"),
    (15, "mental"),
    (16, "disease"),
    (17, "drowning"),
    (18, "light"),
    (25, "iron"),
    (23, "wood"),
    (24, "silver"),
]

# FlagNames.Shield.
SHIELD_FLAGS = [
    (0, "prot_voodoo"),
    (1, "invisible"),
    (2, "ice"),
    (3, "fire"),
    (4, "shock"),
    (7, "sanctuary"),
    (13, "prot_evil"),
    (14, "prot_good"),
]

FLAG_SETS = {
    "A": AFFECT_FLAGS,
    "I": DAMAGE_FLAGS,
    "R": DAMAGE_FLAGS,
    "V": DAMAGE_FLAGS,
    "S": SHIELD_FLAGS,
}

FLAG_LABELS = {
    "A": "affect flags",
    "I": "immune",
    "R": "resist",
    "V": "vulnerable",
    "S": "shield",
}


class Cursor:
    """A whitespace-skipping reader over one area file, mirroring AreaSpanLexer."""

    def __init__(self, text, pos=0):
        self.text = text
        self.pos = pos

    def eof(self):
        return self.pos >= len(self.text)

    def skip_whitespace(self):
        while self.pos < len(self.text) and self.text[self.pos].isspace():
            self.pos += 1

    def read_number(self):
        self.skip_whitespace()
        start = self.pos
        if self.pos < len(self.text) and self.text[self.pos] in "+-":
            self.pos += 1
        while self.pos < len(self.text) and self.text[self.pos].isdigit():
            self.pos += 1
        token = self.text[start:self.pos]
        if token in ("", "+", "-"):
            return 0
        return int(token)

    def read_letter(self):
        self.skip_whitespace()
        if self.pos >= len(self.text):
            return ""
        letter = self.text[self.pos]
        self.pos += 1
        return letter

    def read_word(self):
        """fread_word: a quoted token is one word, quotes included."""
        self.skip_whitespace()
        if self.pos >= len(self.text):
            return ""
        quote = self.text[self.pos]
        if quote in "'\"":
            end = self.text.find(quote, self.pos + 1)
            if end < 0:
                end = len(self.text) - 1
            word = self.text[self.pos:end + 1]
            self.pos = min(end + 1, len(self.text))
            return word
        start = self.pos
        while self.pos < len(self.text) and not self.text[self.pos].isspace():
            self.pos += 1
        return self.text[start:self.pos]

    def read_tilde_string(self):
        self.skip_whitespace()
        start = self.pos
        end = self.text.find("~", start)
        if end < 0:
            raise ValueError(f"unterminated string at offset {start}")
        self.pos = end + 1
        return self.text[start:end].replace("\r", "")


def lookup_prefix(name, table):
    """The loader's Matches: first character must equal, then a case-insensitive prefix."""
    name = name.lower()
    if not name:
        return None
    for token, value in table:
        token = token.lower()
        if token[0] == name[0] and token.startswith(name):
            return value
    return None


def flag_mask(token):
    """fread_flag for the letter and decimal forms the corpus uses."""
    mask = 0
    for part in token.split("|"):
        if part.isdigit():
            mask |= int(part)
            continue
        for character in part:
            if "A" <= character <= "Z":
                mask |= 1 << (ord(character) - ord("A"))
            elif "a" <= character <= "z":
                mask |= 1 << (26 + ord(character) - ord("a"))
    return mask


def flag_names(mask, table):
    return [name for bit, name in table if mask & (1 << bit)]


def strip_colour(text):
    """Removes ROT brace tokens: {x and {G are tokens, {{ is a literal brace."""
    result = []
    index = 0

    while index < len(text):
        if text[index] == "{" and index + 1 < len(text):
            if text[index + 1] == "{":
                result.append("{")
            index += 2
            continue

        result.append(text[index])
        index += 1

    return "".join(result)


def solo(name):
    """One CSV cell: no colour tokens, no embedded newlines, no doubled spaces."""
    return " ".join(strip_colour(name).replace("\r", "").split())


def read_areas(list_path):
    names = []
    for line in Path(list_path).read_text(encoding="latin-1").splitlines():
        name = line.strip()
        if not name or name == "$":
            continue
        if not (AREA_DIR / name).is_file():
            raise FileNotFoundError(f"area.lst names a missing file: {name}")
        names.append(name)
    return names


def read_weapons(path):
    """Returns every weapon prototype in one file, in file order."""
    text = Path(path).read_text(encoding="latin-1")
    weapons = []

    if re.search(r"^#OBJOLD\s*$", text, re.M):
        raise SystemExit(
            f"{Path(path).name} has an #OBJOLD section; only #OBJECTS is read."
        )

    for section in re.finditer(r"^#OBJECTS\s*$", text, re.M):
        cursor = Cursor(text, section.end())

        while True:
            cursor.skip_whitespace()
            if cursor.eof() or cursor.read_letter() != "#":
                break

            vnum = cursor.read_number()
            if vnum == 0:
                break

            cursor.read_tilde_string()  # keywords
            short_descr = cursor.read_tilde_string()
            cursor.read_tilde_string()  # long description
            cursor.read_tilde_string()  # material

            item_type = cursor.read_word().lower()
            cursor.read_word()  # extra flags
            cursor.read_word()  # wear flags

            # Every booted file spells the type in full; a one-letter token would
            # resolve against the Items table's earlier wand and staff rows instead.
            is_weapon = item_type.startswith("weapon")
            weapon_type = None
            dice_count = dice_size = 0
            attack = "none"
            weapon_flags = 0

            if is_weapon:
                weapon_type = lookup_prefix(cursor.read_word(), WEAPON_TYPES) or "exotic"
                dice_count = cursor.read_number()
                dice_size = cursor.read_number()
                attack = lookup_attack(cursor.read_word())
                weapon_flags = flag_mask(cursor.read_word())
            else:
                for _ in range(5):
                    cursor.read_word()

            level = cursor.read_number()
            weight = cursor.read_number()
            cost = cursor.read_number()
            cursor.read_letter()  # condition

            affects = []

            while True:
                letter = cursor.read_letter()

                if letter == "A":
                    location = cursor.read_number()
                    modifier = cursor.read_number()
                    if location != 0 or modifier != 0:
                        affects.append(
                            f"{APPLY_NAMES.get(location, 'none')} {modifier:+d}"
                        )
                elif letter == "F":
                    where = cursor.read_letter()
                    cursor.read_number()  # location
                    modifier = cursor.read_number()
                    vector = flag_mask(cursor.read_word())
                    names = flag_names(vector, FLAG_SETS.get(where, []))
                    text_affect = FLAG_LABELS.get(where, "flags")
                    if names:
                        text_affect += ": " + " ".join(names)
                    if modifier:
                        text_affect += f" {modifier:+d}"
                    affects.append(text_affect)
                elif letter == "E":
                    cursor.read_tilde_string()
                    cursor.read_tilde_string()
                elif letter == "C":
                    cursor.read_tilde_string()
                    if is_weapon:
                        # db2.c:604: a clan weapon is 1d1 at level 1.
                        dice_count = dice_size = 1
                        level = 1
                        cost = 0
                elif letter == "G":
                    cursor.read_tilde_string()
                else:
                    if letter:
                        cursor.pos -= 1
                    break

            if not is_weapon:
                continue

            weapons.append(
                {
                    "vnum": vnum,
                    "name": solo(short_descr),
                    "type": weapon_type,
                    "level": level,
                    "dice": f"{dice_count}d{dice_size}",
                    "avg_damage": format_average(dice_count, dice_size),
                    "attack": attack,
                    "flags": " ".join(flag_names(weapon_flags, WEAPON_FLAGS)) or "none",
                    "affects": "; ".join(affects) or "none",
                    "weight": weight,
                    "value": cost,
                    "area": Path(path).name,
                }
            )

    return weapons


def lookup_attack(name):
    name = name.lower()
    if not name:
        return "none"
    for index, token in enumerate(ATTACKS):
        if token[0] == name[0] and token.startswith(name):
            return token
    return "none"


def format_average(count, size):
    average = count * (size + 1) / 2
    if average == int(average):
        return str(int(average))
    return f"{average:.1f}"


def build_rows():
    rows = []

    for name in read_areas(AREA_LIST):
        rows.extend(read_weapons(AREA_DIR / name))

    rows.sort(key=lambda row: row["vnum"])
    return rows


def render(rows):
    buffer = io.StringIO()
    writer = csv.DictWriter(
        buffer, fieldnames=COLUMNS, lineterminator="\n", quoting=csv.QUOTE_MINIMAL
    )
    writer.writeheader()

    for row in rows:
        writer.writerow(row)

    return buffer.getvalue()


def main(argv):
    rows = build_rows()
    text = render(rows)

    if "--check" in argv:
        if not OUT.exists() or OUT.read_text(encoding="utf-8") != text:
            print(f"{OUT.relative_to(ROOT)} is out of date.")
            return 1

        print(f"{len(rows)} weapons match the corpus.")
        return 0

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8", newline="\n")

    counts = {}
    for row in rows:
        counts[row["type"]] = counts.get(row["type"], 0) + 1

    summary = ", ".join(f"{name} {count}" for name, count in sorted(counts.items()))
    print(f"Wrote {len(rows)} weapons into {OUT.relative_to(ROOT)} ({summary}).")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
