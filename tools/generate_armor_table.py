#!/usr/bin/env python3
"""Generate docs/items/armor.csv from the area corpus the server boots.

The server reads only the files ROT1_4Src/area/area.lst names, so this script
reads exactly that list. An area file that is not listed never reaches a running
world, and its objects are therefore not in-game. Run from the repository root:

    python3 tools/generate_armor_table.py
    python3 tools/generate_armor_table.py --check

--check writes nothing and exits 1 if the CSV on disk differs from what the
script would emit.

The record layout, the clan rewrite, and the affect rendering live in
tools/area_items.py because the weapon table reads the same records.

An armor prototype carries four armour classes in value[0..3], which identify
prints as pierce, bash, slash, and "vs. magic" (the engine calls the fourth slot
exotic). The type column is the equip slot derived from the wear vector, the same
words the wear messages use, with take and no_sac left out and multiple slots
space separated. The value column is the prototype cost. Weight is the raw
area-file number, which the engine reads in tenths of a pound. value[4] is not
interpreted for armor and is omitted.

ac_sum is the raw sum of the four values, useful for sorting only. What a piece
contributes in play is scaled by its slot in CombatMath.ApplyArmorBonus: body
triples, head, about, and face double, and everything else stays at face value.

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
    ITEM_ARMOR,
    check_or_write,
    flag_value,
    iter_objects,
    read_areas,
    render_table,
    wear_slots,
)

OUT = ROOT / "docs" / "items" / "armor.csv"

COLUMNS = [
    "vnum",
    "name",
    "type",
    "level",
    "ac_pierce",
    "ac_bash",
    "ac_slash",
    "ac_exotic",
    "ac_sum",
    "affects",
    "weight",
    "value",
    "area",
]


def read_armors(path):
    """Returns every armor prototype in one file, in file order."""
    rows = []

    for record in iter_objects(path):
        if record.item_type != ITEM_ARMOR:
            continue

        values = [flag_value(record.values[index]) for index in range(4)]

        rows.append(
            {
                "vnum": record.vnum,
                "name": record.name,
                "type": " ".join(wear_slots(record.wear_flags)) or "none",
                "level": record.level,
                "ac_pierce": values[0],
                "ac_bash": values[1],
                "ac_slash": values[2],
                "ac_exotic": values[3],
                "ac_sum": sum(values),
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
        rows.extend(read_armors(AREA_DIR / name))

    rows.sort(key=lambda row: row["vnum"])
    return rows


def main(argv):
    rows = build_rows()
    state = check_or_write(OUT, render_table(COLUMNS, rows), argv)

    if state == "stale":
        print(f"{OUT.relative_to(ROOT)} is out of date.")
        return 1

    if state == "current":
        print(f"{len(rows)} armor pieces match the corpus.")
        return 0

    counts = {}
    for row in rows:
        slot = row["type"].split(" ")[0]
        counts[slot] = counts.get(slot, 0) + 1

    summary = ", ".join(f"{name} {count}" for name, count in sorted(counts.items()))
    print(f"Wrote {len(rows)} armor pieces into {OUT.relative_to(ROOT)} ({summary}).")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
