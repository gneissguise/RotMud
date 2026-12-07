"""Shared reader for the new-format #OBJECTS records in the booted corpus.

Both item tables walk the same records, so the lexer, the value handling, the
clan rewrite, and the affect rendering live here instead of in each generator.
The behaviour mirrors the new-format branch of db2.c:load_objects and
AreaLoader.ReadObjectValues.

Only the files content/area/area.lst names are read, because an area file that
is not listed never reaches a running world. That directory is the shipped copy
the server loads; rot14-src/area is the read-only source it was exported from. See tools/generate_weapon_table.py
and tools/generate_armor_table.py for the two callers.
"""

import csv
import io
import re
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
AREA_DIR = ROOT / "content" / "area"
AREA_LIST = AREA_DIR / "area.lst"

# AreaLookups.Items, in table order, because the lookup is a prefix match and the
# first row wins.
ITEM_TYPES = [
    ("light", 1),
    ("scroll", 2),
    ("wand", 3),
    ("staff", 4),
    ("weapon", 5),
    ("treasure", 8),
    ("armor", 9),
    ("potion", 10),
    ("clothing", 11),
    ("furniture", 12),
    ("trash", 13),
    ("container", 15),
    ("drink", 17),
    ("key", 18),
    ("food", 19),
    ("money", 20),
    ("boat", 22),
    ("npc_corpse", 23),
    ("pc_corpse", 24),
    ("fountain", 25),
    ("pill", 26),
    ("protect", 27),
    ("map", 28),
    ("portal", 29),
    ("warp_stone", 30),
    ("room_key", 31),
    ("gem", 32),
    ("jewelry", 33),
    ("jukebox", 34),
    ("demon_stone", 35),
    ("exit", 36),
    ("pit", 37),
]

ITEM_SCROLL = 2
ITEM_POTION = 10
ITEM_DRINK_CON = 17
ITEM_FOOD = 19
ITEM_FOUNTAIN = 25
ITEM_PILL = 26
ITEM_WEAPON = 5
ITEM_ARMOR = 9
ITEM_CLOTHING = 11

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

# FlagNames.Immunity, Resistance, and Vulnerability share one order and one name
# list. The physical three print as blunt, piercing, and slashing, not bash,
# pierce, and slash.
DAMAGE_FLAGS = [
    (0, "summon"),
    (1, "charm"),
    (2, "magic"),
    (3, "weapon"),
    (4, "blunt"),
    (5, "piercing"),
    (6, "slashing"),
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

# AreaLookups.Liquids, indexed by the number in a drink's value[2].
LIQUIDS = [
    "water",
    "beer",
    "red wine",
    "ale",
    "dark ale",
    "whisky",
    "lemonade",
    "firebreather",
    "local specialty",
    "slime mold juice",
    "milk",
    "tea",
    "coffee",
    "blood",
    "salt water",
    "coke",
    "root beer",
    "elvish wine",
    "white wine",
    "champagne",
    "mead",
    "rose wine",
    "benedictine wine",
    "vodka",
    "cranberry juice",
    "orange juice",
    "absinthe",
    "brandy",
    "aquavit",
    "schnapps",
    "icewine",
    "amontillado",
    "sherry",
    "framboise",
    "rum",
    "cordial",
    "dr pepper",
]

# WearFlags bits with the slot words the wear messages use. Bit order, so a
# multi-slot piece reads the way wear_bit_name lists it. "body" is
# ITEM_WEAR_BODY (the torso slot) and "about" is ITEM_WEAR_ABOUT, which a cape
# uses.
WEAR_SLOTS = [
    (0, "take"),
    (1, "finger"),
    (2, "neck"),
    (3, "body"),
    (4, "head"),
    (5, "legs"),
    (6, "feet"),
    (7, "hands"),
    (8, "arms"),
    (9, "shield"),
    (10, "about"),
    (11, "waist"),
    (12, "wrist"),
    (13, "wield"),
    (14, "hold"),
    (15, "no_sac"),
    (16, "float"),
    (17, "face"),
]

# Slots that are not an equip position and are left out of a type column.
NON_SLOTS = ("take", "no_sac")


@dataclass
class ObjectRecord:
    """One new-format prototype, with its values still as written tokens."""

    vnum: int
    name: str
    item_type: int
    extra_flags: str
    wear_flags: str
    values: list
    level: int
    weight: int
    cost: int
    affects: list
    clan: bool
    area: str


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
        """fread_word: a quoted token is one word with its quotes stripped."""
        self.skip_whitespace()
        if self.pos >= len(self.text):
            return ""
        quote = self.text[self.pos]
        if quote in "'\"":
            end = self.text.find(quote, self.pos + 1)
            if end < 0:
                raise ValueError(
                    f"quoted word is missing its closing {quote} at offset {self.pos}"
                )
            word = self.text[self.pos + 1:end]
            self.pos = end + 1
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

    def read_to_eol(self):
        """Consumes the rest of the current line and returns it, the fread_to_eol port."""
        end = self.text.find("\n", self.pos)
        if end < 0:
            line = self.text[self.pos:]
            self.pos = len(self.text)
            return line
        line = self.text[self.pos:end]
        self.pos = end + 1
        return line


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


def number(token):
    try:
        return int(token)
    except (TypeError, ValueError):
        return 0


def liquid_name(index):
    """The liquid word a drink names, or random when value[2] is out of range."""
    if 0 <= index < len(LIQUIDS):
        return LIQUIDS[index]
    return "random liquid"


def lookup_liquid(word):
    """AreaLookups.LookupLiquid: prefix match over the liquid table, -1 when unknown."""
    word = word.lower()
    if not word:
        return -1
    for index, name in enumerate(LIQUIDS):
        if name[0] == word[0] and name.startswith(word):
            return index
    return -1


_SKILL_NAMES = None


def skill_names():
    """Canonical names from AreaLookups.Skills, the table LookupSkill reads."""
    global _SKILL_NAMES

    if _SKILL_NAMES is None:
        path = ROOT / "src" / "RotMud.IO" / "Area" / "AreaLookups.cs"
        text = path.read_text(encoding="utf-8")
        block = re.search(r"SkillEntry\[\] Skills\s*=\s*\[(.*?)\];", text, re.S)

        if not block:
            raise SystemExit(f"{path.name} has no Skills table.")

        _SKILL_NAMES = re.findall(r'new\("([^"]+)",\s*\d+\)', block.group(1))

    return _SKILL_NAMES


def lookup_skill(word):
    """Resolves a potion's spell word the way AreaLookups.LookupSkill does."""
    word = word.lower()
    if not word:
        return None
    for name in skill_names():
        if name[0] == word[0] and name.startswith(word):
            return name
    return None


def flag_value(token):
    """fread_flag: letters and digits add, '|' chains, and a leading '-' negates."""

    def parse(position):
        negative = False

        if position < len(token) and token[position] == "-":
            negative = True
            position += 1

        value = 0

        while position < len(token) and token[position].isalpha():
            character = token[position]
            if "A" <= character <= "Z":
                value += 1 << (ord(character) - ord("A"))
            elif "a" <= character <= "z":
                value += 1 << (26 + ord(character) - ord("a"))
            position += 1

        while position < len(token) and token[position].isdigit():
            value = (value * 10) + int(token[position])
            position += 1

        if position < len(token) and token[position] == "|":
            nested, position = parse(position + 1)
            value += nested

        if negative:
            value = -value

        return value, position

    return parse(0)[0]


def flag_names(mask, table):
    return [name for bit, name in table if mask & (1 << bit)]


def wear_slots(token):
    """The equip positions a wear vector names, in bit order."""
    mask = flag_value(token)
    return [name for bit, name in WEAR_SLOTS if mask & (1 << bit) and name not in NON_SLOTS]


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


def render_affects(cursor):
    """Reads the A/F/E/C/G tail of one object, returning (affects, clan)."""
    affects = []
    clan = False

    while True:
        letter = cursor.read_letter()

        if letter == "A":
            location = cursor.read_number()
            modifier = cursor.read_number()
            if location != 0 or modifier != 0:
                affects.append(f"{APPLY_NAMES.get(location, 'none')} {modifier:+d}")
        elif letter == "F":
            where = cursor.read_letter()
            cursor.read_number()  # location, unused by the corpus
            modifier = cursor.read_number()
            vector = flag_value(cursor.read_word())
            names = flag_names(vector, FLAG_SETS.get(where, []))
            text = FLAG_LABELS.get(where, "flags")
            if names:
                text += ": " + " ".join(names)
            if modifier:
                text += f" {modifier:+d}"
            affects.append(text)
        elif letter == "E":
            cursor.read_tilde_string()
            cursor.read_tilde_string()
        elif letter == "C":
            cursor.read_tilde_string()
            clan = True
        elif letter == "G":
            cursor.read_tilde_string()
        else:
            if letter:
                cursor.pos -= 1
            break

    return affects, clan


def read_object(cursor, area):
    """Parses one #<vnum> object record. Returns None at the #0 terminator."""
    vnum = cursor.read_number()
    if vnum == 0:
        return None

    cursor.read_tilde_string()  # keywords
    short_descr = cursor.read_tilde_string()
    cursor.read_tilde_string()  # long description
    cursor.read_tilde_string()  # material

    item_type = lookup_prefix(cursor.read_word(), ITEM_TYPES)
    extra_flags = cursor.read_word()
    wear_flags = cursor.read_word()
    values = [cursor.read_word() for _ in range(5)]

    level = cursor.read_number()
    weight = cursor.read_number()
    cost = cursor.read_number()
    cursor.read_letter()  # condition

    affects, clan = render_affects(cursor)

    if clan and item_type == ITEM_WEAPON:
        # db2.c:604: a clan weapon is 1d1 at level 1.
        values[1] = "1"
        values[2] = "1"
        level = 1
        cost = 0
    elif clan and item_type == ITEM_ARMOR:
        # db2.c:598: a clan piece ignores its four armour values.
        values[0] = values[1] = values[2] = values[3] = "0"
        level = 1
        cost = 0

    return ObjectRecord(
        vnum=vnum,
        name=solo(short_descr),
        item_type=item_type if item_type is not None else -1,
        extra_flags=extra_flags,
        wear_flags=wear_flags,
        values=values,
        level=level,
        weight=weight,
        cost=cost,
        affects=affects,
        clan=clan,
        area=area,
    )


def iter_objects(path):
    """Yields one ObjectRecord per new-format prototype, in file order."""
    text = Path(path).read_text(encoding="latin-1")
    area = Path(path).name

    if re.search(r"^#OBJOLD\s*$", text, re.M):
        raise SystemExit(f"{area} has an #OBJOLD section; only #OBJECTS is read.")

    for section in re.finditer(r"^#OBJECTS\s*$", text, re.M):
        cursor = Cursor(text, section.end())

        while True:
            cursor.skip_whitespace()
            if cursor.eof() or cursor.read_letter() != "#":
                break

            record = read_object(cursor, area)
            if record is None:
                break

            yield record


def render_table(columns, rows):
    """Renders one CSV document with a header row and LF line endings."""
    buffer = io.StringIO()
    writer = csv.DictWriter(
        buffer, fieldnames=columns, lineterminator="\n", quoting=csv.QUOTE_MINIMAL
    )
    writer.writeheader()
    writer.writerows(rows)
    return buffer.getvalue()


def check_or_write(path, text, argv):
    """Writes the table, or with --check reports drift. Returns written, current, or stale."""
    if "--check" in argv:
        if not path.exists() or path.read_text(encoding="utf-8") != text:
            return "stale"
        return "current"

    Path(path).parent.mkdir(parents=True, exist_ok=True)
    Path(path).write_text(text, encoding="utf-8", newline="\n")
    return "written"
