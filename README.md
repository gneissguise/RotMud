# RotMud

RotMud is a ground-up reimplementation of the ROT 1.4 MUD engine, a ROM-based
codebase, in modern C# on .NET. The original C source under `rot14-src/` is the
**RoT MUD v1.4 with OLC** archive published by jordan@itbacon.com in 2023, and it
is treated as behavioral ground truth. The port preserves ROT's mechanics, area
file format, command table, and ANSI color system while replacing the C runtime
with a high-throughput, zero-allocation .NET engine.

## Status

Playable and complete. Area ingestion, the engine, the WebSocket transport, all 306 command rows, OLC, MobProgs, the C# REPL, the browser client,
SQLite persistence, a Native AOT main server, and an optional JIT scripting sidecar are in place.
The only open item is optional milestone 0.9 (CI); see the [roadmap](ROADMAP.md) for the milestone
ledger.

## Project documents

- [Roadmap](ROADMAP.md)
- [Contributing](CONTRIBUTING.md)
- [Changelog](CHANGELOG.md)
- [Reference documentation](docs/README.md)
- [License](LICENSE)
- [Third-party notices](THIRD-PARTY-NOTICES.md)

## Provenance

The C code this port reimplements is not the 1990s RoT 1.4 tarball. It is the
**RoT MUD v1.4 with OLC 2023** distribution, published by jordan@itbacon.com on
11 September 2023:

| Item | Value |
| --- | --- |
| Announcement | <https://itbacon.com/2023/09/11/rot-mud-v1-4-with-olc-2023/> |
| Archive | <https://itbacon.com/mud/files/rot1.4wolc2023.tgz> |
| Archive author and provider | jordan@itbacon.com |
| In this repository | `rot14-src/`, committed unmodified and read only |

That archive is RoT 1.4 with Oasis OLC, packaged so it builds on a current
Ubuntu, with a short `rot14-src/README` that records its own 2023 changes: the
default port 4001 and the who-file trigger on 4080, `rot.who` written under
`/tmp`, and the Midgaard donation pit changed from a container to a pit so that
`donate` works. The port's behaviour is verified against that tree and nothing
in it is edited, so the notices and licence files it ships keep travelling with
a build that includes it.

The C engine itself is credited to the chain in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md): Russ Walsh for RoT 1.4, Russ
Taylor for ROM 2.4 beta, Michael Chastain, Michael Quan, and Mitchell Tse for
Merc Diku Mud, and Sebastian Hammer, Michael Seifert, Hans Henrik Staerfeldt,
Tom Madsen, and Katja Nyboe for DikuMud.

## Design principles

- Deterministic single-threaded game loop driven by `PeriodicTimer` at 4 pulses
  per second (250 ms). Network reader threads never mutate the world directly.
- Zero-allocation hot paths: `ReadOnlySpan<char>`, `stackalloc`, and
  `System.Buffers.SearchValues<char>`. No `.Split()`, `Substring()`, `Regex`,
  or LINQ in dispatch, lexing, or ticks.
- 64-bit flag vectors (`ulong` and `[Flags] enum : ulong`) for act, affected,
  shield, wear, and room flags.
- WebSocket transport over Kestrel with an xterm.js browser client, replacing
  Telnet.
- MobProgs are parsed once at boot and run by an AOT-safe interpreter over the
  same `ProgContext` surface. The Roslyn transpiler and compiler remain for
  tooling and tests; they are not on the server's runtime path.
- Modern persistence: SQLite (WAL) relational shell plus a JSON document body,
  with Argon2id password hashing.

## Requirements

- .NET 11 SDK or later (projects target `net11.0`)

## Build, test, run

Build the solution:

```
dotnet build
```

`src/RotMud.Server` is the Native AOT main app. `dotnet run` is the development JIT build;
publish the AOT binary with:

```bash
dotnet publish src/RotMud.Server -c Release -r linux-x64 -p:PublishAot=true
```

After a feature change, run the unit and integration suites:

```bash
tools/test-unit.sh
tools/test-integration.sh
```

They are the automatic verification loop. Every other classification is on
demand: run one when it is asked for, or when a release gate calls for it. Each
has a single command that prints what it found and exits nonzero on a failure.

| Classification | Command | What it answers |
| --- | --- | --- |
| Unit | `tools/test-unit.sh` | Pure logic, parsers, commands, the world in memory, the source and layout scans, and the regression goldens |
| Integration | `tools/test-integration.sh` | Boot, migrations, repositories, the frame-level protocol, the OLC round trip, and the served site |
| End to end and QA | `tools/test-e2e.sh` | The browser, the JIT-only loopback REPL library, and the real WebSocket pipeline, plus [the QA checklist](docs/development/qa-checklist.md) for what a person has to judge |
| Security | `tools/test-security.sh` | Password policy and the PHC ceilings, the staff rank matrix, transport limits, injection and traversal, log leaks, the package audit, and the fuzz corpus |
| Performance | `tools/test-perf.sh` | Allocation budgets in process and the benchmark baseline |
| Smoke | `tools/smoke.sh` | A built server boots, logs in, plays, and stops; `--release` also migrates a database copy first |
| Load | `tools/k6.sh performance`, `load`, `stress` | Latency, throughput, and the memory a staircase settles at, over the wire |
| WebSocket journey | `tools/ws-journey.sh` | The protocol as one readable terminal session, socket in another process |
| REPL journey | `tools/repl-journey.sh` | The C# session as one readable terminal session, over a pty |
| Everything | `tools/test-all.sh` | The five dotnet suites in order, stopping at the first failure |

The five projects split the old single suite by verification classification;
`tests/classification.json` records the mapping and the class each file belongs
to, and [the test inventory](docs/development/test-inventory.md) is the catalogue.

Coverage is opt-in:

```bash
dotnet tool restore
tools/coverage.sh
```

It runs all five suites under the collector, merges them into
`artifacts/coverage/report`, and fails when a production assembly drops below
`tools/coverage-floors.json`.

Mutation testing is scheduled rather than part of the fast loop:

```bash
tools/mutation.sh
```

It mutates a baseline slice of Core and Commands, writes the reports under
`artifacts/mutation`, and fails below `tools/mutation-floors.json`. Add `--full`
to mutate everything and report without gating.

Fuzzing runs the SharpFuzz harness:

```bash
tools/fuzz.sh
```

The seeded pass needs no AFL and replays the committed corpus. Set
`FUZZ_AFL_SECONDS=60` to add an AFL run when `afl-fuzz` is installed; crash
files land in `artifacts/fuzz/crashes`.

System performance, load, and stress run through Grafana k6:

```bash
tools/smoke.sh
tools/k6.sh performance
tools/k6.sh load
tools/k6.sh stress
```

Each scenario boots a throwaway server on an ephemeral port with a temporary
database and measures the browser protocol over WebSocket. The three load
scenarios write their summaries under `artifacts/k6`; `tools/smoke.sh` keeps
nothing, so it can be run after every build. `tools/k6.sh --check` only verifies
the k6 binary and that every script inspects.

`tools/k6-stack.sh up` starts Prometheus and Grafana on loopback for the runs
that want history rather than one summary: `tools/k6-stack.sh run load` pushes a
run and prints the same paragraph as `tools/k6.sh load`, and a provisioned
dashboard draws throughput, latency, and check rates across runs. The stack is
optional, so every scenario still passes with nothing running.

`tools/smoke.sh --release --database <backup>` is the deploy gate. It copies the
database with SQLite's own backup, applies the shipped migrations to the copy,
requires the ledger to agree that nothing is pending, counts the copy against the
source, and only then runs the same smoke pass against it, so the upgrade is
proven before a player meets it. The source file is read once and never written.

Two journeys keep what crossed the wire, for a person to read rather than for a
number to pass:

```bash
tools/ws-journey.sh
tools/repl-journey.sh
```

The first drives one WebSocket session with `websocat` in another process and
keeps `artifacts/ws/transcript.log`; the second drives the C# session over a pty
with `socat` and keeps one transcript per connection under `artifacts/repl`. Both
accept `--check`, which prints the client tools they found and parses the step
file without booting a server.

The browser journeys drive the served client in Chromium, so they need a browser
once per machine:

```bash
tools/playwright-install.sh
```

Without it those cases report as skipped, with the command in the reason, and the
rest of the suite stays green.

Security and hygiene are one gate:

```bash
tools/security-check.sh
```

It fails on a vulnerable package, a formatting change, a secret when `gitleaks`
is installed, or a test that hangs past the runner's deadline. `--fast` skips
the suite, and reports land under `artifacts/security`.

### Run the server

From source, in the development loop:

```bash
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

`dotnet run` uses the `http` launch profile in
`src/RotMud.Server/Properties/launchSettings.json`, which sets the Development
environment and binds `http://localhost:5286`. The `https` profile also binds
`https://localhost:7029`:

```bash
dotnet run --project src/RotMud.Server/RotMud.Server.csproj --launch-profile https
```

Pass `--no-launch-profile` for Kestrel's default `http://localhost:5000`, and set
`ASPNETCORE_URLS` to choose any other address or a wider interface:

```bash
dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile
ASPNETCORE_URLS=http://0.0.0.0:5000 dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile
```

Read the `Now listening on:` line at boot. That URL serves the browser client,
the WebSocket endpoint, and `/healthz`, which answers with the loaded counts.

A built binary, started from the project directory so that `wwwroot` and the
relative settings resolve:

```bash
dotnet build RotMud.slnx -c Release
cd src/RotMud.Server
ASPNETCORE_URLS=http://127.0.0.1:5000 dotnet bin/Release/net11.0/RotMud.Server.dll
```

A published build, which is how a deployment runs:

```bash
dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -o ./publish
cd publish
ASPNETCORE_URLS=http://0.0.0.0:5000 \
RotMud__AreasDirectory=/srv/rotmud/rot14-src/area \
RotMud__AreasListPath=/srv/rotmud/rot14-src/area/area.lst \
RotMud__LicensingHelpPath=/srv/rotmud/content/licensing.are \
RotMud__ExtraHelpPath=/srv/rotmud/content/game-help.are \
RotMud__MigrationsDirectory=/srv/rotmud/migrations \
RotMud__DatabasePath=/var/lib/rotmud/rotmud.db \
dotnet RotMud.Server.dll
```

The publish directory ships `wwwroot`, but not `rot14-src`, `content`, or
`migrations`, and no `RotMud.slnx` sits above it, so every relative setting
resolves inside that directory. Copy the game data beside the DLL, or point the
keys at absolute paths as above; only the database directory has to be writable.
Add `--self-contained` to publish when the target machine has no .NET runtime.

In VS Code, `rotmud: run` starts Development on `http://localhost:5000` without a
launch profile, and the `RotMud: Server (open browser)` launch configuration (F5)
runs the Debug build and opens the URL from the boot line.

The C# session is not part of the main AOT app. It is the optional JIT sidecar:
`dotnet run --project src/RotMud.Scripting.Sidecar -- --interactive` opens a local
`> ` session over the sidecar's own world. `--port` and `--token` start the TCP
evaluator the main app uses when `RotMud__Scripting__Mode=Sidecar`. `tools/smoke.sh`
and `tools/k6.sh` boot throwaway servers of their own on ephemeral ports, so
neither is a way to host a game.

### Connect to the server

| Client | Use |
| --- | --- |
| Browser | `http://localhost:5286/`, the xterm.js client, which opens `/ws` on the page's own origin |
| Terminal, `websocat` | `websocat --text --no-line ws://127.0.0.1:5286/ws` |
| Any WebSocket client | Open `/ws` and send text frames, one line per message |
| C# session | `dotnet run --project src/RotMud.Scripting.Sidecar -- --interactive`, over the sidecar world |
| Health | `curl http://localhost:5286/healthz` |

Use the port the boot printed. `websocat --text` on its own runs its line mode,
which collapses the server's `\r\n` breaks into spaces; `--no-line` preserves
them, so use it whenever you intend to read the output. Add
`--binary-prefix='@BIN@'` to see the binary control frames and to send one.
`client.hello` is optional: the server sends `server.hello` as soon as the
upgrade completes, and a name as the first text frame works without it. The
wire contract is in [the WebSocket protocol](docs/protocol/websocket.md).

A minimal Node client, which prints server text and ignores control frames:

```bash
node --input-type=module -e '
const socket = new WebSocket("ws://127.0.0.1:5286/ws");
socket.onmessage = (event) => {
  if (typeof event.data === "string") process.stdout.write(event.data);
};
process.stdin.on("data", (chunk) => socket.send(chunk.toString()));
'
```

Behind a TLS proxy the scheme is `wss://`, and a browser's `Origin` must appear
in `RotMud:Web:AllowedOrigins`; an empty list allows the page's own origin only.

Run the benchmarks (always in Release):

```
dotnet run -c Release --project benchmarks/RotMud.Benchmarks
```

### The original C engine, side by side

`rot14-src/` is the behavioral ground truth, and `tools/rot14-stack.sh` runs a copy of it in a
container so a ported behavior can be compared with the engine that defines it. The tree is the
RoT MUD v1.4 with OLC 2023 archive published by jordan@itbacon.com, and [the provenance
section](#provenance) records where to get it and how to verify the copy:

```bash
tools/rot14-stack.sh up
telnet 127.0.0.1 4001
tools/rot14-stack.sh logs
tools/rot14-stack.sh down
```

`up` builds the source with GCC in C17 mode, installs `csh` for `area/startup`, and links the
system `libcrypt` the Makefile expects. The telnet port is published on `127.0.0.1:4001` and the
who-file trigger on `127.0.0.1:4080`; set `MUD_ROT14_PORT` or `MUD_ROT14_WWW_PORT` to change the
host side. Both are published on loopback only; edit the `ports` entries in `compose.yaml` to
publish them on another address. Characters, logs, and the god list live in named volumes, so they survive `down`;
`down --purge` deletes them. `status`, `shell`, `build`, and `--check` are the other commands.
The engine saves a character on `save` or `quit` and has no SIGTERM handler, so quit in game before
`down`; otherwise the container is stopped after the five second grace period.

The image runs as a non-root user and is never part of a gate: no test suite builds it or starts
it. To make the first character an Implementor, log in once and `quit` to save, then edit
`/opt/rot14/player/<Name>` from `tools/rot14-stack.sh shell` and set `Levl` to `110` and `Sec` to
`9`. The upstream README calls that field `Lvl`; the file and the loader use `Levl`.

`tools/parity.sh` plays one shared scenario against both engines and writes a comparison report:

```bash
tools/parity.sh --check
tools/parity.sh
```

The run is isolated in its own compose project, ports, and SQLite database, keeps both transcripts,
and writes `artifacts/parity/<timestamp>/report.md`. It is a comparison tool, not a gate. [Parallel
parity runs](docs/development/parity-runs.md) covers the step file, the comparison modes, and how to
read a report.

### The local `.env` file

A server started from `src/RotMud.Server` (which is the content root, so that is where the file
goes) reads a `.env` beside it at startup. Every `KEY=VALUE` line sets a process variable that is
not already defined, so a real environment always wins. It is git-ignored: copy the committed
`.env.example` from the repository root and fill in what you need.

```
cp .env.example src/RotMud.Server/.env
```

The main app reads the file for its normal settings. The C# session has no in-process
login in the AOT app; start the sidecar separately:

```
# local interactive REPL over the sidecar world
dotnet run --project src/RotMud.Scripting.Sidecar -- --interactive

# or the TCP evaluator used by the main app's `eval`
dotnet run --project src/RotMud.Scripting.Sidecar -- --port 4041 --token change-me
RotMud__Scripting__Mode=Sidecar \
RotMud__Scripting__Sidecar__Port=4041 \
RotMud__Scripting__Sidecar__Token=change-me \
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

The main AOT app registers no development account. `docs/development/aot.md` has the boundary,
and `docs/scripting/repl-guide.md` the session itself.

## VS Code tasks

Run `Tasks: Run Task` and pick one of:

- `rotmud: build`: build `RotMud.slnx`.
- `rotmud: test`: run the xUnit suite.
- `rotmud: verify`: build the solution, then run the tests.
- `rotmud: run`: start the server in a background terminal.
- `rotmud: benchmark`: full BenchmarkDotNet run.
- `rotmud: benchmark (smoke)`: one dry job per benchmark, for a quick check.

To run the server and open it in a browser, start the
`RotMud: Server (open browser)` launch configuration. It opens the URL that
Kestrel logs once the app is listening.

## Layout

- `src/RotMud.Core`: domain model, flags, currency, dice, vitals.
- `src/RotMud.IO`: area lexer and loader, ROM 2.4 normalization, ANSI parser.
- `src/RotMud.Commands`: command table and interpreter.
- `src/RotMud.Headless`: Native AOT proof host for the engine layers.
- `src/RotMud.MobProg`: AOT-safe MobProg AST, parser, interpreter, and program index.
- `src/RotMud.Scripting`: MobProg transpiler/compiler and the Roslyn REPL, JIT only.
- `src/RotMud.Scripting.Client`: AOT-safe sidecar client, options, and disabled evaluator.
- `src/RotMud.Scripting.Sidecar`: JIT console and TCP evaluator that host the Roslyn scripting session.
- `src/RotMud.Server`: Kestrel/WebSocket host, game loop, persistence, Native AOT published.
- `src/RotMud.Server.Repl`: JIT-only loopback REPL library, used by the REPL tests.
- `tests/RotMud.Tests.Unit`, `.Integration`, `.E2E`, `.Security`, `.Performance`:
  the five xUnit suites, split by verification classification. `tests/classification.json`
  records which project owns each file.
- `tests/RotMud.TestKit`: shared builders, fakes, temporary resources, and the
  `FixtureCorpus` helper that resolves `tests/fixtures`.
- `tests/fixtures`: the checked-in fixture corpus: a small area, miniature
  licence help entries, a legacy board file, and a one-table migration pair.
- `benchmarks/RotMud.Benchmarks`: BenchmarkDotNet harness for hot-path measurements.
- `content/`: engine-owned game data that is not part of the read-only reference
  tree. Today that is `licensing.are`, which supplies the `merc`, `rom`, and `rot`
  help entries the upstream licences require.
- `rot14-src/`: original C source and area files (behavioral ground truth), the
  RoT MUD v1.4 with OLC 2023 archive, committed unmodified.

## License

RotMud's own C# code is MIT licensed; see [LICENSE](LICENSE).

The engine is a port of RoT 1.4, which descends from ROM 2.4 beta, Merc Diku
Mud, and DikuMud. The reference tree is the RoT MUD v1.4 with OLC 2023 archive
published by jordan@itbacon.com; [Provenance](#provenance) records the URL and
the archive hash. Those upstream terms are not MIT and they bind this
repository as a whole. They forbid selling the code or operating the game for
profit, require the original authors to appear in the login sequence, require a
`credits` command and the `diku`, `merc`, `rom`, and `rot` help entries, forbid
naming the game ROM or Rivers of Mud, and require the licence texts to travel
with the source. The full terms, and where each obligation is met, are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); the originals live in
`rot14-src/doc/`.

If you run a public instance, four duties cannot be handled in code:

- Keep the `diku`, `merc`, `rom`, and `rot` help entries unedited, and do not
  strip the credit lines from the login banner.
- Do not charge money for access, and do not sell the code.
- Keep the game reachable from the public internet, per the RoT terms.
- Notify the DikuMud creators and the ROM author before opening the game.
