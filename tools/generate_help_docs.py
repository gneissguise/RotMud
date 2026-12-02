#!/usr/bin/env python3
"""Generate the in-game help manual under docs/game from the ROT 1.4 help data.

The server loads help records from every file in rot14-src/area/area.lst that
carries a #HELPS section, then appends the licence overlay in
content/licensing.are, then the port's own content/game-help.are. This script
reads exactly those files in exactly that order and writes one Markdown page per
audience topic, plus the keyword index. Run from the repository root:

    python3 tools/generate_help_docs.py
    python3 tools/generate_help_docs.py --check

--check writes nothing and exits 1 if a page on disk differs from what the
script would emit, which is what keeps the manual and the data from drifting.

Two transforms are applied to the body text, both recorded in the pages
themselves:

  * ROT brace colour tokens ({x, {G, and {{ for a literal brace) are removed.
  * Tabs are expanded to eight-column stops, because a Markdown renderer does
    not align them the way a terminal does.

Nothing else about the wording is touched. The fidelity test,
tests/RotMud.Tests/HelpManualTests.cs, re-reads the same records and asserts that
every one of them appears once and that its words survive the round trip.
"""

import re
import sys
import textwrap
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
AREA_DIR = ROOT / "rot14-src" / "area"
AREA_LIST = AREA_DIR / "area.lst"
LICENSING = ROOT / "content" / "licensing.are"
EXTRA = ROOT / "content" / "game-help.are"
OUT_DIR = ROOT / "docs" / "game"
CHECKED = "2026-11-05"

TAB_WIDTH = 8


class Cursor:
    """A whitespace-skipping reader over one area file, mirroring AreaSpanLexer."""

    def __init__(self, text):
        self.text = text
        self.pos = 0

    def line(self):
        return self.text.count("\n", 0, self.pos) + 1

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
            raise ValueError(f"expected a number at offset {start}")
        return int(token)

    def read_tilde_string(self):
        self.skip_whitespace()
        start = self.pos
        end = self.text.find("~", start)
        if end < 0:
            raise ValueError(f"unterminated string at offset {start}")
        self.pos = end + 1
        return self.text[start:end].replace("\r", "")


def key_of(record):
    """The matching key for one record: its keyword list without quotes or extra spaces."""
    return " ".join(record["keywords"].replace("'", " ").split())


def read_help_records(path):
    """Returns every #HELPS record in one file, in order."""
    text = Path(path).read_text(encoding="utf-8", errors="replace")

    marker = text.upper().find("#HELPS")
    if marker < 0:
        return []

    if text.upper().count("#HELPS") > 1:
        raise ValueError(f"{path} has more than one #HELPS section")

    cursor = Cursor(text)
    cursor.pos = marker + len("#HELPS")
    records = []

    while not cursor.eof():
        level = cursor.read_number()
        line = cursor.line()
        keywords = cursor.read_tilde_string()

        if keywords.strip().startswith("$"):
            break

        records.append(
            {
                "source": f"{Path(path).name}:{line}",
                "file": Path(path).name,
                "line": line,
                "level": level,
                "keywords": keywords,
                "text": cursor.read_tilde_string(),
            }
        )

    return records


def area_files():
    """Returns the corpus file names in listing order, as the server reads them."""
    names = []

    for line in AREA_LIST.read_text(encoding="utf-8").splitlines():
        name = line.strip()
        if not name:
            continue
        if name == "$":
            break
        names.append(name)

    return names


def load_records():
    """Returns every help record the server holds, in load order."""
    records = []

    for name in area_files():
        records.extend(read_help_records(AREA_DIR / name))

    records.extend(read_help_records(LICENSING))
    records.extend(read_help_records(EXTRA))

    return records


def flatten(keywords):
    """One-line form of a keyword list, which one record stores over two lines."""
    return " ".join(keywords.split())


def keyword_tokens(keywords):
    """Splits a keyword list into display tokens, keeping quoted phrases whole."""
    tokens = []
    for match in re.finditer(r"'([^']*)'|(\S+)", flatten(keywords)):
        tokens.append(match.group(1) if match.group(1) is not None else match.group(2))
    return tokens


def strip_colour(text):
    """Removes ROT brace colour tokens, turning a doubled brace into one brace."""
    out = []
    index = 0

    while index < len(text):
        char = text[index]

        if char == "{" and index + 1 < len(text):
            following = text[index + 1]
            if following == "{":
                out.append("{")
                index += 2
                continue
            if following.isascii() and following.isalnum():
                index += 2
                continue

        out.append(char)
        index += 1

    return "".join(out)


def escape_line(line):
    """Escapes the leading characters a Markdown renderer would read as structure."""
    stripped = line.lstrip(" ")
    indent = len(line) - len(stripped)

    if indent >= 4 or not stripped:
        # Four spaces or more is a code block, where a backslash would show up
        # literally instead of escaping anything.
        return line

    if stripped[0] in "#>|*+-":
        return " " * indent + "\\" + stripped

    number = re.match(r"(\d+)\.", stripped)
    if number:
        return " " * indent + number.group(1) + "\\." + stripped[len(number.group(1)) + 1:]

    return line


def render_body(text):
    """Turns one help record body into Markdown paragraphs."""
    text = text.replace("\r\n", "\n").replace("\r", "\n")

    # A body that starts with a period uses it to protect its leading blank
    # lines from the loader's whitespace skip. do_help strips it, so we do too.
    if text.startswith("."):
        text = text[1:]

    text = strip_colour(text)
    lines = [line.expandtabs(TAB_WIDTH).rstrip() for line in text.split("\n")]

    while lines and not lines[0]:
        lines.pop(0)
    while lines and not lines[-1]:
        lines.pop()

    rendered = []
    previous_blank = False

    for line in lines:
        if not line:
            if not previous_blank:
                rendered.append("")
            previous_blank = True
            continue

        previous_blank = False
        rendered.append(escape_line(line))

    return "\n".join(rendered)


def trust_note(level):
    if level < 0:
        return f"Trust: {level}. Every character sees this, and the keyword line is not printed."
    if level == 0:
        return "Trust: 0. Every character sees this."
    return f"Trust: {level}. Printed only to a character whose trust is {level} or higher."


def render_entry(record, shadowed=False):
    tokens = keyword_tokens(record["keywords"])
    primary = tokens[0]
    lines = [f"### `{primary}`", ""]
    note = trust_note(record["level"]) + f" Source: `{record['source']}`."

    if shadowed:
        note += " This record is shadowed: an earlier record owns the same keywords, so `help"
        note += " " + primary.lower() + "` answers from that one instead."

    lines.append(note)

    if len(tokens) > 1:
        lines.append("")
        lines.append("Also answers to: " + ", ".join(f"`{token}`" for token in tokens[1:]) + ".")

    body = render_body(record["text"])

    if body:
        lines.append("")
        lines.append(body)

    lines.append("")
    return "\n".join(lines)


def wrap(text):
    """Wraps prose to the house width without touching a fenced or indented block."""
    return "\n".join(
        textwrap.wrap(text, width=78, break_long_words=False, break_on_hyphens=False)
    )


def render_page(page, records):
    status = (
        f"**Status:** Reference. The `help` topics the server prints for {page['audience']}."
        f" Reproduced from the loaded help data by `tools/generate_help_docs.py` and checked"
        f" against it on {CHECKED}."
    )

    heading = [
        f"# {page['title']}",
        "",
        wrap(status),
        "",
    ]

    for paragraph in page["intro"]:
        heading.append(wrap(paragraph))
        heading.append("")

    heading.append("## Topics")
    heading.append("")
    heading.append("| Topic | Trust | Source |")
    heading.append("| --- | --- | --- |")

    for record in records:
        tokens = keyword_tokens(record["keywords"])
        heading.append(f"| `{tokens[0]}` | {record['level']} | `{record['source']}` |")

    heading.append("")
    heading.append("## Topics in full")
    heading.append("")

    body = []
    seen = set()

    for record in records:
        key = key_of(record)
        body.append(render_entry(record, shadowed=key in seen))
        seen.add(key)

    related = ["## Related", ""]
    for title, path in page["related"]:
        related.append(f"- [{title}]({path})")
    related.append("")

    return "\n".join(heading + body + related)


def render_index(records):
    status = (
        f"**Status:** Reference. Every `help` keyword the server holds, in lookup order, with"
        f" the page that reproduces it. Generated by `tools/generate_help_docs.py` on {CHECKED}."
    )

    lines = [
        "# Keyword Index",
        "",
        wrap(status),
        "",
        f"The server answers `help` from {len(records)} records and returns the first match, so a"
        " keyword that appears twice is answered by the row that comes first here. Use this page"
        " when you know the word but not the subject.",
        "",
        "| Keyword | Trust | Page |",
        "| --- | --- | --- |",
    ]

    for record in records:
        tokens = keyword_tokens(record["keywords"])
        page = PAGE_OF[id(record)]
        lines.append(
            f"| `{tokens[0]}` | {record['level']} | [{page['title']}](../{page['path']}) |"
        )

    lines.append("")
    return "\n".join(lines)


PAGES = [
    {
        "path": "player/session.md",
        "title": "Session and Account",
        "audience": "a logged-in player about their own session",
        "intro": [
            "These are the topics about the account rather than the world: naming a character,"
            " setting a password, leaving, and starting over. `help quit` is the topic that"
            " matters most, because the server saves on the way out.",
        ],
        "related": [
            ("Preferences", "preferences.md"),
            ("Information and status", "information.md"),
            ("The in-game help index", "../README.md"),
        ],
        "entries": [
            "PASSWORD",
            "DESCRIPTION DESC",
            "TITLE",
            "QUIT RENT SAVE",
            "SUICIDE DELETE",
            "REROLL",
            "TIER",
            "AFK",
            "DEAF",
        ],
    },
    {
        "path": "player/preferences.md",
        "title": "Preferences",
        "audience": "a player tuning how the game talks to them",
        "intro": [
            "Everything here changes what you see rather than what happens. The server keeps"
            " these as flags on the character, so they survive a relog.",
            "`help prompt` and `help colour` are the two with a syntax worth reading twice: the"
            " prompt takes `%` tokens, and the colour verb takes either a number or a channel name.",
        ],
        "related": [
            ("ANSI and prompt reference", "../../reference/ansi-and-prompt.md"),
            ("Communication", "communication.md"),
            ("Session and account", "session.md"),
        ],
        "entries": [
            "BRIEF COMPACT",
            "LONG",
            "PROMPT",
            "COLOUR COLOR ANSI",
            "COLOURS COLORS",
            "SETTINGS",
            "FLAG FLAGS",
            "SCROLL",
            "WIMPY",
            "AUTO AUTOLIST AUTOLOOT AUTOGOLD AUTOSAC AUTOEXIT AUTOASSIST AUTOSPLIT AUTOSTORE AUTOPEEK",
        ],
    },
    {
        "path": "player/information.md",
        "title": "Information and Status",
        "audience": "a player asking the game about the world or about themselves",
        "intro": [
            "The read-only verbs: who is on, where they are, what your score says, what the clock"
            " is doing. Nothing on this page changes state.",
            "`help score` is worth reading first, because half the numbers a new player sees come"
            " from it.",
        ],
        "related": [
            ("Combat", "combat.md"),
            ("Movement", "movement.md"),
            ("Keyword index", "../appendix/topic-index.md"),
        ],
        "entries": [
            "SUMMARY",
            "HELP",
            "AREAS COMMANDS REPORT SCORE TIME",
            "WHO",
            "WHOIS",
            "WHERE",
            "FINGER",
            "COUNT",
            "TICK",
            "ALIGN ALIGNMENT",
            "AFFECTS AFFECT",
            "MAP MAPS",
            "!",
            "STORY LORE HISTORY",
        ],
    },
    {
        "path": "player/communication.md",
        "title": "Communication",
        "audience": "a player talking to another player",
        "intro": [
            "Speech, the public channels, and the boards. The channel rows all behave the same"
            " way: no argument toggles the channel off and on, and an argument is what you say.",
            "Every spoken line has a range. `say` reaches the room, `yell` the neighbouring rooms,"
            " and `shout` the whole area.",
        ],
        "related": [
            ("Communication systems", "../../systems/communication.md"),
            ("Preferences", "preferences.md"),
            ("Policy notices", "../policy/notices.md"),
        ],
        "entries": [
            "GTELL ; REPLY SAY TELL",
            "GOSSIP CGOSSIP QGOSSIP . - = SHOUT YELL",
            "EMOTE PMOTE POSE SOCIAL",
            "SOCIALS",
            "FORGET REMEMBER",
            "NOTE NOTES CHANGES NEWS PENALTY IDEA WEDDINGS UNREAD",
            "BUG TYPO",
        ],
    },
    {
        "path": "player/movement.md",
        "title": "Movement and Position",
        "audience": "a player moving through the world",
        "intro": [
            "Walking, the position verbs, and the two ways out of trouble: `flee` is on the combat"
            " page, and `recall` is here.",
            "`help exits` explains the bracket line at the bottom of a room, which is the only"
            " statement of where you can go.",
        ],
        "related": [
            ("Movement systems", "../../systems/movement.md"),
            ("Combat", "combat.md"),
            ("Information and status", "information.md"),
        ],
        "entries": [
            "NORTH SOUTH EAST WEST UP DOWN",
            "EXITS",
            "RECALL /",
            "GATE",
            "REST SLEEP STAND WAKE",
            "FOLLOW GROUP",
            "ORDER",
            "VISIBLE",
        ],
    },
    {
        "path": "player/objects.md",
        "title": "Objects and Equipment",
        "audience": "a player handling and wearing things",
        "intro": [
            "Picking things up, wearing them, opening containers, and eating. The wear ladder is"
            " the part that surprises people: `wear` picks a slot for you, and some items refuse"
            " the slot you have free.",
            "`help brandish`, `help quaff`, `help recite`, and `help zap` are the four item-casting"
            " verbs, which is how a player uses a staff, a potion, a scroll, or a wand.",
        ],
        "related": [
            ("Equipment systems", "../../systems/equipment.md"),
            ("Economy", "economy.md"),
            ("Combat", "combat.md"),
        ],
        "entries": [
            "DROP GET GIVE PUT TAKE",
            "EQUIPMENT INVENTORY",
            "HOLD REMOVE WEAR WIELD",
            "COMPARE",
            "EXAMINE LOOK",
            "OPEN CLOSE LOCK UNLOCK PICK",
            "DRINK EAT FILL POUR",
            "SACRIFICE",
            "BRANDISH QUAFF RECITE ZAP",
            "PET PETS",
        ],
    },
    {
        "path": "player/combat.md",
        "title": "Combat",
        "audience": "a player fighting, fleeing, or dying",
        "intro": [
            "The verbs that start a fight, end one, or tell you whether to start it. `help"
            " consider` is the one to read before attacking anything, because it compares the two"
            " characters rather than the two levels.",
            "`surrender` is here even though the source ships its text in a file it never loads;"
            " the port loads it, so the topic answers.",
        ],
        "related": [
            ("Combat systems", "../../systems/combat.md"),
            ("Weapon skills", "../creation/skills-combat.md"),
            ("Objects and equipment", "objects.md"),
        ],
        "entries": [
            "DAMAGE",
            "DEATH",
            "CONSIDER",
            "FLEE",
            "STEAL@help.are",
            "SURRENDER",
        ],
    },
    {
        "path": "player/economy.md",
        "title": "Money and Shops",
        "audience": "a player holding coin or standing in a shop",
        "intro": [
            "Three coin tiers, four shop verbs, and the ways money leaves a character: `donate`,"
            " `split`, and the healer's price list.",
            "`help prices` is the shopkeeper's own explanation of why the price went up.",
        ],
        "related": [
            ("Currency and shops", "../../systems/economy.md"),
            ("Objects and equipment", "objects.md"),
            ("Information and status", "information.md"),
        ],
        "entries": [
            "PLATINUM GOLD SILVER MONEY",
            "BUY LIST SELL VALUE",
            "PRICES PRICE",
            "DONATE CDONATE",
            "SPLIT",
            "HEALER",
        ],
    },
    {
        "path": "player/progression.md",
        "title": "Progression and Training",
        "audience": "a player gaining levels, learning skills, and spending practice",
        "intro": [
            "Experience, the two training verbs, quests, and the creation-time leftovers a player"
            " can still change: `outfit`, `restring`, and `gain`.",
            "`help skills` lists what your class can cast and at what level.",
        ],
        "related": [
            ("Progression systems", "../../systems/progression.md"),
            ("Skill groups", "../creation/groups.md"),
            ("Economy", "economy.md"),
        ],
        "entries": [
            "EXPERIENCE LEVEL XP",
            "PRACTICE",
            "TRAIN",
            "QUEST",
            "GAIN",
            "OUTFIT",
            "RESTRING",
            "SKILLS SPELLS",
            "PACK",
        ],
    },
    {
        "path": "player/clans.md",
        "title": "Clans",
        "audience": "a player in a clan or looking at one",
        "intro": [
            "The clan verb, the member verb, and the twelve clan pages that ship with the source.",
            "Only nine of those twelve are in the group file the corpus loads. The other three"
            " (`Predators`, `Darkness`, and `Justice`) come from `helpclan.are`, which is not in"
            " `area.lst`; the port loads a repaired copy so the pages answer. All twelve are"
            " background: `ClanTable` ships with no active clan, so none of them can be joined on"
            " a stock install.",
        ],
        "related": [
            ("Player rules", "../policy/player-rules.md"),
            ("Communication", "communication.md"),
            ("Session and account", "session.md"),
        ],
        "entries": [
            "CLAN",
            "MEMBER",
            "GUARDIANS",
            "ANGELS",
            "IRONHAWX",
            "KINDRED",
            "JEDI JEDIS",
            "MIDNIGHT",
            "UNFORGIVEN",
            "DARKMIST",
            "JUDGES",
            "Predators Preds Pred Predator",
            "Darkness Dark ness",
            "Justice Just ice",
        ],
    },
    {
        "path": "player/spells-buffs.md",
        "title": "Spells: Protection and Detection",
        "audience": "a spellcaster buffing themselves or a friend",
        "intro": [
            "The spells that add a flag or a modifier for a while. Every one of them lands as an"
            " affect with a duration, so the tick can expire it.",
        ],
        "related": [
            ("Affects and spells", "../../systems/affects-and-spells.md"),
            ("Spells: healing", "spells-healing.md"),
            ("Spells: harm", "spells-damage.md"),
        ],
        "entries": [
            "ARMOR",
            "BLESS",
            "SANCTUARY",
            "SHIELD STONE SKIN",
            "REFRESH",
            "FLY",
            "INFRAVISION",
            "INVIS MASS INVIS INVISIBLITY",
            "CONTINUAL LIGHT",
            "DETECT EVIL",
            "DETECT HIDDEN",
            "DETECT INVIS",
            "DETECT MAGIC",
            "DETECT POISON",
        ],
    },
    {
        "path": "player/spells-healing.md",
        "title": "Spells: Healing and Creation",
        "audience": "a spellcaster restoring a character or making something to eat",
        "intro": [
            "The cure ladder, the food and water spells, and `remove curse`. The `cure` rows share"
            " one topic with `heal`, so `help heal` and `help cure light` print the same page.",
        ],
        "related": [
            ("Affects and spells", "../../systems/affects-and-spells.md"),
            ("Spells: protection", "spells-buffs.md"),
            ("Progression and training", "progression.md"),
        ],
        "entries": [
            "CURE BLINDNESS",
            "CURE POISON",
            "CURE LIGHT CURE SERIOUS CURE CRITICAL HEAL",
            "REMOVE CURSE",
            "CREATE FOOD",
            "CREATE WATER",
            "CREATE SPRING",
        ],
    },
    {
        "path": "player/spells-damage.md",
        "title": "Spells: Harm",
        "audience": "a spellcaster attacking or weakening a target",
        "intro": [
            "Damage spells, the two conditions a caster can inflict, and the five breath weapons a"
            " dragon or a high-level mobile uses.",
            "Every blast here rolls a saving throw that halves the damage, so `help save` in the"
            " combat page is the other half of the story.",
        ],
        "related": [
            ("Affects and spells", "../../systems/affects-and-spells.md"),
            ("Combat", "combat.md"),
            ("Spells: protection", "spells-buffs.md"),
        ],
        "entries": [
            "ACID BLAST BURNING HANDS COLOUR SPRAY FIREBALL LIGHTNING BOLT MAGIC MISSILE SHOCKING GRASP",
            "CALL LIGHTNING",
            "CAUSE LIGHT CAUSE SERIOUS CAUSE CRITICAL HARM",
            "CHILL TOUCH",
            "FLAMESTRIKE",
            "EARTHQUAKE",
            "DISPEL EVIL",
            "ENERGY DRAIN",
            "BLINDNESS",
            "POISON",
            "SLEEP",
            "WEAKEN",
            "CURSE",
            "FAERIE FIRE",
            "FAERIE FOG",
            "ACID BREATH FIRE BREATH FROST BREATH GAS BREATH LIGHTNING BREATH",
        ],
    },
    {
        "path": "player/spells-utility.md",
        "title": "Spells: Movement and Utility",
        "audience": "a spellcaster moving, examining, or reshaping something",
        "intro": [
            "`cast` itself is the first topic here, because the syntax every other spell page"
            " assumes is described once. The rest move a character, read a fact, or make a"
            " permanent change to a piece of equipment.",
            "`help voodoo` is worth reading in full: it is the only way to reach a player who is"
            " hiding, and it needs a body part.",
        ],
        "related": [
            ("Affects and spells", "../../systems/affects-and-spells.md"),
            ("Movement", "movement.md"),
            ("Objects and equipment", "objects.md"),
        ],
        "entries": [
            "CAST",
            "PASS DOOR",
            "WORD OF RECALL",
            "TELEPORT",
            "SUMMON",
            "LOCATE OBJECT",
            "KNOW ALIGNMENT",
            "IDENTIFY",
            "CONTROL WEATHER",
            "CHANGE SEX",
            "CHARM PERSON",
            "DISPEL MAGIC CANCELLATION",
            "VENTRILOQUATE",
            "EMPOWER",
            "ENCHANT WEAPON",
            "ENCHANT ARMOR",
            "RESURRECT",
            "ANIMATE",
            "CONJURE",
            "VOODOO",
        ],
    },
    {
        "path": "creation/races.md",
        "title": "Races",
        "audience": "a new character choosing a race, and a player reading about one",
        "intro": [
            "The nineteen playable races, the one page of race rules, and the practice room note.",
            "Each race row states its stat maximums, its experience multiplier, and the skills it"
            " grants for free. `RaceTable` in the port carries the same numbers.",
        ],
        "related": [
            ("Classes", "classes.md"),
            ("Skill groups", "groups.md"),
            ("Progression systems", "../../systems/progression.md"),
        ],
        "entries": [
            "RACE HELP RACE RACES",
            "ROOMS",
            "DWARF DWARVES",
            "ELF ELVES",
            "HUMAN HUMANS MAN",
            "GIANT GIANTS",
            "PIXIE PIXIES",
            "HALFLING HALFLINGS",
            "HALFORC HALFORCS",
            "GOBLIN GOBLINS",
            "HALFELF HALFELVES",
            "AVIAN AVIANS",
            "GNOME GNOMES",
            "DRACONIAN DRACONIANS",
            "CENTAUR CENTAURS",
            "GNOLL GNOLLS",
            "HEUCUVA HEUCUVAS",
            "KENKU KENKUS",
            "MINOTAUR MINOTAURS",
            "SATYR SATYRS",
            "TITAN TITANS",
        ],
    },
    {
        "path": "creation/classes.md",
        "title": "Classes",
        "audience": "a new character choosing a class",
        "intro": [
            "The fourteen classes, the basic skills every character starts with, and the `class`"
            " verb that lists what a class may learn.",
        ],
        "related": [
            ("Races", "races.md"),
            ("Skill groups", "groups.md"),
            ("Progression systems", "../../systems/progression.md"),
        ],
        "entries": [
            "CLASS",
            "BASICS ROT BASICS",
            "MAGE MAGIC-USER MAGE BASICS MAGE DEFAULT",
            "CLERIC CLERIC BASICS CLERIC DEFAULT",
            "THIEF THIEF BASICS THIEF DEFAULT",
            "WARRIOR WARRIOR BASICS WARRIOR DEFAULT",
            "RANGER RANGER BASICS RANGER DEFAULT",
            "DRUID DRUID BASICS DRUID DEFAULT",
            "VAMPIRE VAMPIRE BASICS VAMPIRE DEFAULT",
            "WIZARD WIZARD BASICS WIZARD DEFAULT",
            "PRIEST PRIEST BASICS PRIEST DEFAULT",
            "MERCENARY MERCENARY BASICS MERCENARY DEFAULT",
            "GLADIATOR GLADIATOR BASICS GLADIATOR DEFAULT",
            "STRIDER STRIDER BASICS STRIDER DEFAULT",
            "SAGE SAGE BASICS SAGE DEFAULT",
            "LICH LICH BASICS LICH DEFAULT",
        ],
    },
    {
        "path": "creation/groups.md",
        "title": "Skill Groups",
        "audience": "a new character spending creation points",
        "intro": [
            "The eighteen skill groups, plus the three pages that explain the creation menu itself."
            " A group is a package price for a set of skills, and the first one a character takes is"
            " its class default.",
        ],
        "related": [
            ("Classes", "classes.md"),
            ("Combat skills", "skills-combat.md"),
            ("Progression systems", "../../systems/progression.md"),
        ],
        "entries": [
            "GROUP HEADER",
            "GROUP HELP",
            "MENU CHOICE",
            "GROUPS INFO PREMISE",
            "COMBAT",
            "CREATION",
            "BEGUILING",
            "BENEDICTIONS",
            "CURATIVE",
            "DETECTION",
            "DRACONIAN",
            "ENCHANTMENT",
            "ENHANCEMENT",
            "HARMFUL",
            "HEALING",
            "ILLUSION",
            "MALADICTIONS",
            "PROTECTIVE",
            "SHIELDING FIRESHIELD ICESHIELD SHOCKSHIELD",
            "TRANSPORT",
            "TRANSPORTATION",
            "WEATHER",
            "EXOTIC WEAPONS WEAPON WEAPONSMASTER AXE DAGGER FLAIL MACE POLEARM SPEAR SWORD WHIP",
        ],
    },
    {
        "path": "creation/skills-combat.md",
        "title": "Combat Skills",
        "audience": "a player training a fighting skill",
        "intro": [
            "The weapon and defence skills, including the four that add an extra attack. Each row"
            " states the class that may learn it, the level it arrives at, and what it costs in"
            " practice.",
        ],
        "related": [
            ("Combat", "../player/combat.md"),
            ("Skill groups", "groups.md"),
            ("Spells and skills", "skills-magic.md"),
        ],
        "entries": [
            "ATTACK",
            "BACKSTAB",
            "BASH",
            "BERSERK",
            "DIRT DIRT KICKING",
            "DISARM",
            "DODGE",
            "ENHANCED DAMAGE",
            "ENVENOM",
            "HAND TO HAND",
            "KICK",
            "PARRY",
            "RESCUE",
            "SHIELD BLOCK",
            "TRIP",
            "SECOND ATTACK",
            "THIRD ATTACK",
            "FOURTH ATTACK",
            "FIFTH ATTACK",
            "HIDE SNEAK",
        ],
    },
    {
        "path": "creation/skills-magic.md",
        "title": "Spell Skills",
        "audience": "a caster checking what a class skill does",
        "intro": [
            "The class skills that behave like spells without being in a spell group: the two"
            " detection skills, the holy and unholy attacks, the two transport skills, and the four"
            " that change how fast a character acts.",
        ],
        "related": [
            ("Spells: harm", "../player/spells-damage.md"),
            ("Combat skills", "skills-combat.md"),
            ("Skill groups", "groups.md"),
        ],
        "entries": [
            "DETECT GOOD",
            "DISPEL GOOD",
            "RECHARGE",
            "DEMONFIRE",
            "RAY OF TRUTH",
            "HOLY WORD",
            "PORTAL",
            "NEXUS",
            "HEAT METAL",
            "PLAGUE",
            "FRENZY",
            "CALM",
            "HASTE",
            "SLOW",
            "GIANT STRENGTH",
            "CHAIN LIGHTNING",
            "SCAN FARSIGHT",
            "MASS HEALING",
            "PROTECTION GOOD PROTECTION EVIL",
            "CREATE ROSE",
            "FLOATING DISC",
            "FIREPROOF",
        ],
    },
    {
        "path": "creation/skills-utility.md",
        "title": "General Skills",
        "audience": "a player using a skill that is not a weapon or a spell",
        "intro": [
            "The skills that read, repair, steal, hide, or make a character learn faster. `wands`,"
            " `staves`, and `scrolls` are the three item skills, and a character without them"
            " fails at the item verbs.",
        ],
        "related": [
            ("Objects and equipment", "../player/objects.md"),
            ("Combat skills", "skills-combat.md"),
            ("Preferences", "../player/preferences.md"),
        ],
        "entries": [
            "WANDS STAVES SCROLLS",
            "FAST HEALING",
            "MEDITATION",
            "LORE",
            "HAGGLE HAGGLING",
            "PEEK",
            "PICK PICK LOCK",
            "STEAL@group.are",
            "ALIAS UNALIAS",
        ],
    },
    {
        "path": "policy/player-rules.md",
        "title": "Player Rules",
        "audience": "a player reading the rules they are held to",
        "intro": [
            "The rules of the game as the source states them: the general rules, the clan rules,"
            " the player-killing and player-stealing policy, and the note about immortals.",
            "These are the same records `help rules` and `help clanrules` print in game.",
        ],
        "related": [
            ("Notices", "notices.md"),
            ("Staff rules", "staff-rules.md"),
            ("Clans", "../player/clans.md"),
        ],
        "entries": [
            "RULES",
            "CLANRULES",
            "PKILL PKILLING PKILLER PLAYER KILLING PSTEAL PSTEALING PLAYER STEALING",
            "IMMORTAL IMMORT GOD WIZARD WIZ",
        ],
    },
    {
        "path": "policy/staff-rules.md",
        "title": "Staff Rules",
        "audience": "an immortal reading the conduct expected of them",
        "intro": [
            "What an immortal may and may not do, the duty ladder by rank, and the two channel"
            " topics an immortal is expected to understand.",
            "`help commandments` is the one page every new immortal is told to read.",
        ],
        "related": [
            ("Staff moderation", "../staff/moderation.md"),
            ("Staff channels", "../staff/channels.md"),
            ("Player rules", "player-rules.md"),
        ],
        "entries": [
            "COMMANDMENTS LAWS GOD RULES GODS",
            "JOBS",
            "WIZNET",
            "WIZHELP",
        ],
    },
    {
        "path": "policy/notices.md",
        "title": "Login Notices",
        "audience": "a player reading what the server prints as they connect",
        "intro": [
            "The message of the day, the immortal message of the day, and the greeting block a"
            " connection sees before it asks for a name.",
            "The five greeting records are placeholders in the shipped data, and the port prints"
            " the login banner instead, but the topics still answer.",
        ],
        "related": [
            ("Legal notices", "../legal/credits.md"),
            ("Player rules", "player-rules.md"),
            ("Session and account", "../player/session.md"),
        ],
        "entries": [
            "MOTD",
            "IMOTD",
            "LOGIN",
            "GREETING1",
            "GREETING2",
            "GREETING3",
            "GREETING4",
            "GREETING5",
        ],
    },
    {
        "path": "legal/credits.md",
        "title": "Licences and Credits",
        "audience": "anybody checking who wrote the game and what they permit",
        "intro": [
            "The DikuMud, Merc, ROM, and RoT notices, and the command that prints them. These"
            " records are reproduced word for word and are never renamed or retitled, because the"
            " upstream licences require them to stay readable by every player.",
            "`credits` in game is `help diku`, so the first topic on this page is what a player"
            " sees when they ask who made the game.",
        ],
        "related": [
            ("Third-party notices", "../../../THIRD-PARTY-NOTICES.md"),
            ("Login notices", "../policy/notices.md"),
            ("Help sources", "../appendix/sources.md"),
        ],
        "entries": [
            "DIKU",
            "CREDITS",
            "AUTHORS",
            "ROT@rot.are",
            "ROM@rot.are",
            "MERC@rot.are",
            "ROT ROT14 ROT1.4@licensing.are",
            "ROM ROM24 ROM2.4@licensing.are",
            "MERC MERC21 MERC2.1@licensing.are",
        ],
    },
    {
        "path": "staff/channels.md",
        "title": "Staff Channels",
        "audience": "an immortal speaking on a staff channel",
        "intro": [
            "The channel verbs that only immortals hold, and the two topics that explain the"
            " wiznet and the help listing behind it.",
            "`smote` is the staff emote: it reaches every immortal and never a player.",
        ],
        "related": [
            ("Staff moderation", "moderation.md"),
            ("Staff world control", "world.md"),
            ("Wiznet systems", "../../systems/communication.md"),
        ],
        "entries": [
            "ECHO GECHO PECHO",
            "SMOTE",
            "IMMTALK :",
        ],
    },
    {
        "path": "staff/moderation.md",
        "title": "Staff Moderation",
        "audience": "an immortal punishing, watching, or moving a player",
        "intro": [
            "The punishment ladder, the flags that silence or hide a character, the body switch,"
            " and the two verbs that look inside another session.",
            "`help advance` and `help trust` are here because they change a character's standing,"
            " which is the same kind of decision as a punishment.",
        ],
        "related": [
            ("Staff rules", "../policy/staff-rules.md"),
            ("Staff world control", "world.md"),
            ("Staff tools", "../../operations/staff-tools.md"),
        ],
        "entries": [
            "FREEZE",
            "TWIT PARDON",
            "WIZSLAP",
            "SLAY",
            "DISCONNECT",
            "ALLOW BAN PERMBAN",
            "DENY WIPE",
            "DUPE",
            "PROTECT",
            "RESTORE",
            "PEACE",
            "FORCE",
            "LOG SNOOP",
            "SWITCH RETURN",
            "NOCHANNEL NOCLAN NOEMOTE NORESTORE NOSHOUT NOTELL NOTITLE",
            "HOLYLIGHT INVIS WIZINVIS",
            "INCOGNITO GHOST",
            "ADVANCE",
            "TRUST",
            "WEDPOST",
            "RECOVER",
        ],
    },
    {
        "path": "staff/world.md",
        "title": "Staff World Control",
        "audience": "an immortal moving themselves, loading anything, or editing the world",
        "intro": [
            "Building verbs, travel verbs, and the two that stop the process. `help set` and"
            " `help flag` are the field editors, and between them they can change almost any"
            " number on a character, an object, or a room.",
            "`help reboot` and `help shutdown` are the only two rows in the table that can end the"
            " process, which is why the source makes a builder spell shutdown out in full.",
        ],
        "related": [
            ("Staff moderation", "moderation.md"),
            ("OLC editors", "olc.md"),
            ("Staff tools", "../../operations/staff-tools.md"),
        ],
        "entries": [
            "GOTO",
            "TRANSFER TELEPORT",
            "AT",
            "POOFIN POOFOUT",
            "LOAD",
            "PURGE",
            "CLONE",
            "SET",
            "STRING",
            "SIGN",
            "MQUEST MPOINT",
            "GSET",
            "VNUM",
            "MEMORY",
            "STAT",
            "MWHERE",
            "SOCKETS",
            "RANDCLAN",
            "REBOOT SHUTDOWN",
            "WIZLOCK NEWLOCK",
        ],
    },
    {
        "path": "staff/olc.md",
        "title": "OLC Help",
        "audience": "a builder inside the area editors",
        "intro": [
            "The twenty-two builder topics from `olc.hlp`, which is loaded as the fifth corpus"
            " file: the five editors, the dice fields, the room reset list, and the per-item-type"
            " value vocabulary `oedit` asks for.",
            "Every one of these is reachable at level 0, so a mortal can read the editor help even"
            " though the commands behind it are gated.",
        ],
        "related": [
            ("OLC editors", "../../scripting/olc.md"),
            ("Area file specification", "../../formats/area-file-spec.md"),
            ("Staff world control", "world.md"),
        ],
        "entries": [
            "OLC EDIT",
            "ALIST",
            "AEDIT",
            "REDIT",
            "EXIT",
            "OEDIT",
            "MEDIT",
            "HITDICE",
            "MANADICE",
            "DAMDICE",
            "RESETS",
            "MOB_AC",
            "ITEM_LIGHT",
            "ITEM_STAFF_WAND",
            "ITEM_SCROLL_POTION_PILL",
            "ITEM_ARMOR",
            "ITEM_WEAPON",
            "WEAPON_DICE",
            "ITEM_CONTAINER",
            "ITEM_DRINK",
            "ITEM_FOOD",
            "ITEM_MONEY",
        ],
    },
]

PAGE_OF = {}


def assign(records):
    """Maps every record to one page, and fails loudly on a gap or a duplicate claim.

    A claim is a keyword key, or ``key@file`` when the same keywords are defined by two
    files, as ``steal`` is and as ``rot``, ``rom``, and ``merc`` are.
    """
    by_key = {}

    for record in records:
        by_key.setdefault(key_of(record), []).append(record)

    claimed = {}
    owner = {}

    for page in PAGES:
        for claim in page["entries"]:
            key, _, wanted = claim.partition("@")
            key = " ".join(key.split())

            if key not in by_key:
                raise SystemExit(f"{page['path']} claims '{claim}', which no help record defines.")

            candidates = [item for item in by_key[key] if id(item) not in claimed]

            if wanted:
                candidates = [item for item in candidates if item["file"] == wanted]
                if not candidates:
                    raise SystemExit(f"{page['path']} claims '{claim}', which matches no free record.")

            if not candidates:
                raise SystemExit(
                    f"'{claim}' is claimed by {owner[key]} already. Use KEY@file when two files "
                    "define the same keywords."
                )

            if len(candidates) > 1:
                raise SystemExit(
                    f"'{claim}' matches {len(candidates)} records. Name the file with KEY@file."
                )

            claimed[id(candidates[0])] = page["path"]
            owner[key] = page["path"]

    missing = [record for record in records if id(record) not in claimed]

    if missing:
        names = ", ".join(f"{key_of(record)}@{record['file']}" for record in missing[:20])
        raise SystemExit(f"{len(missing)} help record(s) are on no page: {names}")

    grouped = {page["path"]: [] for page in PAGES}

    for record in records:
        grouped[claimed[id(record)]].append(record)
        PAGE_OF[id(record)] = next(page for page in PAGES if page["path"] == claimed[id(record)])

    return grouped


def render_all(records):
    """Returns every output file, as a path relative to docs/game mapped to its text."""
    grouped = assign(records)
    files = {}

    for page in PAGES:
        files[page["path"]] = render_page(page, grouped[page["path"]])

    files["appendix/topic-index.md"] = render_index(records)
    return files


def main(argv):
    records = load_records()
    files = render_all(records)

    if "--check" in argv:
        stale = []

        for relative, text in sorted(files.items()):
            path = OUT_DIR / relative

            if not path.exists() or path.read_text(encoding="utf-8") != text:
                stale.append(relative)

        if stale:
            print(f"{len(stale)} page(s) are out of date: " + ", ".join(stale))
            return 1

        print(f"{len(files)} pages match the help data.")
        return 0

    for relative, text in sorted(files.items()):
        path = OUT_DIR / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8", newline="\n")

    print(f"Wrote {len(files)} pages and {len(records)} help records into {OUT_DIR}.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
