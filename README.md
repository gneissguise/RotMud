# RotMud

RotMud is a ground-up reimplementation of the ROT 1.4 MUD engine, a ROM-based
codebase, in modern C# on .NET. The original C source under `rot14-src/` is the
**RoT MUD v1.4 with OLC** archive published by jordan@itbacon.com in 2023, and it
is treated as behavioral ground truth. The port preserves ROT's mechanics, area
file format, command table, and ANSI color system while replacing the C runtime
with a high-throughput, zero-allocation .NET engine.

## Status

Playable and complete. Area ingestion, the engine, the WebSocket transport, all 306 command rows, OLC, MobProgs, the C# REPL, the browser client,
SQLite persistence, a single Native AOT server, and a scripting evaluator are in place.
The only open item is optional milestone 0.9 (CI); see the [roadmap](ROADMAP.md) for the milestone
ledger.

## Project documents

- [Architecture](ARCHITECTURE.md)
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

## Authorship

The C# engine, the tests, and these documents are co-written by
[Justin Greisiger Frost](https://github.com/gneissguise) (maintainer) and
GitHub Copilot, used as an AI pair programmer inside Visual Studio Code.
Copilot drafts and edits under the rules in [CONTRIBUTING.md](CONTRIBUTING.md),
and a person reviews and verifies every change before it is committed.
Copilot has no authorship claim on the upstream C code under `rot14-src/`;
those credits stay with the original authors in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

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
- MobProgs are parsed once at boot and run by a reflection-free interpreter over the
  same `ProgContext` surface. The Roslyn transpiler and compiler remain for
  tooling and tests; they are not on the server's runtime path.
- Modern persistence: SQLite (WAL) relational shell plus a JSON document body,
  with Argon2id password hashing.

## Requirements

- .NET 11 SDK or later (projects target `net11.0`)

## Build, test, run, publish

Four things to do with the code. Each section lists every supported route and the output it
produces.

### Build

`dotnet build` compiles the managed assemblies and never runs the Native AOT compiler. By
default the output is a framework-dependent DLL that needs the .NET 11 runtime; `--self-contained`
copies that runtime beside the DLL, but the output is still managed:

| What | Command | Output |
| --- | --- | --- |
| Debug, whole solution | `dotnet build` or `dotnet build RotMud.slnx` | `src/RotMud.Server/bin/Debug/net11.0/RotMud.Server.dll` |
| Release, whole solution | `dotnet build RotMud.slnx -c Release` | `src/RotMud.Server/bin/Release/net11.0/RotMud.Server.dll` |
| One project | `dotnet build src/RotMud.Server/RotMud.Server.csproj` | that project's `bin/<configuration>/net11.0` |
| RID-specific managed build | `dotnet build src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64` | `src/RotMud.Server/bin/Release/net11.0/linux-x64/RotMud.Server.dll` |
| Self-contained managed build | the RID command plus `--self-contained true` | the same DLL and apphost plus the .NET runtime; no AOT |

A solution-wide build cannot take `-r`; the SDK refuses to build a solution with a
RuntimeIdentifier, so name the project for a RID-specific build. Each server build also writes
the platform apphost beside the DLL in the same output directory, so a RID build puts it under
`bin/<configuration>/net11.0/<rid>/`, and it starts the same managed build without a `dotnet`
prefix. `src/RotMud.Server` is the only executable project and sets `PublishAot` and
`OptimizationPreference=Speed`; those settings take effect in `dotnet publish`, not in
`dotnet build`.

### Publish

`dotnet publish` produces the deployable output. The default is Native AOT: a self-contained
native executable with no .NET runtime on the target and no `RotMud.Server.dll` in the
directory.

| Shape | Command | Output and target |
| --- | --- | --- |
| Native AOT, self-contained (default) | `dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64 -o ./publish` | `publish/RotMud.Server`, a native executable; the target needs no runtime |
| Native AOT for the build host | the same command without `-r` | a native executable for the host RID |
| Framework-dependent DLL | `dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -p:PublishAot=false -p:EnableRequestDelegateGenerator=true -o ./publish-fd` | `publish-fd/RotMud.Server.dll`; the target needs the .NET 11 runtime |
| Self-contained runtime bundle, not AOT | the DLL command plus `-r linux-x64 -p:SelfContained=true -o ./publish-sc` | an apphost plus the .NET runtime, so the target needs no install |
| Self-contained single file, not AOT | the bundle command plus `-p:PublishSingleFile=true -o ./publish-single` | one `RotMud.Server` executable beside the native SQLite library and `content/` |

The non-AOT publishes set `EnableRequestDelegateGenerator=true`. The generator that makes the
endpoint mappings AOT-safe runs by default only for an AOT publish. With `PublishAot=false` and
the trim and AOT analyzers still on, the direct `MapGet` and `MapPost` delegates report `IL2026`
and `IL3050`, which this repository treats as errors, so the switch is passed at publish time
rather than weakened in the project. Publish for the platform you deploy to and name its RID,
because Native AOT does not cross compile between operating systems; the AOT publish also needs
`clang` and a linker on the build host.

### Test

Every route runs the same xUnit projects. Choose by scope:

| Scope | Command |
| --- | --- |
| Automatic loop | `tools/test-unit.sh`, then `tools/test-integration.sh` |
| One classification script | `tools/test-unit.sh`, `tools/test-integration.sh`, `tools/test-e2e.sh`, `tools/test-security.sh`, `tools/test-perf.sh` |
| Full sweep | `tools/test-all.sh` |
| Whole solution | `dotnet test --solution RotMud.slnx` |
| One project | `dotnet test --project tests/RotMud.Tests.Unit/RotMud.Tests.Unit.csproj` |
| By class or name | add `--filter "FullyQualifiedName~AreaLoaderTests"` |
| By classification or speed | add `--filter "Suite=Unit"`, `--filter "Speed=Slow"`, or `--filter "Suite=Unit&Speed=Fast"` |
| Without rebuilding | build first, then add `--no-build` |
| The built test executable | `tests/RotMud.Tests.Unit/bin/Debug/net11.0/RotMud.Tests.Unit --filter Dice` |
| Through `dotnet run` | `dotnet run --project tests/RotMud.Tests.Unit -- --filter Dice` |
| VS Code | `rotmud: test`, `rotmud: verify`, and the per-classification tasks |

Each script forwards extra arguments to `dotnet test`, so a focused run is
`tools/test-unit.sh --filter "Speed=Slow"`. The built executable and `dotnet run` forms use the
Microsoft.Testing.Platform filter syntax, where `--filter Dice` matches a substring of the test
name.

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
| End to end and QA | `tools/test-e2e.sh` | The browser, the evaluator, and the real WebSocket pipeline, plus [the QA checklist](docs/development/qa-checklist.md) for what a person has to judge |
| Security | `tools/test-security.sh` | Password policy and the PHC ceilings, the staff rank matrix, transport limits, injection and traversal, log leaks, the package audit, and the fuzz corpus |
| Performance | `tools/test-perf.sh` | Allocation budgets in process and the benchmark baseline |
| Smoke | `tools/smoke.sh` | A built server boots, logs in, plays, and stops; `--release` also migrates a database copy first |
| Load | `tools/k6.sh performance`, `load`, `stress` | Latency, throughput, and the memory a staircase settles at, over the wire |
| WebSocket journey | `tools/ws-journey.sh` | The protocol as one readable terminal session, socket in another process |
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

One journey keeps what crossed the wire, for a person to read rather than for a
number to pass:

```bash
tools/ws-journey.sh
```

The journey drives one WebSocket session with `websocat` in another process and
keeps `artifacts/ws/transcript.log`. It accepts `--check`, which prints the client
tools it found and parses the step file without booting a server. The admin REPL
is covered in process by `ReplListenerTests` instead of a pty journey.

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

### Run

| Route | Command | Binds |
| --- | --- | --- |
| From source, `http` profile | `dotnet run --project src/RotMud.Server/RotMud.Server.csproj` | `http://localhost:5286`, Development |
| From source, `https` profile | `dotnet run --project src/RotMud.Server/RotMud.Server.csproj --launch-profile https` | `https://localhost:7029` and `http://localhost:5286` |
| From source, no profile | `dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile` | `http://localhost:5000` |
| From source, Release | `dotnet run -c Release --project src/RotMud.Server/RotMud.Server.csproj` | the same profile rules |
| From source, chosen address | `ASPNETCORE_URLS=http://0.0.0.0:5000 dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile` | the variable's address or interface |
| Built DLL | `cd src/RotMud.Server` then `dotnet bin/Release/net11.0/RotMud.Server.dll` | `http://localhost:5000` unless configured |
| Built apphost | `cd src/RotMud.Server` then `./bin/Release/net11.0/RotMud.Server` | the same as the DLL |
| Published executable | `cd publish` then `./RotMud.Server` | `http://localhost:5000` unless configured |
| Host argument | `./RotMud.Server --urls http://127.0.0.1:5000` | the argument, which wins over the environment |
| Tool verb | `./RotMud.Server --headless` or `./RotMud.Server --migrate status` | no listener; the verb runs and exits |
| VS Code task | `rotmud: run` | Development on `http://localhost:5000` |
| VS Code debugger | F5, `RotMud: Server (open browser)` | the Debug build, opening the URL from the boot line |

`dotnet run` uses the launch profile in `src/RotMud.Server/Properties/launchSettings.json`
unless `--no-launch-profile` is passed. That file sets the Development environment and the
addresses above. The built and published forms ignore it and read `ASPNETCORE_URLS` or
`--urls` instead. Every form accepts the tool verbs, which run before Kestrel starts:
`dotnet run --project src/RotMud.Server/RotMud.Server.csproj -- --headless` and the same with
`-- --migrate status`.

Read the `Now listening on:` line at boot. That URL serves the browser client,
the WebSocket endpoint, and `/healthz`, which answers with the loaded counts.

A built binary, started from the project directory so that the relative settings resolve:

```bash
dotnet build RotMud.slnx -c Release
cd src/RotMud.Server
ASPNETCORE_URLS=http://127.0.0.1:5000 dotnet bin/Release/net11.0/RotMud.Server.dll
```

`./bin/Release/net11.0/RotMud.Server` is the same build without the `dotnet` prefix.

A published build, which is how a deployment runs:

```bash
dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64 -o ./publish
cd publish
ASPNETCORE_URLS=http://0.0.0.0:5000 \
RotMud__AreasDirectory=/srv/rotmud/content/area \
RotMud__AreasListPath=/srv/rotmud/content/area/area.lst \
RotMud__LicensingHelpPath=/srv/rotmud/content/licensing.are \
RotMud__ExtraHelpPath=/srv/rotmud/content/game-help.are \
RotMud__MigrationsDirectory=/srv/rotmud/content/migrations \
RotMud__DatabasePath=/srv/rotmud/content/data/rotmud.db \
./RotMud.Server
```

The publish is a self-contained native executable, because the project sets
`PublishAot`: there is no `RotMud.Server.dll` and the target machine needs no
.NET runtime. Build on the platform you deploy to and name its RID, since Native
AOT does not cross compile between operating systems. The publish directory ships
the complete shipped tree under `content/`: the corpus, the help files, the schema
scripts, and the browser client. It does not ship `content/data/` or
`content/logs/`, because both are runtime state, and no `RotMud.slnx` sits above
it, so every relative setting resolves inside that directory. Start the executable
from the publish directory, or point the keys at absolute paths as above.
`content/data/` is created on first boot and holds the database, the one path the
process writes; the rest of the tree can be read only, or `RotMud:DatabasePath`
can name a separate writable volume. Do not copy a local `data/` into the
bundle: it is runtime state, not shipped content. The other shapes in
[Publish](#publish) start the same way: `dotnet publish-fd/RotMud.Server.dll` for the
framework-dependent DLL, or `./publish-sc/RotMud.Server` for a self-contained runtime
bundle.

For a server, `tools/release/package.sh` builds a versioned tarball from the same publish inside a
pinned Debian container, so the executable links a fixed glibc instead of this host's. The archive
carries `install.sh`, `update.sh`, and `uninstall.sh` for a systemd host, and `tools/rotmud-stack.sh`
runs the same archive on a host that only has docker. `tools/release/deploy.sh` drives the install or
the update over ssh and verifies the result. The unit, the ownership rules, the container stack, and
how to remove an installation again are in
[release packaging and installation](docs/operations/release.md).

A TLS reverse proxy is the supported public front end. The runbook's
[behind a reverse proxy (nginx)](docs/operations/runbook.md#behind-a-reverse-proxy-nginx) section has
the complete site configuration, the allowed origins, and the real client IP rules for a proxy on
the same host or on another machine.

In VS Code, `rotmud: run` starts Development on `http://localhost:5000` without a
launch profile, and the `RotMud: Server (open browser)` launch configuration (F5)
runs the Debug build and opens the URL from the boot line.

The admin language is part of the main application and evaluates the live world. It is off by
default: set `RotMud__Repl__Enabled=true` and a non-empty `RotMud__Repl__Token` to start the
loopback listener, or set `RotMud__Scripting__Mode=InProcess` for the in-game `eval` command.
`tools/smoke.sh` and `tools/k6.sh` boot throwaway servers of their own on ephemeral ports, so
neither is a way to host a game.

### Connect to the server

| Client | Use |
| --- | --- |
| Browser | `http://localhost:5286/`, the xterm.js client, which opens `/ws` on the page's own origin |
| Terminal, `websocat` | `websocat --text --no-line ws://127.0.0.1:5286/ws` |
| Any WebSocket client | Open `/ws` and send text frames, one line per message |
| Admin REPL | `RotMud__Repl__Enabled=true` and a token; see [the REPL guide](docs/scripting/repl-guide.md) |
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

The main app reads the file for its normal settings. The admin REPL is off unless both variables
are set, and it evaluates the live world over loopback:

```
RotMud__Repl__Enabled=true
RotMud__Repl__Token=change-me
RotMud__Scripting__Mode=InProcess
```

The main application registers no development account. `docs/development/aot.md` has the boundary,
and `docs/scripting/repl-guide.md` the session itself.

## VS Code tasks

Run `Tasks: Run Task` and pick one of:

- `rotmud: build`: build `RotMud.slnx` in Debug.
- `rotmud: test`: run all five xUnit suites through `dotnet test --solution`.
- `rotmud: verify`: build the solution, then run the suites without rebuilding.
- `rotmud: test unit`, `rotmud: test integration`, `rotmud: test e2e`, `rotmud: test security`, `rotmud: test perf`, `rotmud: test all`: run the matching `tools/test-*.sh` script.
- `rotmud: run`: start the server in a background terminal on `http://localhost:5000`.
- `rotmud: benchmark`: full BenchmarkDotNet run.
- `rotmud: benchmark (smoke)`: one dry job per benchmark, for a quick check.
- `rotmud: security check`: the package, format, secret, and hang gate.

To run the server and open it in a browser, start the
`RotMud: Server (open browser)` launch configuration. It opens the URL that
Kestrel logs once the app is listening.

## Layout

[ARCHITECTURE.md](ARCHITECTURE.md) is the short tour of how these fit together.
The paths, in more detail:
- `src/RotMud.Core`: domain model, flags, currency, dice, vitals.
- `src/RotMud.IO`: area lexer and loader, ROM 2.4 normalization, ANSI parser.
- `src/RotMud.Commands`: command table and interpreter.
- `src/RotMud.MobProg`: reflection-free MobProg AST, parser, interpreter, and program index.
- `src/RotMud.Server`: the only executable: Kestrel/WebSocket host, game loop, persistence,
  the evaluator and admin REPL (`Scripting/`), and the headless proof (`Headless/`).
- `tests/RotMud.Tests.Unit`, `.Integration`, `.E2E`, `.Security`, `.Performance`:
  the five xUnit suites, split by verification classification. `tests/classification.json`
  records which project owns each file.
- `tests/RotMud.TestKit`: shared builders, fakes, temporary resources, and the
  `FixtureCorpus` helper that resolves `tests/fixtures`.
- `tests/fixtures`: the checked-in fixture corpus: a small area, miniature
  licence help entries, a legacy board file, and a one-table migration pair.
- `benchmarks/RotMud.Benchmarks`: BenchmarkDotNet harness for hot-path measurements.
- `content/`: every file the server needs at runtime, outside the read-only
  reference tree: `area/`, the editable area corpus the server boots, `migrations/`,
  the ordered schema scripts, `wwwroot/`, the browser client, `data/`, the runtime
  state that holds the SQLite database and the legacy board and roster import, and
  `logs/` when the opt-in file sink is enabled, plus `licensing.are`, which
  supplies the `merc`, `rom`, and `rot` help entries the upstream licences require,
  and `game-help.are`, which carries the topics the corpus does not list.
  `tools/export-content.sh` populates `area/` from the reference tree and restores
  it; see [content/README.md](content/README.md).
- `rot14-src/`: original C source and area files (behavioral ground truth), the
  RoT MUD v1.4 with OLC 2023 archive, committed unmodified. The server never reads
  it; the parity harness and the content export do.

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
