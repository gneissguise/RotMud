# RotMud Reference Documentation

Deep-dive manuals for the RotMud engine. They record two things: the behavior of
the ROT 1.4 source under `rot14-src/`, and how the C# port implements it. Start
with [the quickstart](quickstart.md) to get a server running, then come back
here for the area you are working on. The repository `README.md` has every
build, test, run, and publish route, and `ROADMAP.md` has the milestone state.
The engine and these manuals are co-written by
[Justin Greisiger Frost](https://github.com/gneissguise) (maintainer) and
GitHub Copilot, as the repository `README.md` records under Authorship.

## Document status

Every document opens with a **Status** line: one of the labels below, then one
sentence saying what the page covers, then the date it was last checked against
the port.

| Label | Meaning |
| --- | --- |
| Reference | Verified behavior of the C source or an implemented module. Includes the format, command, and glossary references. |
| Operator guide | Instructions for running or administering the server. |
| Design contract | The target behavior for work not yet built. The code does not exist yet. |
| Living document | The repository `README.md`, `ROADMAP.md`, and `CHANGELOG.md`, updated with every change. |

When the code and a page disagree, the code wins and the page is corrected in
the same change. There are no design contracts at the moment, because every
phase is implemented.

## Reading paths

| Goal | Order |
| --- | --- |
| Get a server running | [Quickstart](quickstart.md), [build, test, run, and publish](development/build-and-run.md), [runbook](operations/runbook.md) |
| Build, test, run, or publish | [Build, test, run, and publish](development/build-and-run.md), [runbook](operations/runbook.md), [Native AOT](development/aot.md) |
| Connect a client | [Quickstart](quickstart.md), [WebSocket protocol](protocol/websocket.md), [browser terminal](client/web-terminal.md) |
| Understand the engine | [Architecture](../ARCHITECTURE.md), [topology](architecture/overview.md), [vitals and position](systems/vitals-and-position.md), [combat](systems/combat.md), [engine mechanics](systems/engine-mechanics.md), [area format](formats/area-file-spec.md) |
| Work on networking | [Topology](architecture/overview.md), [WebSocket protocol](protocol/websocket.md), [browser client](client/web-terminal.md) |
| Build or edit areas | [Area format](formats/area-file-spec.md), [flags](formats/bitvectors-and-flags.md), [OLC](scripting/olc.md), [item authoring](operations/item-authoring.md), [item editing](operations/item-editing.md), [item flags](operations/item-flags.md), [item cookbook](operations/item-cookbook.md) |
| Read the game's own help | [Game help manual](game/README.md), [keyword index](game/appendix/topic-index.md) |
| Add a command or a spell | [Architecture](../ARCHITECTURE.md), [Contributing](../CONTRIBUTING.md) |
| Work on scripting | [MobProgs](scripting/mobprogs-and-roslyn.md), [REPL](scripting/repl-guide.md) |
| Work on persistence | [Schema](persistence/schema.md), [security](architecture/security.md) |
| Operate a server | [Runbook](operations/runbook.md), [security](architecture/security.md) |
| Verify a change | [Testing and benchmarking](development/testing.md), [k6 load and stress](development/k6.md), [Native AOT](development/aot.md), [test inventory](development/test-inventory.md), [QA checklist](development/qa-checklist.md), [documents](development/documentation.md) |
| Write documentation | [Documentation style](development/documentation.md) |

New here? [The quickstart](quickstart.md) is five minutes from a clone to a
fight, a shop, and a live admin REPL.

### Verify a change

Five steps, in this order, and the first is the only one a feature change has to
do on its own:

1. Run the automatic loop, `tools/test-unit.sh` and `tools/test-integration.sh`.
   [Testing and benchmarking](development/testing.md#2-running-tests) says why
   those two and nothing else.
2. Run the classification the change belongs to: `tools/test-e2e.sh` for the
   browser and the pipeline, `tools/test-security.sh` for a credential, a
   command gate, or an input path, `tools/test-perf.sh` for a hot path. The
   table in [the test inventory](development/test-inventory.md#where-each-classification-lives)
   maps a classification to its project, its folders, its command, and the
   catalogue section that says what is already pinned.
3. Read the catalogue before writing a case, because most surfaces already have
   one: [the test inventory](development/test-inventory.md).
4. Walk [the QA checklist](development/qa-checklist.md) if the change is
   something a person judges rather than a case, and the terminal journey
   (`tools/ws-journey.sh`) if it touched the wire.
5. Update `ROADMAP.md` and `CHANGELOG.md`, then propose the commit, as
   [CONTRIBUTING](../CONTRIBUTING.md) states.

The release gate is a superset: `tools/security-check.sh`, `tools/smoke.sh`
including `--release` against a database copy, `tools/k6.sh` for performance,
load, and stress, and the coverage and mutation floors. `tools/k6-stack.sh up`
adds a Prometheus and Grafana pair on loopback for reading the load numbers
across runs, which no gate depends on.

## Architecture

- [System topology](architecture/overview.md): network I/O, the deterministic
  pulse loop, and the threading boundary.
- [Security model](architecture/security.md): authentication, authorization,
  transport, input handling, and audit.

## Protocol

- [WebSocket protocol](protocol/websocket.md): framing, control messages,
  login states, masking, heartbeat, and close codes.

## Systems

- [Engine mechanics](systems/engine-mechanics.md): the hub for the engine
  manuals, listing every page below and the invariants that apply across them.
- [Vitals and position](systems/vitals-and-position.md): the three vitals, the
  stun counter, `update_pos`, the position and door verbs, containers, food and
  drink, and how a room is read.
- [Combat](systems/combat.md): the violence round, the damage ladder, the
  eleven skills, who may be attacked, and what a death leaves behind.
- [Regeneration](systems/regeneration.md): hit, mana, and movement gain, the
  four condition counters, the light timer, and the idle timer and the void.
- [Movement](systems/movement.md): sector costs, the flight and haste
  modifiers, gates walked as exits, and the drifting chain.
- [Equipment](systems/equipment.md): what wearing a piece does, the two affect
  lists, the two-handed rules, and item decay.
- [Affects and spells](systems/affects-and-spells.md): the affect engine, the
  tick that ages an affect, casting order, every spell family, the weapon procs,
  the elemental shields, the pets a spell can make, and `identify`.
- [Communication](systems/communication.md): channel gating, the three spoken
  ranges, tells and their buffer, follow and group links, and clans.
- [Currency and shops](systems/economy.md): the three tiers, the carry weight
  coin costs, and the buy and sell price ladder.
- [World, time, and resets](systems/world-and-time.md): the entity graph, the
  game clock and weather, the player clock, the tick order, area resets, mobile
  movement, special procedures, and the music phase.
- [Play and display](systems/play-and-display.md): how a typed line is rewritten,
  colour, emotes, the six boards, and the three routines that describe a
  character or an object.
- [Classes, races, and progression](systems/progression.md): class and race
  tables, experience cost, level gain, and skills.

## Formats

- [Area file specification](formats/area-file-spec.md): the legacy `.are`
  grammar found under `content/area/`.
- [Bitvectors and flags](formats/bitvectors-and-flags.md): letter tokens to
  64-bit masks for act, affected, shield, wear, room, item, offense, immunity,
  form, part, communication, and wiznet flags.

## Reference

- [Command dispatch](reference/commands.md): ordered table, prefix matching,
  position, level, and tier gating.
- [Command catalogue](reference/command-catalogue.md): what the twenty most-used
  verbs need and what they refuse, with a real session behind every quotation.
- [Command implementations](reference/command-implementations.md): what the
  handler behind each verb does, grouped by what a player is doing.
- [ANSI and prompt](reference/ansi-and-prompt.md): brace tokens, SGR mappings,
  channel overrides, and prompt expansion.

## Data tables

- [Weapon catalogue](items/weapons.csv): every weapon in the booted corpus, one
  row per prototype, with vnum, class, level, dice, affects, weight, and cost.
  Regenerate with `tools/generate_weapon_table.py`.
- [Armor catalogue](items/armor.csv): every armor prototype in the booted
  corpus, with its equip slot, the four armor classes, affects, weight, and
  cost. Regenerate with `tools/generate_armor_table.py`.
- [Consumables catalogue](items/consumables.csv): food, drink, fountains,
  potions, pills, and scrolls in the booted corpus, with the type-specific
  values, affects, weight, and cost. Regenerate with
  `tools/generate_consumable_table.py`.
- [Area catalogue](items/areas.csv): the 57 areas in the booted corpus, in load
  order, with vnum range, mobile level range and mean, room, mobile, and object
  counts, shops, specials, MobProgs, reset counts, security, builders, and
  credits. Regenerate with `tools/generate_area_table.py`.
- [Skill and group catalogue](items/skill-groups.csv): one row per skill, class,
  and class group, with the creation cost, nested group path, minimum position,
  and the class's learn level and rating. Regenerate with
  `tools/generate_skill_table.py`.

## Game manual

The text the server prints for `help`, sorted by audience. Every page is
reproduced from the loaded help data by `tools/generate_help_docs.py`, and
`HelpManualTests` asserts that all 352 records appear once, word for word.

- [The game help manual](game/README.md): what the pages are, the trust bands,
  how `help` resolves a topic, and how to regenerate the set.
- [Session and account](game/player/session.md): password, title, description,
  quit, delete, reroll, AFK, and deaf.
- [Preferences](game/player/preferences.md): prompt, colour, brief, autos,
  aliases, and the flag setting.
- [Information and status](game/player/information.md): score, who, where,
  time, tick, affects, the map, and the story page.
- [Communication](game/player/communication.md): say, tell, reply, the channels,
  emotes, boards, and reports.
- [Movement and position](game/player/movement.md): walking, exits, rest,
  follow, order, recall, and gates.
- [Objects and equipment](game/player/objects.md): get, drop, wear, containers,
  food, and the four item-casting verbs.
- [Combat](game/player/combat.md): damage, death, consider, flee, steal, and
  surrender.
- [Money and shops](game/player/economy.md): the three coin tiers, the shop
  verbs, donate, split, and the healer.
- [Progression and training](game/player/progression.md): experience, practice,
  train, quest, gain, outfit, restring, and the skill list.
- [Clans](game/player/clans.md): the clan and member verbs plus the twelve clan
  pages that ship with the source.
- [Spells: protection and detection](game/player/spells-buffs.md): the spells
  that add a flag or a modifier.
- [Spells: healing and creation](game/player/spells-healing.md): the cure
  ladder, the food and water spells, and remove curse.
- [Spells: harm](game/player/spells-damage.md): the damage spells, the
  conditions a caster can inflict, and the five breath weapons.
- [Spells: movement and utility](game/player/spells-utility.md): `cast` itself,
  the travel spells, and the permanent enchantments.
- [Races](game/creation/races.md): the nineteen playable races and the race
  rules page.
- [Classes](game/creation/classes.md): the fourteen classes and the basic
  skills every character starts with.
- [Skill groups](game/creation/groups.md): the eighteen groups and the creation
  menu.
- [Combat skills](game/creation/skills-combat.md): the weapon and defence
  skills, including the four extra attacks.
- [Spell skills](game/creation/skills-magic.md): the class skills that behave
  like spells without being in a spell group.
- [General skills](game/creation/skills-utility.md): the skills that read,
  repair, steal, hide, or make a character learn faster.
- [Player rules](game/policy/player-rules.md): the rules, the clan rules, and
  the player-killing policy.
- [Staff rules](game/policy/staff-rules.md): the commandments, the duty ladder,
  wiznet, and wizhelp.
- [Login notices](game/policy/notices.md): the two message-of-the-day pages and
  the greeting block.
- [Licences and credits](game/legal/credits.md): the DikuMud, Merc, ROM, and RoT
  notices, reproduced word for word.
- [Staff channels](game/staff/channels.md): echo, smote, and immtalk.
- [Staff moderation](game/staff/moderation.md): the punishment ladder, the
  silence flags, body switching, and snooping.
- [Staff world control](game/staff/world.md): travel, load, set, string, clone,
  the dumps, and the two verbs that stop the process.
- [OLC help](game/staff/olc.md): the editors, the dice fields, and the
  per-item-type value vocabulary.
- [Keyword index](game/appendix/topic-index.md): every keyword in lookup order,
  with the page that reproduces it.
- [Help sources](game/appendix/sources.md): which file each record comes from,
  what the generator changed, and what is still unreachable.

## Scripting

- [MobProgs and the interpreter](scripting/mobprogs-and-roslyn.md): the parsed
  script syntax as a typed tree.
- [Admin language guide](scripting/repl-guide.md): connecting to and using the admin
  REPL.
- [Admin language API](scripting/repl-api.md): every name a submission can reach,
  the flag vectors, the constant tables, and what is out of reach.
- [Admin language cookbook](scripting/repl-cookbook.md): working recipes for character,
  mobile, room, and area repairs, plus the audits.
- [OLC editors](scripting/olc.md): area, room, object, mobile, and program
  editors, gating, and save rules.

## Persistence

- [Schema and cryptography](persistence/schema.md): SQLite WAL, the tables, the
  migration ledger, and Argon2id parameters.
- [The character document](persistence/save-document.md): the JSON body in
  `characters.data`, its version chain, and a real stored row.
- [Save path](persistence/save-path.md): how a save travels from the pulse loop
  to disk, what is stored, and where the port deviates from ROT.

## Operations and development

- [Quickstart](quickstart.md): build, run, connect, and play in five minutes,
  with real transcripts of a game session and a REPL session.
- [Operations runbook](operations/runbook.md): build, ports, configuration,
  startup, shutdown, health checks, backups, and incident procedures.
- [Release packaging and installation](operations/release.md): the container
  build, the release tarball, `install.sh`, `update.sh`, and `uninstall.sh`,
  the systemd unit, the container stack, ssh deployment, ownership, rollback,
  and removal.
- [Schema migrations](operations/migrations.md): the six `--migrate` verbs, the
  snapshot workflow, the refusals, and how to verify a release.
- [Staff tools](operations/staff-tools.md): the command dumps, staff travel, the
  connection directory, wiznet, logging and snooping, switching bodies, the
  stat dumps, the pager, and the password exchange.
- [Item authoring](operations/item-authoring.md): building a weapon, an armor
  piece, or a consumable with `oedit`, the builder-security gate, the value slots
  per item type, and how `asave` stores the result.
- [Item editing](operations/item-editing.md): giving an existing weapon or armor
  its affects with `addaffect` and `addapply`, the full `set obj` field set, and
  `string obj`.
- [Item flags](operations/item-flags.md): the extra, wear, and weapon vectors on a
  weapon or armor, the `oedit` route and the `flag obj` route, the word tables,
  the four operations, and the slot and spelling traps.
- [Item cookbook](operations/item-cookbook.md): worked recipes for finding an item,
  cloning one, building a prototype from an old one, and retuning stats, with the
  transcripts behind each step.
- [Code audit](development/code-audit.md): the 2026-11-04 snapshot of server, core, IO,
  command, and scripting defects, the severity rubric, what was checked and found safe, and
  the remediation waves planned in `ROADMAP.md`.
- [Testing and benchmarking](development/testing.md): test layers,
  determinism, corpus tests, and the BenchmarkDotNet harness.
- [Native AOT and the scripting modes](development/aot.md): the one AOT
  app, the MobProg interpreter, the evaluator, the loopback admin REPL, and
  the publish and run commands.
- [Test inventory](development/test-inventory.md): what each test class pins,
  layer by layer.
- [QA checklist](development/qa-checklist.md): the manual checks a person runs before
  a release, and what automation already answers.
- [Documentation style](development/documentation.md): status lines, voice,
  example rules, and the checks to run before committing a doc change.
- [Parallel parity runs](development/parity-runs.md): playing one scenario
  against the original C engine and the port, the step file, the comparison
  modes, and how to read the report.

## Client

- [Browser terminal](client/web-terminal.md): xterm.js setup, rendering, input,
  masking, resize, and reconnect.

## Glossary

- [Glossary](GLOSSARY.md): project vocabulary.

## Legal

- [Third-party notices](../THIRD-PARTY-NOTICES.md): the DikuMud, Merc, ROM, and
  RoT licence texts, the attribution chain, and where each obligation is met.
- [Project licence](../LICENSE): MIT for the original C#, with the upstream
  scope spelled out.

## Source map

| C source | Primary documentation |
| --- | --- |
| `db.c`, `db2.c` | [Area file specification](formats/area-file-spec.md), [flags](formats/bitvectors-and-flags.md) |
| `comm.c` | [Topology](architecture/overview.md), [ANSI and prompt](reference/ansi-and-prompt.md), [WebSocket protocol](protocol/websocket.md) |
| `interp.c` | [Command dispatch](reference/commands.md) |
| `help.are`, `group.are`, `rot.are`, `olc.hlp` | [Game help manual](game/README.md), [help sources](game/appendix/sources.md) |
| `fight.c`, `update.c` | [Combat](systems/combat.md), [vitals and position](systems/vitals-and-position.md), [engine mechanics](systems/engine-mechanics.md) |
| `mob_prog.c`, `tables.c` | [MobProgs](scripting/mobprogs-and-roslyn.md) |
| `olc.c`, `olc_act.c`, `olc_save.c` | [OLC editors](scripting/olc.md) |
| `save.c`, `player/` | [Persistence](persistence/schema.md) |
| `class.c`, `const.c`, `skills.c` | [Progression](systems/progression.md) |

## Conventions

- `rot14-src/` is behavioral ground truth. Where a document and the C source
  disagree, the C source wins and the document is corrected. The tree is the
  RoT MUD v1.4 with OLC 2023 archive from itbacon.com, published by
  [jordan@itbacon.com](mailto:jordan@itbacon.com); [the third-party notices](../THIRD-PARTY-NOTICES.md#provenance-of-the-reference-tree)
  record its URL, size, and hash.
- Source paths are cited per section so claims can be verified.
- Milestone references map to `ROADMAP.md`.
- Use "mobile" for a creature at runtime. "Mob" is acceptable in legacy
  contexts such as MobProg, `#MOBILES`, and the `mob` command prefix.
- Use "player character" in prose. Use PC and NPC only where the abbreviation
  is already established in the same section.
- Use "hit points" in prose, and `Hit` or `MaxHit` for domain fields.
- Write plain punctuation. No em dashes or en dashes.
- The reference set was last checked against `rot14-src/` and the port on 2026-11-04.

## Maintenance

- Update a document in the same change as the code or area behavior it
  describes.
- When a documented constant changes, update every table that repeats it.
- When a design contract is superseded, record the decision under `## Development log`
  in `CHANGELOG.md` and correct the document; do not leave both versions in place.
- Before committing, check relative links, fenced code blocks, and dashes.
