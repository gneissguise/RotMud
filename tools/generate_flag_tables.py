#!/usr/bin/env python3
"""Generate the RotMud.Core flag tables from the ROT 1.4 C source.

Ported data comes from ROT1_4Src/src/tables.c: the 37 `struct flag_type`
arrays that `do_flag`, `set`, and the Oasis OLC editors read. Named bit
constants (`FORM_*`, `PLR_*`, ...) are resolved from merc.h. Run from the
repository root:

    python3 tools/generate_flag_tables.py
"""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TABLES_C = ROOT / "ROT1_4Src" / "src" / "tables.c"
MERC_H = ROOT / "ROT1_4Src" / "src" / "merc.h"
OUT = ROOT / "src" / "RotMud.Core" / "Flags" / "FlagTables.Generated.cs"

# C table name -> C# enum member. The names follow what each table describes
# rather than the C variable name, because several C names are ambiguous:
# extra_flags and wear_flags are room vectors, while item_extra and item_wear
# are object vectors.
NAMES = {
    "act_flags": "Act",
    "plr_flags": "Player",
    "affect_flags": "Affect",
    "shield_flags": "Shield",
    "off_flags": "Offense",
    "imm_flags": "Immunity",
    "item_extra": "ObjectExtra",
    "item_wear": "ObjectWear",
    "item_weapon": "ObjectWeapon",
    "area_room": "AreaRoom",
    "form_flags": "Form",
    "part_flags": "Part",
    "comm_flags": "Comm",
    "mprog_flags": "MobProg",
    "area_flags": "Area",
    "sex_flags": "Sex",
    "exit_flags": "Exit",
    "door_resets": "DoorReset",
    "room_flags": "Room",
    "sector_flags": "Sector",
    "type_flags": "ItemType",
    "extra_flags": "RoomExtra",
    "wear_flags": "RoomWear",
    "apply_flags": "Apply",
    "wear_loc_strings": "WearLocation",
    "wear_loc_flags": "WearLocationFlag",
    "container_flags": "Container",
    "ac_type": "ArmorClass",
    "size_flags": "Size",
    "weapon_class": "WeaponClass",
    "weapon_type2": "WeaponFlag",
    "res_flags": "Resistance",
    "vuln_flags": "Vulnerability",
    "position_flags": "Position",
    "portal_flags": "Portal",
    "furniture_flags": "Furniture",
    # apply_types lives in tables.c alongside the flag arrays but is not a
    # `struct flag_type`; APPLY_* are handled by the affect system instead, so
    # it is intentionally absent here.
}

ROW = re.compile(r'\{\s*"([^"]*)"\s*,\s*([^,]+?)\s*,\s*(TRUE|FALSE|\d+)\s*\}')


def load_constants(text):
    """Collects `#define NAME value` so the table rows can name their bits.

    ROT writes a bit either as a shift or as the letter form the area files use:
    `#define FORM_EDIBLE (A)`, `#define PLR_LONER (gg)`, and
    `#define SOMETHING (1 << 7)` all appear. Values are kept as raw tokens and
    resolved on demand, because a define may refer to another define.
    """
    raw = {}

    for name, shift in re.findall(
        r"^#define\s+(\w+)\s+\(?\s*1\s*<<\s*(\d+)\s*\)?", text, re.MULTILINE
    ):
        raw[name] = str(1 << int(shift))

    for name, value in re.findall(
        r"^#define\s+(\w+)\s+\(?\s*(-?\d+)\s*\)?", text, re.MULTILINE
    ):
        raw.setdefault(name, value)

    for name, token in re.findall(
        r"^#define\s+(\w+)\s+\(?\s*([A-Za-z]{1,2})\s*\)?", text, re.MULTILINE
    ):
        raw.setdefault(name, token)

    return raw


def letter_bit(token):
    """Mirrors flag_convert: A..Z are 2^0..2^25 and a..z are 2^26..2^51.

    A run of letters is summed, which is what fread_flag does, so the two-letter
    forms `aa`/`gg` that tables.c uses land on the same value the file reader
    would produce. Several of those deliberately alias an earlier bit; the C
    source has them and the port keeps them.
    """
    total = 0
    for char in token:
        if "A" <= char <= "Z":
            total += 1 << (ord(char) - ord("A"))
        elif "a" <= char <= "z":
            total += 1 << (26 + ord(char) - ord("a"))
    return total


def resolve_token(token, constants, seen=None):
    """Resolves one bit token: a number, a letter run, or a define that is one of those."""
    token = token.strip()
    seen = seen or set()

    if not token:
        return None
    if re.fullmatch(r"-?\d+", token):
        return int(token)
    if re.fullmatch(r"[A-Za-z]{1,2}", token):
        return letter_bit(token)
    if token in constants and token not in seen:
        seen.add(token)
        return resolve_token(constants[token], constants, seen)

    return None


def resolve_bit(token, constants, table, name):
    value = resolve_token(token, constants)
    if value is None:
        raise SystemExit(f"unresolved bit {token!r} in {table}.{name}")
    return value


def parse_tables(text, constants):
    tables = []
    for match in re.finditer(r"const struct flag_type (\w+)\[\]\s*=\s*\{(.*?)\n\};", text, re.DOTALL):
        c_name, body = match.group(1), match.group(2)
        if c_name not in NAMES:
            raise SystemExit(f"unmapped table {c_name}")
        rows = []
        for name, bit, settable in ROW.findall(body):
            values = resolve_bit(bit, constants, c_name, name)
            rows.append((name, values, settable.upper() == "TRUE"))
        if not rows:
            raise SystemExit(f"no rows parsed for {c_name}")
        tables.append((NAMES[c_name], c_name, rows))
    return tables


def emit(tables):
    lines = [
        "// Data table generated by tools/generate_flag_tables.py from ROT1_4Src/src/tables.c.",
        "// Do not edit by hand; re-run the script after changing the C source.",
        "",
        "namespace RotMud.Core.Flags;",
        "",
        "/// <summary>",
        "/// The <c>flag_type</c> tables from <c>tables.c</c>, as name, bit, and whether",
        "/// <c>do_flag</c> may toggle it. Generated; the lookups live in",
        "/// <see cref=\"FlagTables\"/>.",
        "/// </summary>",
        "public static partial class FlagTables",
        "{",
    ]

    for member, c_name, rows in tables:
        lines.append(f"    // {c_name}")
        lines.append(f"    private static readonly FlagEntry[] {member}Entries =")
        lines.append("    [")
        for name, bit, settable in rows:
            mask = bit & 0xFFFFFFFFFFFFFFFF
            lines.append(f'        new("{name}", 0x{mask:X}UL, {"true" if settable else "false"}),')
        lines.append("    ];")
        lines.append("")

    lines.append("    private static FlagEntry[] Entries(FlagTable table) => table switch")
    lines.append("    {")
    for member, _c_name, _rows in tables:
        lines.append(f"        FlagTable.{member} => {member}Entries,")
    lines.append("        _ => [],")
    lines.append("    };")
    lines.append("}")
    return "\n".join(lines)


def strip_comments(text):
    """Removes C comments, so a disabled row or define is not parsed as live."""
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.DOTALL)
    return re.sub(r"^\s*//.*$", "", text, flags=re.MULTILINE)


def main():
    text = strip_comments(TABLES_C.read_text(encoding="latin-1"))
    constants = load_constants(strip_comments(MERC_H.read_text(encoding="latin-1")))
    tables = parse_tables(text, constants)

    OUT.write_text(emit(tables) + "\n", encoding="utf-8")

    total = sum(len(rows) for _member, _c, rows in tables)
    print(f"flag tables: {len(tables)}, entries: {total}, constants: {len(constants)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
