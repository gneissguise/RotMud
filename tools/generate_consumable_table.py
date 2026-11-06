#!/usr/bin/env python3
"""Generate docs/items/consumables.csv from the area corpus the server boots.

The server reads only the files ROT1_4Src/area/area.lst names, so this script
reads exactly that list. An area file that is not listed never reaches a running
world, and its objects are therefore not in-game. Run from the repository root:

    python3 tools/generate_consumable_table.py
    python3 tools/generate_consumable_table.py --check

--check writes nothing and exits 1 if the CSV on disk differs from what the
script would emit.

The set is every item type a consume verb accepts: food and pills (eat), drink
containers and fountains (drink), potions (quaff), and scrolls (recite). Wands and
staves are charged, not consumed, so they are out. A fountain is a drink source
rather than a single serving, but `drink` accepts it, so it is listed.

The stats column is type specific, because each type uses its five values
differently:

  * food: value[0] fills (COND_FULL), value[1] nourishes (COND_HUNGER), and a
    non-zero value[3] poisons the eater, the eat path in ConsumeCommands.
  * drink and fountain: value[0] capacity, value[1] remaining, value[2] liquid,
    and a non-zero value[3] poisons the drinker. A liquid number outside the
    table randomizes at drink time.
  * potion, pill, and scroll: value[0] is the cast level and value[1..4] are
    spells. The spell words are resolved against AreaLookups.Skills with the same
    prefix rule LookupSkill uses, so an abbreviation prints as the full name.

The level column is the prototype level, as in the other item tables. For a
scroll that is also the minimum reader level; for a potion or pill the cast level
is the one in stats. Weight is the raw area-file number, which the engine reads
in tenths of a pound, and value is the prototype cost.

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
    ITEM_DRINK_CON,
    ITEM_FOOD,
    ITEM_FOUNTAIN,
    ITEM_PILL,
    ITEM_POTION,
    ITEM_SCROLL,
    check_or_write,
    flag_value,
    iter_objects,
    liquid_name,
    lookup_liquid,
    lookup_skill,
    number,
    read_areas,
    render_table,
)

OUT = ROOT / "docs" / "items" / "consumables.csv"

COLUMNS = [
    "vnum",
    "name",
    "type",
    "level",
    "stats",
    "affects",
    "weight",
    "value",
    "area",
]

TYPE_NAMES = {
    ITEM_SCROLL: "scroll",
    ITEM_POTION: "potion",
    ITEM_DRINK_CON: "drink",
    ITEM_FOOD: "food",
    ITEM_FOUNTAIN: "fountain",
    ITEM_PILL: "pill",
}


def describe(record):
    """The type-specific stats cell for one consumable."""
    if record.item_type == ITEM_FOOD:
        text = (
            f"fullness {flag_value(record.values[0])}, "
            f"nourishment {flag_value(record.values[1])}"
        )
        if flag_value(record.values[3]) != 0:
            text += ", poisoned"
        return text

    if record.item_type in (ITEM_DRINK_CON, ITEM_FOUNTAIN):
        liquid = liquid_name(lookup_liquid(record.values[2]))
        text = (
            f"{number(record.values[1])}/{number(record.values[0])} "
            f"units of {liquid}"
        )
        if number(record.values[3]) != 0:
            text += ", poisoned"
        return text

    spells = []

    for word in record.values[1:]:
        name = lookup_skill(word)
        if name is None and word:
            name = word
        if name:
            spells.append(name)

    return f"level {number(record.values[0])}: {', '.join(spells) or 'none'}"


def read_consumables(path):
    """Returns every consumable prototype in one file, in file order."""
    rows = []

    for record in iter_objects(path):
        if record.item_type not in TYPE_NAMES:
            continue

        rows.append(
            {
                "vnum": record.vnum,
                "name": record.name,
                "type": TYPE_NAMES[record.item_type],
                "level": record.level,
                "stats": describe(record),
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
        rows.extend(read_consumables(AREA_DIR / name))

    rows.sort(key=lambda row: row["vnum"])
    return rows


def main(argv):
    rows = build_rows()
    state = check_or_write(OUT, render_table(COLUMNS, rows), argv)

    if state == "stale":
        print(f"{OUT.relative_to(ROOT)} is out of date.")
        return 1

    if state == "current":
        print(f"{len(rows)} consumables match the corpus.")
        return 0

    counts = {}
    for row in rows:
        counts[row["type"]] = counts.get(row["type"], 0) + 1

    summary = ", ".join(f"{name} {count}" for name, count in sorted(counts.items()))
    print(f"Wrote {len(rows)} consumables into {OUT.relative_to(ROOT)} ({summary}).")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
