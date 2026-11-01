# RotMud Reference Documentation

Deep-dive manuals for the RotMud engine. They record two things: the behavior of
the ROT 1.4 source under `ROT1_4Src/`, and the target design of the C# port.
They are reference material, not tutorials. Start with the repository
`README.md` for build steps and `ROADMAP.md` for implementation status.

## Document status

Every document opens with a **Status** line using one of these labels:

| Label | Meaning |
| --- | --- |
| Design contract | The target behavior. The code may not exist yet. |
| Reference | Verified behavior of the C source or an implemented module. Includes the format, command, and glossary references. |
| Operator guide | Instructions for running or administering the server. |
| Living document | The repository `README.md`, `ROADMAP.md`, and `CHANGELOG.md`, updated with every change. |

Design contracts are still binding. When implementation and a design contract
disagree, either the code or the document must be corrected in the same change.

## Reading paths

| Goal | Order |
| --- | --- |
| Understand the engine | [Topology](architecture/overview.md), [engine mechanics](systems/engine-mechanics.md), [area format](formats/area-file-spec.md) |
| Work on networking | [Topology](architecture/overview.md), [WebSocket protocol](protocol/websocket.md), [browser client](client/web-terminal.md) |
| Build or edit areas | [Area format](formats/area-file-spec.md), [flags](formats/bitvectors-and-flags.md), [OLC](scripting/olc.md) |
| Work on scripting | [MobProgs](scripting/mobprogs-and-roslyn.md), [REPL](scripting/repl-guide.md) |
| Work on persistence | [Schema](persistence/schema.md), [security](architecture/security.md) |
| Operate a server | [Runbook](operations/runbook.md), [security](architecture/security.md) |

## Architecture

- [System topology](architecture/overview.md): network I/O, the deterministic
  pulse loop, and the threading boundary.
- [Security model](architecture/security.md): authentication, authorization,
  transport, input handling, and audit.

## Protocol

- [WebSocket protocol](protocol/websocket.md): framing, control messages,
  login states, masking, heartbeat, and close codes.

## Systems

- [Engine mechanics](systems/engine-mechanics.md): vitals, stun, combat,
  regeneration, currency, entity graph, and area resets.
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
- [ANSI and prompt](reference/ansi-and-prompt.md): brace tokens, SGR mappings,
  channel overrides, and prompt expansion.

## Scripting

- [MobProgs and the Roslyn pipeline](scripting/mobprogs-and-roslyn.md): legacy
  script syntax to in-memory CIL.
- [Admin REPL guide](scripting/repl-guide.md): connecting to and using the live
  C# REPL.
- [OLC editors](scripting/olc.md): area, room, object, mobile, and program
  editors, gating, and save rules.

## Persistence

- [Schema and cryptography](persistence/schema.md): SQLite WAL, the JSON
  character document, and Argon2id parameters.
- [Save path](persistence/save-path.md): how a save travels from the pulse loop
  to disk, what is stored, and where the port deviates from ROT.

## Operations and development

- [Operations runbook](operations/runbook.md): build, ports, configuration,
  startup, shutdown, health checks, backups, and incident procedures.
- [Testing and benchmarking](development/testing.md): test layers,
  determinism, corpus tests, and the BenchmarkDotNet harness.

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
| `fight.c`, `update.c` | [Engine mechanics](systems/engine-mechanics.md) |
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
- The reference set was last checked against `ROT1_4Src/` on 2026-10-24.

## Maintenance

- Update a document in the same change as the code or area behavior it
  describes.
- When a documented constant changes, update every table that repeats it.
- When a design contract is superseded, record the decision under `## Development log`
  in `CHANGELOG.md` and correct the document; do not leave both versions in place.
- Before committing, check relative links, fenced code blocks, and dashes.

