# RotMud Reference Documentation

Deep-dive manuals for the RotMud engine. They record two things: the behavior of
the ROT 1.4 source under `ROT1_4Src/`, and how the C# port implements it. Start
with [the quickstart](quickstart.md) to get a server running, then come back
here for the area you are working on. The repository `README.md` has the build
steps and `ROADMAP.md` has the milestone state.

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
| Get a server running | [Quickstart](quickstart.md), [runbook](operations/runbook.md) |
| Understand the engine | [Topology](architecture/overview.md), [vitals and position](systems/vitals-and-position.md), [combat](systems/combat.md), [engine mechanics](systems/engine-mechanics.md), [area format](formats/area-file-spec.md) |
| Work on networking | [Topology](architecture/overview.md), [WebSocket protocol](protocol/websocket.md), [browser client](client/web-terminal.md) |
| Build or edit areas | [Area format](formats/area-file-spec.md), [flags](formats/bitvectors-and-flags.md), [OLC](scripting/olc.md) |
| Work on scripting | [MobProgs](scripting/mobprogs-and-roslyn.md), [REPL](scripting/repl-guide.md) |
| Work on persistence | [Schema](persistence/schema.md), [security](architecture/security.md) |
| Operate a server | [Runbook](operations/runbook.md), [security](architecture/security.md) |
| Write documentation | [Documentation style](development/documentation.md) |

New here? [The quickstart](quickstart.md) is five minutes from a clone to a
fight, a shop, and a live C# session.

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
  grammar found under `ROT1_4Src/area/`.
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

## Scripting

- [MobProgs and the Roslyn pipeline](scripting/mobprogs-and-roslyn.md): legacy
  script syntax to in-memory CIL.
- [Admin REPL guide](scripting/repl-guide.md): connecting to and using the live
  C# REPL.
- [REPL API reference](scripting/repl-api.md): every name a submission can reach,
  the flag vectors, the constant tables, and what is out of reach.
- [REPL cookbook](scripting/repl-cookbook.md): working recipes for character,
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
- [Schema migrations](operations/migrations.md): the six `--migrate` verbs, the
  snapshot workflow, the refusals, and how to verify a release.
- [Staff tools](operations/staff-tools.md): the command dumps, staff travel, the
  connection directory, wiznet, logging and snooping, switching bodies, the
  stat dumps, the pager, and the password exchange.
- [Code audit](development/code-audit.md): the 2026-11-04 snapshot of server, core, IO,
  command, and scripting defects, the severity rubric, what was checked and found safe, and
  the remediation waves planned in `ROADMAP.md`.
- [Testing and benchmarking](development/testing.md): test layers,
  determinism, corpus tests, and the BenchmarkDotNet harness.
- [Test inventory](development/test-inventory.md): what each test class pins,
  layer by layer.
- [Documentation style](development/documentation.md): status lines, voice,
  example rules, and the checks to run before committing a doc change.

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
| `fight.c`, `update.c` | [Combat](systems/combat.md), [vitals and position](systems/vitals-and-position.md), [engine mechanics](systems/engine-mechanics.md) |
| `mob_prog.c`, `tables.c` | [MobProgs](scripting/mobprogs-and-roslyn.md) |
| `olc.c`, `olc_act.c`, `olc_save.c` | [OLC editors](scripting/olc.md) |
| `save.c`, `player/` | [Persistence](persistence/schema.md) |
| `class.c`, `const.c`, `skills.c` | [Progression](systems/progression.md) |

## Conventions

- `ROT1_4Src/` is behavioral ground truth. Where a document and the C source
  disagree, the C source wins and the document is corrected.
- Source paths are cited per section so claims can be verified.
- Milestone references map to `ROADMAP.md`.
- Use "mobile" for a creature at runtime. "Mob" is acceptable in legacy
  contexts such as MobProg, `#MOBILES`, and the `mob` command prefix.
- Use "player character" in prose. Use PC and NPC only where the abbreviation
  is already established in the same section.
- Use "hit points" in prose, and `Hit` or `MaxHit` for domain fields.
- Write plain punctuation. No em dashes or en dashes.
- The reference set was last checked against `ROT1_4Src/` and the port on 2026-11-04.

## Maintenance

- Update a document in the same change as the code or area behavior it
  describes.
- When a documented constant changes, update every table that repeats it.
- When a design contract is superseded, record the decision under `## Development log`
  in `CHANGELOG.md` and correct the document; do not leave both versions in place.
- Before committing, check relative links, fenced code blocks, and dashes.

