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

The record layout, the clan rewrite, and the affect rendering live in
tools/area_items.py because the armor table reads the same records.

Dice and average damage are separated so the sheet can be sorted numerically. The
average is the mean of the dice alone (count * (size + 1) / 2); damage roll
affects stay in the affects column rather than being folded into it. The value
column is the prototype cost, the field the source calls cost. Weight is the raw
area-file number, which the engine reads in tenths of a pound.

Colour tokens are stripped from names, because brace noise breaks sorting and
reading in a spreadsheet.
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from area_items import (
    AREA_DIR,
    AREA_LIST,
    ROOT,
    ITEM_WEAPON,
    check_or_write,
    flag_names,
    flag_value,
    iter_objects,
    lookup_prefix,
    number,
    read_areas,
    render_table,
)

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


def lookup_attack(name):
    name = name.lower()
    if not name:
        return "none"
    for token in ATTACKS:
        if token[0] == name[0] and token.startswith(name):
            return token
    return "none"


def format_average(count, size):
    average = count * (size + 1) / 2
    if average == int(average):
        return str(int(average))
    return f"{average:.1f}"


def read_weapons(path):
    """Returns every weapon prototype in one file, in file order."""
    rows = []

    for record in iter_objects(path):
        if record.item_type != ITEM_WEAPON:
            continue

        count = number(record.values[1])
        size = number(record.values[2])

        rows.append(
            {
                "vnum": record.vnum,
                "name": record.name,
                "type": lookup_prefix(record.values[0], WEAPON_TYPES) or "exotic",
                "level": record.level,
                "dice": f"{count}d{size}",
                "avg_damage": format_average(count, size),
                "attack": lookup_attack(record.values[3]),
                "flags": " ".join(
                    flag_names(flag_value(record.values[4]), WEAPON_FLAGS)
                ) or "none",
                "affects": "; ".join(record.affects) or "none",
                "weight": record.weight,
                "value": record.cost,
                "area": record.area,
            }
        )

    return rows


def build_rows():
    rows = []

    for name in read_areas(AREA_LIST):
        rows.extend(read_weapons(AREA_DIR / name))

    rows.sort(key=lambda row: row["vnum"])
    return rows


def main(argv):
    rows = build_rows()
    state = check_or_write(OUT, render_table(COLUMNS, rows), argv)

    if state == "stale":
        print(f"{OUT.relative_to(ROOT)} is out of date.")
        return 1

    if state == "current":
        print(f"{len(rows)} weapons match the corpus.")
        return 0

    counts = {}
    for row in rows:
        counts[row["type"]] = counts.get(row["type"], 0) + 1

    summary = ", ".join(f"{name} {count}" for name, count in sorted(counts.items()))
    print(f"Wrote {len(rows)} weapons into {OUT.relative_to(ROOT)} ({summary}).")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
