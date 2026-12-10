# RotMud

RotMud is a C# 15 / .NET 11 reimplementation of the RoT 1.4 MUD engine, which descends from ROM
2.4, Merc Diku Mud, and DikuMud. The original C source in `rot14-src/` is the specification: the
port keeps its mechanics, area file format, command table, and ANSI colour system, and replaces the
C runtime with one deterministic .NET server.

Two facts explain most of the design. The world is a single cyclic object graph that exactly one
thread may touch, and every hot path is measured at zero allocations. [ARCHITECTURE.md](ARCHITECTURE.md)
covers both in about 150 lines.

## Status

Playable and complete: area ingestion, the engine, the WebSocket transport, all 306 command rows,
OLC, MobProgs, the admin REPL, the browser client, SQLite persistence, a Native AOT server, and the
scripting evaluator. The only open item is optional milestone 0.9 (CI); [the roadmap](ROADMAP.md) has
the ledger.

## Documents

| Document | What it answers |
| --- | --- |
| [ARCHITECTURE.md](ARCHITECTURE.md) | How the engine is built: pulse loop, threading, allocation, where each C file went |
| [CONTRIBUTING.md](CONTRIBUTING.md) | How to add a command or a spell, run the suites, and open a pull request |
| [docs/README.md](docs/README.md) | The reference manuals, indexed by task |
| [docs/quickstart.md](docs/quickstart.md) | First boot and first login |
| [ROADMAP.md](ROADMAP.md) | What is planned, in milestones |
| [CHANGELOG.md](CHANGELOG.md) | Everything that happened, dated |
| [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) | The upstream licences and every obligation they create |
| [LICENSE](LICENSE) | MIT for the C# code |

## Provenance

The C code this port reimplements is not the 1990s RoT 1.4 tarball. It is the **RoT MUD v1.4 with
OLC 2023** distribution:

| Item | Value |
| --- | --- |
| Announcement | <https://itbacon.com/2023/09/11/rot-mud-v1-4-with-olc-2023/> |
| Archive | <https://itbacon.com/mud/files/rot1.4wolc2023.tgz> |
| Archive author and provider | <jordan@itbacon.com> |
| In this repository | `rot14-src/`, committed unmodified and read only |

That archive is RoT 1.4 with Oasis OLC, packaged to build on a current Ubuntu, with a short
`rot14-src/README` recording its own 2023 changes: the default port 4001 and the who-file trigger on
4080, `rot.who` written under `/tmp`, and the Midgaard donation pit changed from a container to a pit
so `donate` works. Nothing in the tree is edited, so the notices and licence files it ships keep
travelling with every build.

The engine is credited to the chain in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md): Russ Walsh
for RoT 1.4, Russ Taylor for ROM 2.4 beta, Michael Chastain, Michael Quan, and Mitchell Tse for Merc
Diku Mud, and Sebastian Hammer, Michael Seifert, Hans Henrik Staerfeldt, Tom Madsen, and Katja Nyboe
for DikuMud.

## Authorship

The C# engine, the tests, and these documents are co-written by
[Justin Greisiger Frost](https://github.com/gneissguise) (maintainer) and GitHub Copilot, used as an
AI pair programmer in Visual Studio Code. Copilot drafts under the rules in
[CONTRIBUTING.md](CONTRIBUTING.md), and a person reviews and verifies every change before it is
committed. Copilot has no authorship claim on the upstream C code; those credits stay with the
original authors.

## Design principles

- **One writer.** A deterministic loop at 4 pulses per second (250 ms) is the only code allowed to
  mutate the world. Socket readers, the evaluator, and background workers hand work to it.
- **Zero allocation on hot paths.** `ReadOnlySpan<char>`, `ref struct` scanners, `stackalloc`, and
  `SearchValues<char>`; no `Split`, `Substring`, `Regex`, or LINQ in dispatch, lexing, or ticks.
  `AllocationBudgetTests` holds the budgets.
- **64-bit flags.** `ulong` and `[Flags] enum : ulong` for act, affected, shield, wear, and room
  flags, matching `flag_convert` in the C source.
- **The browser is the client.** WebSocket over Kestrel with an xterm.js terminal, instead of Telnet.
- **MobProgs are parsed, not compiled.** Each `#MOBPROGS` record becomes a typed tree at boot and is
  walked by an interpreter at runtime: no reflection, no generated code, and an AOT-closed image.
- **Modern persistence.** A SQLite (WAL) relational shell with a JSON document body, and Argon2id
  password hashing.

## Requirements

- .NET 11 SDK, which `global.json` pins. Builds and tests need nothing else.
- `python3` for the table generators and the load-test gates; Docker for the reference and release
  stacks; `k6` for the load scenarios; `clang` and a linker for a Native AOT publish.

## Build, test, run

```bash
dotnet build RotMud.slnx
tools/test-unit.sh && tools/test-integration.sh
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

Read the `Now listening on:` line at boot: that URL serves the browser client, `/ws`, and `/healthz`.
[docs/quickstart.md](docs/quickstart.md) walks the first login.

[Build, test, run, and publish](docs/development/build-and-run.md) has every other route: the publish
shapes, the RID rules, a focused test filter, the load gates, and the `.env` file. Nothing else in
this repository repeats those commands.

## Layout

| Path | Contents |
| --- | --- |
| `src/RotMud.Core` | Entities, flags, vitals, currency, dice, affects, tables, ANSI transform, pulse constants |
| `src/RotMud.IO` | `AreaSpanLexer`, `.are` loading, ROM 2.4 normalization |
| `src/RotMud.Commands` | Interpreter, command table, verbs, combat, spells, OLC |
| `src/RotMud.MobProg` | MobProg lexer, typed AST, interpreter |
| `src/RotMud.Server` | Kestrel and WebSocket host, pulse loop, persistence, scripting, REPL, headless runner |
| `tests/` | Five xUnit suites, `RotMud.TestKit`, fixtures, and the k6 scripts |
| `benchmarks/RotMud.Benchmarks` | BenchmarkDotNet harness for the hot paths |
| `content/` | Everything the server reads at runtime: `area/`, `migrations/`, `wwwroot/`, the help files, and `data/` for the database. See [content/README.md](content/README.md) |
| `rot14-src/` | The read-only C reference. The server never reads it; the parity harness and content export do |

## License

RotMud's own C# code is MIT licensed; see [LICENSE](LICENSE).

The engine is a port of RoT 1.4, which descends from ROM 2.4 beta, Merc Diku Mud, and DikuMud. Those
upstream terms are not MIT and they bind this repository as a whole. They forbid selling the code or
running the game for profit, require the original authors in the login sequence, require a `credits`
command and the `diku`, `merc`, `rom`, and `rot` help entries, forbid naming the game ROM or Rivers of
Mud, and require the licence texts to travel with the source. The full terms, and where each
obligation is met, are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); the originals live in
`rot14-src/doc/`.

Four duties of a public instance cannot be handled in code:

- Keep the `diku`, `merc`, `rom`, and `rot` help entries unedited, and do not strip the credits from
  the login banner.
- Do not charge for access, and do not sell the code.
- Keep the game reachable from the public internet, per the RoT terms.
- Notify the DikuMud creators and the ROM author before opening the game.
