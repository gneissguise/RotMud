#!/usr/bin/env python3
"""Generate docs/items/skill-groups.csv from the port's skill and group tables.

The data lives in the generated tables the engine itself uses, not in the area
corpus: SkillTable.Generated.cs is const.c's skill_table, GroupTable.Generated.cs
is const.c's group_table, and ClassTable.cs supplies the fourteen class names.
Reading those files keeps the sheet aligned with the running game.

The sheet is one row per (skill, class, group), so a spreadsheet can filter on a
class group and see exactly which skills it grants, or filter on a class and see
every group that class can take. Nested groups are expanded the way
SkillGrants.AddMembers expands them, and the via column names the nested group a
skill came through. A class can take a group when its rating is 0 or more: 0 is a
free basic group that creation grants automatically, and a positive number is the
creation point cost.

Skills that no available group grants but whose class level is below
LEVEL_IMMORTAL are written with group (none), so "all skills and spells" is
covered rather than only the grouped ones. The reserved slot 0 is not a skill and
is dropped, and five spell slots (protection voodoo, quest pill, restore mana,
general purpose, and high explosive) have no group and a level of 102 or higher
for every class, so they are left out as unreachable through class learning.

Run from the repository root:

    python3 tools/generate_skill_table.py
    python3 tools/generate_skill_table.py --check
"""

import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from area_items import ROOT, check_or_write, render_table

OUT = ROOT / "docs" / "items" / "skill-groups.csv"

COLUMNS = [
    "skill",
    "kind",
    "position",
    "class",
    "group",
    "group_cost",
    "via",
    "learn_level",
    "learn_rating",
]

CLASS_COUNT = 14
IMMORTAL_LEVEL = 102
MAX_DEPTH = 4

POSITION_NAMES = {
    "Dead": "dead",
    "Mortal": "mortally wounded",
    "Incap": "incapacitated",
    "Stunned": "stunned",
    "Sleeping": "sleeping",
    "Resting": "resting",
    "Sitting": "sitting",
    "Fighting": "fighting",
    "Standing": "standing",
}


def read_block(text, declaration):
    """Returns the bracketed body of one generated array declaration."""
    match = re.search(declaration + r"\s*=\s*\[(.*?)\];", text, re.S)

    if not match:
        raise SystemExit(f"cannot find the {declaration} array")

    return match.group(1)


def without_comments(block):
    return re.sub(r"//[^\n]*", "", block)


def read_strings(text, declaration):
    return re.findall(r'"([^"]*)"', read_block(text, declaration))


def read_numbers(text, declaration):
    return [int(token) for token in re.findall(r"-?\d+", without_comments(read_block(text, declaration)))]


def read_ratings(text, declaration):
    numbers = read_numbers(text, declaration)

    if len(numbers) % CLASS_COUNT != 0:
        raise SystemExit(f"{declaration} is not a whole number of class rows")

    return [numbers[index:index + CLASS_COUNT] for index in range(0, len(numbers), CLASS_COUNT)]


def read_member_lists(text):
    block = read_block(text, r"string\[\]\[\] GroupMembers")
    return [
        re.findall(r'"([^"]*)"', inner)
        for inner in re.findall(r"\[([^\[\]]*)\]", block, re.S)
    ]


def lookup(names, word):
    """The prefix rule SkillTable.Lookup and GroupTable.Lookup use."""
    word = word.lower()

    if not word:
        return -1

    for index, name in enumerate(names):
        if name[0].lower() == word[0] and name.lower().startswith(word):
            return index

    return -1


def read_tables():
    skill_text = (ROOT / "src" / "RotMud.Core" / "Domain" / "SkillTable.Generated.cs").read_text(
        encoding="utf-8"
    )
    group_text = (ROOT / "src" / "RotMud.Core" / "Domain" / "GroupTable.Generated.cs").read_text(
        encoding="utf-8"
    )
    class_text = (ROOT / "src" / "RotMud.Core" / "Domain" / "ClassTable.cs").read_text(
        encoding="utf-8"
    )

    classes = read_strings(class_text, r"string\[\] Names")
    skills = read_strings(skill_text, r"string\[\] SkillNames")
    levels = read_ratings(skill_text, r"short\[\] SkillLevels")
    ratings = read_ratings(skill_text, r"short\[\] SkillRatings")
    positions = [
        POSITION_NAMES[name]
        for name in re.findall(r"Positions\.(\w+)", without_comments(read_block(skill_text, r"byte\[\] SkillPositions")))
    ]
    spells = [
        token == "true"
        for token in re.findall(
            r"\b(true|false)\b", without_comments(read_block(skill_text, r"bool\[\] SkillIsSpell"))
        )
    ]

    groups = read_strings(group_text, r"string\[\] GroupNames")
    group_ratings = read_ratings(group_text, r"short\[\] GroupRatings")
    members = read_member_lists(group_text)

    if not (len(classes) == CLASS_COUNT == len(levels[0]) == len(ratings[0])):
        raise SystemExit("class count does not match the skill or group tables")
    if not (len(skills) == len(levels) == len(ratings) == len(positions) == len(spells)):
        raise SystemExit("skill table arrays are not the same length")
    if not (len(groups) == len(group_ratings) == len(members)):
        raise SystemExit("group table arrays are not the same length")

    return classes, skills, levels, ratings, positions, spells, groups, group_ratings, members


def main(argv):
    (classes, skills, levels, ratings, positions, spells, groups, group_ratings, members) = read_tables()

    def expand(group, path, depth):
        found = []

        for member in members[group]:
            skill = lookup(skills, member)

            if skill > 0:
                found.append((skill, path))
                continue

            nested = lookup(groups, member)

            if nested >= 0 and depth < MAX_DEPTH:
                found.extend(expand(nested, path + (member,), depth + 1))

        return found

    expanded = {}

    for group in range(len(groups)):
        # Keep the shortest path when a skill is both a direct and a nested member.
        shortest = {}

        for skill, path in sorted(expand(group, (), 0), key=lambda item: (len(item[1]), item[1])):
            shortest.setdefault(skill, path)

        expanded[group] = shortest

    rows = []
    covered = [set() for _ in classes]

    for class_index, class_name in enumerate(classes):
        for group, group_name in enumerate(groups):
            cost = group_ratings[group][class_index]

            if cost < 0:
                continue

            for skill, path in expanded[group].items():
                covered[class_index].add(skill)
                rows.append(
                    {
                        "skill": skills[skill],
                        "kind": "spell" if spells[skill] else "skill",
                        "position": positions[skill],
                        "class": class_name,
                        "group": group_name,
                        "group_cost": cost,
                        "via": " > ".join(path),
                        "learn_level": levels[skill][class_index],
                        "learn_rating": ratings[skill][class_index],
                    }
                )

    for class_index, class_name in enumerate(classes):
        for skill in range(1, len(skills)):
            level = levels[skill][class_index]

            if skill in covered[class_index] or level >= IMMORTAL_LEVEL:
                continue

            rows.append(
                {
                    "skill": skills[skill],
                    "kind": "spell" if spells[skill] else "skill",
                    "position": positions[skill],
                    "class": class_name,
                    "group": "(none)",
                    "group_cost": "",
                    "via": "",
                    "learn_level": level,
                    "learn_rating": ratings[skill][class_index],
                }
            )

    group_order = {name: index for index, name in enumerate(groups)}
    group_order["(none)"] = len(groups)
    class_order = {name: index for index, name in enumerate(classes)}
    rows.sort(key=lambda row: (group_order[row["group"]], class_order[row["class"]], row["skill"]))

    state = check_or_write(OUT, render_table(COLUMNS, rows), argv)

    if state == "stale":
        print(f"{OUT.relative_to(ROOT)} is out of date.")
        return 1

    if state == "current":
        print(f"{len(rows)} skill rows match the tables.")
        return 0

    ungrouped = sum(1 for row in rows if row["group"] == "(none)")
    skill_count = len({row["skill"] for row in rows})
    print(
        f"Wrote {len(rows)} rows into {OUT.relative_to(ROOT)} "
        f"({skill_count} skills, {len(groups)} groups, {len(classes)} classes, "
        f"{ungrouped} ungrouped rows)."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
