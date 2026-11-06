# The Game Help Manual

**Status:** Reference. Every `help` topic the server can print, sorted by
audience, reproduced from the loaded help data. Checked against the port on
2026-11-05.

RotMud answers `help <topic>` from 352 records: 344 from the ROT 1.4 area
corpus, 3 licence entries from `content/licensing.are`, and 5 from the port's
own `content/game-help.are`. This manual is those records, page by page, so the
text is readable without a client, a login, or a running server.

The pages are generated. `tools/generate_help_docs.py` reads the same files the
boot reads, in the same order, and writes everything under this directory except
this page and [Help sources](appendix/sources.md). Edit the script, not the
pages, then rerun it.

## How the game answers help

`help` is a linear scan in load order and the first record whose keywords match
wins. Matching is `is_name` prefix semantics: `gua` matches `guard`, and
`guardian` does not. Several words may each match a different keyword, so
`help pick lock` reaches the record whose keywords are `'PICK LOCK'`.

A record at level 0 or above prints its keyword line as a header before the
body. A record at level -1 does not, which is why the licence pages read as
plain prose. The one exception is `imotd`, whose header is suppressed whatever
its level says. A long body is paged at the reader's `scroll` setting. No match
prints `No help on that word.`

## Trust bands

| Level | Count | Who can read it |
| --- | --- | --- |
| -1 | 166 | Every character. No keyword header. |
| 0 | 138 | Every character. The keyword header is printed. |
| 101 | 1 | Hero and above, which is the `sign` builder topic. |
| 102 to 110 | 47 | Immortal and above, banded by the rank the source grants each verb. |

There are no records between level 1 and 100, so a mortal sees exactly the -1
and 0 rows.

## The pages

Player topics, everything a character can type:

- [Session and account](player/session.md): 9 topics. Password, title,
  description, quit, delete, reroll, AFK, and deaf.
- [Preferences](player/preferences.md): 10 topics. Prompt, colour, brief,
  autos, aliases, and the flag setting.
- [Information and status](player/information.md): 14 topics. Score, who,
  where, time, tick, affects, the map, and the story page.
- [Communication](player/communication.md): 7 topics. Say, tell, reply, the
  channels, emotes, boards, and reports.
- [Movement and position](player/movement.md): 8 topics. Walking, exits, rest,
  follow, order, recall, and gates.
- [Objects and equipment](player/objects.md): 10 topics. Get, drop, wear,
  containers, food, and the four item-casting verbs.
- [Combat](player/combat.md): 6 topics. Damage, death, consider, flee, steal,
  and surrender.
- [Money and shops](player/economy.md): 6 topics. The three coin tiers, the
  shop verbs, donate, split, and the healer.
- [Progression and training](player/progression.md): 9 topics. Experience,
  practice, train, quest, gain, outfit, restring, and the skill list.
- [Clans](player/clans.md): 14 topics. The clan and member verbs plus the
  twelve clan pages that ship with the source.

Spells, split by what they do:

- [Protection and detection](player/spells-buffs.md): 14 topics.
- [Healing and creation](player/spells-healing.md): 7 topics.
- [Harm](player/spells-damage.md): 16 topics.
- [Movement and utility](player/spells-utility.md): 20 topics, starting with
  `cast` itself.

Character creation, the topics a new character is offered:

- [Races](creation/races.md): 21 topics.
- [Classes](creation/classes.md): 16 topics.
- [Skill groups](creation/groups.md): 23 topics, including the creation menu.
- [Combat skills](creation/skills-combat.md): 20 topics.
- [Spell skills](creation/skills-magic.md): 22 topics.
- [General skills](creation/skills-utility.md): 9 topics.

Rules and notices:

- [Player rules](policy/player-rules.md): 4 topics. The rules, the clan rules,
  the player-killing policy, and the note on immortals.
- [Staff rules](policy/staff-rules.md): 4 topics. The commandments, the duty
  ladder, wiznet, and wizhelp.
- [Login notices](policy/notices.md): 8 topics. The two message-of-the-day
  pages and the greeting block.
- [Licences and credits](legal/credits.md): 9 topics. The four upstream notices
  and the command that prints them.

Staff topics:

- [Staff channels](staff/channels.md): 3 topics. Echo, smote, and immtalk.
- [Staff moderation](staff/moderation.md): 21 topics. The punishment ladder,
  the silence flags, body switching, and snooping.
- [Staff world control](staff/world.md): 20 topics. Travel, load, set, string,
  clone, the dumps, and the two verbs that stop the process.
- [OLC help](staff/olc.md): 22 topics. The editors, the dice fields, and the
  per-item-type value vocabulary.

Reference:

- [Keyword index](appendix/topic-index.md): every keyword in lookup order, with
  the page that reproduces it.
- [Help sources](appendix/sources.md): which file each record comes from, what
  the generator changed, and what is still unreachable.

## What the pages preserve

The wording is untouched. Two transforms are applied and are disclosed on every
page that needs them:

- ROT brace colour tokens (`{x`, `{G`, and `{{` for a literal brace) are
  removed, because a Markdown page has no colour state.
- Tabs are expanded to eight-column stops, because a renderer does not align
  them the way a terminal does.

Nothing else moves. A body that opens with a period keeps it in the source as a
guard against the loader's whitespace skip, and the manual drops it exactly as
`do_help` does. Lines that Markdown would read as structure, such as a leading
`*` in the MOTD, are escaped so they render as the asterisk they are.
`HelpManualTests` re-reads the same records and asserts that every one appears
once and that its words survive the round trip.

## Regenerating

```bash
python3 tools/generate_help_docs.py           # rewrite docs/game
python3 tools/generate_help_docs.py --check   # fail if a page has drifted
```

`--check` exits non-zero when a page on disk differs from what the data says, so
it belongs in the same step as a help change. The pages and the data are also
pinned by the test:

```bash
dotnet test tests/RotMud.Tests/RotMud.Tests.csproj --filter "FullyQualifiedName~HelpManualTests"
```

## Related

- [The quickstart](../quickstart.md): a real session, including `help` output.
- [Command dispatch](../reference/commands.md): how a typed line is resolved
  before `help` ever sees it.
- [Area file specification](../formats/area-file-spec.md): the `#HELPS` grammar
  these records are written in.
- [Documentation style](../development/documentation.md): the rules these pages
  follow.
