#!/usr/bin/env python3
"""Generate docs/items/areas.csv from the area corpus the server boots.

The server reads only the files content/area/area.lst names, so this script
reads exactly that list and keeps its order, which is the order the areas load.
Five listed files (help.are, social.are, group.are, rot.are, and olc.hlp) carry no
area header: they supply help, socials, or groups, not a place, so they are left
out. Run from the repository root:

    python3 tools/generate_area_table.py
    python3 tools/generate_area_table.py --check

--check writes nothing and exits 1 if the CSV on disk differs from what the
script would emit.

The header comes from #AREADATA (Name, Builders, Credits, Security, VNUMs) or a
legacy #AREA record, with or without a format string. The
level range is computed from the #MOBILES prototypes: level_min and level_max are
the smallest and largest level present, and level_avg is their mean. A level-0
mobile is included, because the source stores it like any other level; areas that
use one as a shopkeeper therefore show a range that starts at 0.

The counts are prototype counts, except the reset columns, which count reset
commands rather than distinct prototypes:

  * reset_mobs counts M commands.
  * reset_objects counts O, G, E, and P commands, the four ways an object is
    placed.
  * reset_doors counts D commands.

Every record format here is the one AreaLoader parses: mobiles in db2.c new
format, rooms from load_rooms, resets from load_resets, shops from load_shops,
specials from load_specials, and MobProgs from load_mobprogs.

Builders and credits are kept as metadata, with colour tokens stripped like the
item names.
"""

import sys
from collections import Counter
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path
import re

sys.path.insert(0, str(Path(__file__).resolve().parent))

from area_items import (
    AREA_DIR,
    AREA_LIST,
    ROOT,
    Cursor,
    check_or_write,
    read_areas,
    read_object,
    render_table,
    solo,
)

OUT = ROOT / "docs" / "items" / "areas.csv"

COLUMNS = [    "file",
    "name",
    "vnum_min",
    "vnum_max",
    "rooms",
    "mobiles",
    "objects",
    "level_min",
    "level_max",
    "level_avg",
    "shops",
    "specials",
    "mobprogs",
    "reset_mobs",
    "reset_objects",
    "reset_doors",
    "security",
    "builders",
    "credits",
]


def expect_hash(cursor):
    if cursor.read_letter() != "#":
        raise ValueError(f"expected '#' at offset {cursor.pos}")


def parse_areadata(cursor):
    """#AREADATA, through the End key."""
    header = {
        "name": "New Area",
        "builders": "",
        "credits": "",
        "security": 9,
        "vnum_min": 0,
        "vnum_max": 0,
    }

    while True:
        key = cursor.read_word().lower()

        if key == "end":
            break
        if key == "name":
            header["name"] = cursor.read_tilde_string()
        elif key == "builders":
            header["builders"] = cursor.read_tilde_string()
        elif key == "credits":
            header["credits"] = cursor.read_tilde_string()
        elif key == "security":
            header["security"] = cursor.read_number()
        elif key == "vnums":
            header["vnum_min"] = cursor.read_number()
            header["vnum_max"] = cursor.read_number()
        else:
            raise ValueError(f"unknown #AREADATA key '{key}'")

    return header


def parse_legacy_area(cursor):
    """The #AREA record, which carries no builders and defaults security to 9."""
    first = cursor.read_tilde_string()
    second = cursor.read_tilde_string()
    third = cursor.read_tilde_string()
    cursor.skip_whitespace()
    next_char = cursor.text[cursor.pos:cursor.pos + 1]
    unmarked_rom = first.lower().endswith(".are") and next_char in "0123456789+-" and bool(next_char)
    name = second if unmarked_rom else third
    credits = third if unmarked_rom else cursor.read_tilde_string()

    return {
        "name": name,
        "builders": "None",
        "credits": credits,
        "security": 9,
        "unmarked_rom": unmarked_rom,
        "vnum_min": cursor.read_number(),
        "vnum_max": cursor.read_number(),
    }


def format_average(levels):
    """Mean mobile level to one decimal, rounding halves away from zero like .NET."""
    average = Decimal(sum(levels)) / Decimal(len(levels))
    return str(average.quantize(Decimal("0.1"), rounding=ROUND_HALF_UP))


def parse_mobiles(cursor, unmarked_rom=False):
    """Reads every #MOBILES record and returns its level."""
    levels = []

    while True:
        expect_hash(cursor)
        vnum = cursor.read_number()
        if vnum == 0:
            break

        cursor.read_tilde_string()  # player name
        cursor.read_tilde_string()  # short description
        cursor.read_tilde_string()  # long description
        cursor.read_tilde_string()  # description
        cursor.read_tilde_string()  # race

        cursor.read_word()  # act
        cursor.read_word()  # affected
        if not unmarked_rom:
            cursor.read_word()  # shielded
        cursor.read_number()  # alignment
        cursor.read_number()  # group
        level = cursor.read_number()
        cursor.read_number()  # hitroll

        cursor.read_word()  # hit dice
        cursor.read_word()  # mana dice
        cursor.read_word()  # damage dice
        cursor.read_word()  # damage type

        for _ in range(4):
            cursor.read_number()  # armor class

        cursor.read_word()  # offense
        cursor.read_word()  # immunity
        cursor.read_word()  # resistance
        cursor.read_word()  # vulnerability
        cursor.read_word()  # start position
        cursor.read_word()  # default position
        cursor.read_word()  # sex
        cursor.read_number()  # wealth
        cursor.read_word()  # form
        cursor.read_word()  # parts
        cursor.read_word()  # size
        cursor.read_word()  # material

        # F, D, T, and M blocks follow the record until the next '#'.
        while True:
            letter = cursor.read_letter()

            if letter == "F":
                cursor.read_word()  # field
                cursor.read_word()  # flags
            elif letter in ("D", "T"):
                cursor.read_tilde_string()
            elif letter == "M":
                cursor.read_word()  # trigger
                cursor.read_number()  # prog vnum
                cursor.read_tilde_string()  # phrase
            else:
                if letter:
                    cursor.pos -= 1
                break

        levels.append(level)

    return levels


def parse_rooms(cursor):
    """Counts #ROOMS records, consuming every door and extra description."""
    count = 0

    while True:
        expect_hash(cursor)
        vnum = cursor.read_number()
        if vnum == 0:
            break

        cursor.read_tilde_string()  # name
        cursor.read_tilde_string()  # description
        cursor.read_number()  # area number
        cursor.read_word()  # room flags
        cursor.read_number()  # sector type

        while True:
            letter = cursor.read_letter()

            if letter == "S":
                break
            if letter in ("H", "M"):
                cursor.read_number()
            elif letter == "C":
                cursor.read_tilde_string()
            elif letter == "D":
                cursor.read_number()  # door
                cursor.read_tilde_string()  # description
                cursor.read_tilde_string()  # keywords
                cursor.read_number()  # locks
                cursor.read_number()  # key
                cursor.read_number()  # destination
            elif letter == "E":
                cursor.read_tilde_string()
                cursor.read_tilde_string()
            elif letter == "O":
                cursor.read_tilde_string()
            else:
                raise ValueError(f"room {vnum} has unknown block '{letter}'")

        count += 1

    return count


def parse_resets(cursor):
    """Counts reset commands, keyed by letter."""
    counts = Counter()

    while True:
        command = cursor.read_letter()

        if command == "S":
            break
        if command == "*":
            cursor.read_to_eol()
            continue

        cursor.read_number()  # if flag
        cursor.read_number()  # arg1
        cursor.read_number()  # arg2

        if command not in ("G", "R"):
            cursor.read_number()  # arg3
        if command in ("P", "M"):
            cursor.read_number()  # arg4

        cursor.read_to_eol()
        counts[command] += 1

    return counts


def parse_shops(cursor):
    """Counts shop records, which end at a zero keeper."""
    count = 0

    while True:
        keeper = cursor.read_number()
        if keeper == 0:
            break

        for _ in range(5):
            cursor.read_number()  # buy types
        for _ in range(4):
            cursor.read_number()  # profit buy, profit sell, open, close

        cursor.read_to_eol()
        count += 1

    return count


def parse_specials(cursor):
    """Counts #SPECIALS bindings."""
    count = 0

    while True:
        letter = cursor.read_letter()

        if letter == "S":
            break
        if letter == "*":
            cursor.read_to_eol()
            continue
        if letter != "M":
            raise ValueError(f"#SPECIALS has unknown letter '{letter}'")

        cursor.read_number()  # mobile vnum
        cursor.read_word()  # procedure
        cursor.read_to_eol()
        count += 1

    return count


def parse_mobprogs(cursor):
    """Counts #MOBPROGS code blocks."""
    count = 0

    while True:
        expect_hash(cursor)
        vnum = cursor.read_number()
        if vnum == 0:
            break

        cursor.read_tilde_string()  # source
        count += 1

    return count


def skip_helps(cursor):
    """Skips a #HELPS section, the one format a real area never carries."""
    while True:
        cursor.read_number()
        keywords = cursor.read_tilde_string()

        if keywords.startswith("$"):
            return

        cursor.read_tilde_string()


def skip_socials(cursor):
    """Skips a #SOCIALS section, the one format a real area never carries."""
    while True:
        name = cursor.read_word()

        if name == "#0":
            return

        cursor.read_to_eol()
        truncated = False

        for _ in range(8):
            if truncated:
                continue

            line = cursor.read_to_eol().rstrip()

            if line == "#":
                truncated = True


def read_area(path):
    """Parses one file, returning the row or None when it carries no area header."""
    text = Path(path).read_text(encoding="latin-1")
    file_name = Path(path).name

    if not re.search(r"^#(AREADATA|AREA)\s*$", text, re.M):
        return None

    cursor = Cursor(text)
    header = None
    levels = []
    rooms = 0
    objects = 0
    shops = 0
    specials = 0
    mobprogs = 0
    resets = Counter()

    while True:
        cursor.skip_whitespace()
        if cursor.eof():
            break

        expect_hash(cursor)
        section = cursor.read_word().upper()

        if section == "$":
            break
        if section == "AREADATA":
            header = parse_areadata(cursor)
        elif section == "AREA":
            header = parse_legacy_area(cursor)
        elif section == "MOBILES":
            levels.extend(parse_mobiles(cursor, header is not None and header.get("unmarked_rom", False)))
        elif section == "OBJECTS":
            while True:
                cursor.skip_whitespace()
                if cursor.eof() or cursor.read_letter() != "#":
                    break

                if read_object(cursor, file_name) is None:
                    break

                objects += 1
        elif section == "ROOMS":
            rooms = parse_rooms(cursor)
        elif section == "RESETS":
            resets = parse_resets(cursor)
        elif section == "SHOPS":
            shops = parse_shops(cursor)
        elif section == "SPECIALS":
            specials = parse_specials(cursor)
        elif section == "MOBPROGS":
            mobprogs = parse_mobprogs(cursor)
        elif section == "HELPS":
            skip_helps(cursor)
        elif section == "SOCIALS":
            skip_socials(cursor)
        else:
            raise ValueError(f"{file_name} has unknown section '#{section}'")

    if header is None:
        return None

    return {
        "file": file_name,
        "name": solo(header["name"]),
        "vnum_min": header["vnum_min"],
        "vnum_max": header["vnum_max"],
        "rooms": rooms,
        "mobiles": len(levels),
        "objects": objects,
        "level_min": min(levels) if levels else "",
        "level_max": max(levels) if levels else "",
        "level_avg": format_average(levels) if levels else "",
        "shops": shops,
        "specials": specials,
        "mobprogs": mobprogs,
        "reset_mobs": resets["M"],
        "reset_objects": resets["O"] + resets["G"] + resets["E"] + resets["P"],
        "reset_doors": resets["D"],
        "security": header["security"],
        "builders": solo(header["builders"]),
        "credits": solo(header["credits"]),
    }


def build_rows():
    rows = []

    for name in read_areas(AREA_LIST):
        row = read_area(AREA_DIR / name)

        if row is not None:
            rows.append(row)

    return rows


def main(argv):
    rows = build_rows()
    state = check_or_write(OUT, render_table(COLUMNS, rows), argv)

    if state == "stale":
        print(f"{OUT.relative_to(ROOT)} is out of date.")
        return 1

    if state == "current":
        print(f"{len(rows)} areas match the corpus.")
        return 0

    rooms = sum(row["rooms"] for row in rows)
    mobiles = sum(row["mobiles"] for row in rows)
    objects = sum(row["objects"] for row in rows)
    print(
        f"Wrote {len(rows)} areas into {OUT.relative_to(ROOT)} "
        f"({rooms} rooms, {mobiles} mobiles, {objects} objects)."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
