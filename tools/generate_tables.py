#!/usr/bin/env python3
"""Generate RotMud.Core Domain tables from the ROT 1.4 C source.

Ported data comes from rot14-src/src/const.c: the skill_table and the
group_table. The script strips C comments, tokenises the table body, and
emits plain C# arrays. Run from the repository root:

    python3 tools/generate_tables.py
"""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CONST_C = ROOT / "rot14-src" / "src" / "const.c"
OUT = ROOT / "src" / "RotMud.Core" / "Domain"


def parse_literal(token):
    """Returns the contents of a string column.

    A column holds one literal, except where the C source forgot a comma and two
    literals sit side by side. C concatenates those, so the port does too.
    """
    parts = re.findall(r'"([^"]*)"', token)
    return "".join(parts)


def escape(value):
    """Escapes a C string for a C# literal."""
    return value.replace("\\", "\\\\").replace('"', '\\"')


def strip_comments(text):
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    text = re.sub(r"//[^\n]*", "", text)
    return text


def table_body(text, header):
    start = text.index(header)
    start = text.index("{", start)
    depth = 0
    for index in range(start, len(text)):
        if text[index] == "{":
            depth += 1
        elif text[index] == "}":
            depth -= 1
            if depth == 0:
                return text[start + 1 : index]
    raise ValueError("unbalanced table")


def skip_ws(text, index):
    while index < len(text) and text[index] in " \t\r\n,":
        index += 1
    return index


def read_string(text, index):
    quote = text[index]
    end = index + 1
    while text[end] != quote:
        end += 1
    return text[index + 1 : end], end + 1


def read_ident(text, index):
    end = index
    while end < len(text) and (text[end].isalnum() or text[end] in "_"):
        end += 1
    return text[index:end], end


def read_ints(text, index):
    end = text.index("}", index)
    values = [item.strip() for item in text[index + 1 : end].split(",") if item.strip()]
    return [int(value) for value in values], end + 1


def entries(body):
    """Split an initialiser body into its brace-delimited entries."""
    depth = 0
    start = None
    for index, character in enumerate(body):
        if character == "{":
            if depth == 0:
                start = index + 1
            depth += 1
        elif character == "}":
            depth -= 1
            if depth == 0:
                yield body[start:index]


def split_tail(text, index):
    """Splits the rest of a row on commas that are not inside parentheses."""
    parts = []
    depth = 0
    current = ""

    for character in text[index:]:
        if character == "(":
            depth += 1
        elif character == ")":
            depth -= 1

        if character == "," and depth == 0:
            parts.append(current.strip())
            current = ""
        else:
            current += character

    if current.strip():
        parts.append(current.strip())

    # The tail starts with the separator that follows the position column.
    if parts and not parts[0]:
        parts.pop(0)

    return parts


def parse_slot(text):
    """Reads the SLOT( n ) macro of the skill table, which is a plain integer."""
    open_paren = text.index("(")
    close_paren = text.rindex(")")
    return int(text[open_paren + 1 : close_paren].strip())


def parse_skills(text):
    body = table_body(strip_comments(text), "skill_table")
    rows = []

    for entry in entries(body):
        index = skip_ws(entry, 0)
        if entry[index] != '"':
            continue

        name, index = read_string(entry, index)
        index = skip_ws(entry, index)
        levels, index = read_ints(entry, index)
        index = skip_ws(entry, index)
        ratings, index = read_ints(entry, index)

        if len(levels) != 14 or len(ratings) != 14:
            raise ValueError(f"{name}: expected 14 levels and ratings")

        spell_function, index = read_ident(entry, skip_ws(entry, index))
        index = skip_ws(entry, index)
        target, index = read_ident(entry, index)
        index = skip_ws(entry, index)
        position, index = read_ident(entry, index)

        # The tail is pgsn, socket, slot, min_mana, beats, noun_damage, msg_off, msg_obj.
        tail = split_tail(entry, index)

        # One row in the source, cancellation, has a comma missing between two string
        # literals. C concatenates them, which leaves the row one column short.
        if len(tail) == 7:
            tail = tail + [""]
        elif len(tail) != 8:
            raise ValueError(f"{name}: expected 8 trailing columns, found {len(tail)}")

        rows.append(
            {
                "name": name,
                "levels": levels,
                "ratings": ratings,
                "is_spell": spell_function != "spell_null",
                "position": position[4:].lower(),
                "target": target[4:].lower(),
                "slot": parse_slot(tail[2]),
                "min_mana": int(tail[3]),
                "beats": int(tail[4]),
                "noun_damage": parse_literal(tail[5]),
                "msg_off": parse_literal(tail[6]),
                "msg_obj": parse_literal(tail[7]),
            }
        )

    return rows


def parse_groups(text):
    body = table_body(strip_comments(text), "group_table")
    rows = []

    for entry in entries(body):
        index = skip_ws(entry, 0)
        if entry[index] != '"':
            continue

        name, index = read_string(entry, index)
        index = skip_ws(entry, index)
        ratings, index = read_ints(entry, index)
        index = skip_ws(entry, index)

        members = []
        if entry[index] == "{":
            end = entry.index("}", index)
            for item in entry[index + 1 : end].split(","):
                item = item.strip()
                if item:
                    members.append(item.strip('"'))

        rows.append({"name": name, "ratings": ratings, "members": members})

    return rows


TARGETS = {
    "ignore": "SpellTargets.Ignore",
    "char_offensive": "SpellTargets.CharOffensive",
    "char_defensive": "SpellTargets.CharDefensive",
    "char_self": "SpellTargets.CharSelf",
    "obj_inv": "SpellTargets.ObjectInventory",
    "obj_char_def": "SpellTargets.ObjectOrCharDefensive",
    "obj_char_off": "SpellTargets.ObjectOrCharOffensive",
    "obj_tran": "SpellTargets.ObjectTransport",
}


POSITIONS = {
    "dead": "Positions.Dead",
    "mortal": "Positions.Dead",
    "incap": "Positions.Incap",
    "stunned": "Positions.Stunned",
    "sleeping": "Positions.Sleeping",
    "resting": "Positions.Resting",
    "fighting": "Positions.Fighting",
    "standing": "Positions.Standing",
}


def emit_skills(rows):
    lines = []
    lines.append("namespace RotMud.Core.Domain;")
    lines.append("")
    lines.append("/// <summary>")
    lines.append("/// The port of <c>skill_table</c> from <c>const.c:2930</c>: the level each class")
    lines.append("/// learns a skill at, the learning difficulty, the minimum position, and whether")
    lines.append("/// the entry is a spell. Generated by <c>tools/generate_tables.py</c>; the accessors")
    lines.append("/// live in <see cref=\"SkillTable\"/>.")
    lines.append("/// </summary>")
    lines.append("public static partial class SkillTable")
    lines.append("{")
    lines.append("        // Generated from rot14-src/src/const.c skill_table. Do not edit by hand.")
    lines.append("        private static readonly string[] SkillNames =")
    lines.append("        [")
    for row in rows:
        lines.append(f'            "{row["name"]}",')
    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly short[] SkillLevels =")
    lines.append("        [")

    for row in rows:
        values = ", ".join(str(value) for value in row["levels"])
        lines.append(f"            {values}, // {row['name']}")

    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly short[] SkillRatings =")
    lines.append("        [")

    for row in rows:
        values = ", ".join(str(value) for value in row["ratings"])
        lines.append(f"            {values}, // {row['name']}")

    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly byte[] SkillPositions =")
    lines.append("        [")

    for row in rows:
        lines.append(f"            {POSITIONS[row['position']]}, // {row['name']}")

    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly bool[] SkillIsSpell =")
    lines.append("        [")

    for row in rows:
        lines.append(f"            {'true' if row['is_spell'] else 'false'}, // {row['name']}")

    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly short[] SkillSlots =")
    lines.append("        [")

    for row in rows:
        lines.append(f"            {row['slot']}, // {row['name']}")

    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly byte[] SkillTargets =")
    lines.append("        [")

    for row in rows:
        lines.append(f"            {TARGETS[row['target']]}, // {row['name']}")

    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly short[] SkillMinimumMana =")
    lines.append("        [")

    for row in rows:
        lines.append(f"            {row['min_mana']}, // {row['name']}")

    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly short[] SkillBeats =")
    lines.append("        [")

    for row in rows:
        lines.append(f"            {row['beats']}, // {row['name']}")

    lines.append("        ];")
    lines.append("")
    lines.append("        // noun_damage column, the phrase dam_message uses for a skill attack.")
    lines.append("        private static readonly string[] SkillNouns =")
    lines.append("        [")

    for row in rows:
        lines.append(f'            "{escape(row["noun_damage"])}", // {row["name"]}')

    lines.append("        ];")
    lines.append("")
    lines.append("        // The message a wear-off sends to the character, and to an object's owner.")
    lines.append("        private static readonly string[] SkillWearOff =")
    lines.append("        [")

    for row in rows:
        lines.append(f'            "{escape(row["msg_off"])}", // {row["name"]}')

    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly string[] SkillObjectWearOff =")
    lines.append("        [")

    for row in rows:
        lines.append(f'            "{escape(row["msg_obj"])}", // {row["name"]}')

    lines.append("        ];")
    lines.append("}")
    return "\n".join(lines)


def emit_groups(rows):
    lines = []
    lines.append("namespace RotMud.Core.Domain;")
    lines.append("")
    lines.append("/// <summary>")
    lines.append("/// The port of <c>group_table</c> from <c>const.c:4709</c>: each group's member skill")
    lines.append("/// and nested group names. Generated by <c>tools/generate_tables.py</c>; the")
    lines.append("/// accessors live in <see cref=\"GroupTable\"/>.")
    lines.append("/// </summary>")
    lines.append("public static partial class GroupTable")
    lines.append("{")
    lines.append("        // Generated from rot14-src/src/const.c group_table. Do not edit by hand.")
    lines.append("        private static readonly string[] GroupNames =")
    lines.append("        [")
    for row in rows:
        lines.append(f'            "{row["name"]}",')
    lines.append("        ];")
    lines.append("")
    lines.append("        // sh_int rating[MAX_CLASS], flattened: 14 entries per group.")
    lines.append("        private static readonly short[] GroupRatings =")
    lines.append("        [")
    for row in rows:
        ratings = ", ".join(str(rating) for rating in row["ratings"])
        lines.append(f"            {ratings}, // {row['name']}")
    lines.append("        ];")
    lines.append("")
    lines.append("        private static readonly string[][] GroupMembers =")
    lines.append("        [")
    for row in rows:
        members = ", ".join(f'"{member}"' for member in row["members"])
        lines.append(f"            [{members}], // {row['name']}")
    lines.append("        ];")
    lines.append("}")
    return "\n".join(lines)


def main():
    text = CONST_C.read_text(encoding="latin-1")
    skills = parse_skills(text)
    groups = parse_groups(text)

    (OUT / "SkillTable.Generated.cs").write_text(
        "// Data table generated by tools/generate_tables.py from rot14-src/src/const.c.\n"
        + emit_skills(skills)
        + "\n",
        encoding="utf-8",
    )
    (OUT / "GroupTable.Generated.cs").write_text(
        "// Data table generated by tools/generate_tables.py from rot14-src/src/const.c.\n"
        + emit_groups(groups)
        + "\n",
        encoding="utf-8",
    )

    print(f"skills: {len(skills)}, groups: {len(groups)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
