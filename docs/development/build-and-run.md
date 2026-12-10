# Build, test, run, and publish

**Status:** Reference. Every supported route to build, publish, test, and run the server, with the
output each one produces. Checked against the tree on 2026-12-09.

One page for the four verbs, so no other page has to repeat a command. [README](../../README.md) has
the three-line version, [the quickstart](../quickstart.md) the first login, and [k6](k6.md) the load
gates.

## Build

`dotnet build` compiles managed assemblies and never runs the Native AOT compiler. The default output
is a framework-dependent DLL that needs the .NET 11 runtime. `--self-contained` copies that runtime
beside the DLL; the output is still managed.

| What | Command | Output |
| --- | --- | --- |
| Debug, whole solution | `dotnet build` or `dotnet build RotMud.slnx` | `src/RotMud.Server/bin/Debug/net11.0/RotMud.Server.dll` |
| Release, whole solution | `dotnet build RotMud.slnx -c Release` | `src/RotMud.Server/bin/Release/net11.0/RotMud.Server.dll` |
| One project | `dotnet build src/RotMud.Server/RotMud.Server.csproj` | that project's `bin/<configuration>/net11.0` |
| RID-specific managed build | `dotnet build src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64` | `src/RotMud.Server/bin/Release/net11.0/linux-x64/RotMud.Server.dll` |
| Self-contained managed build | the RID command plus `--self-contained true` | the same DLL and apphost plus the .NET runtime; no AOT |

A solution-wide build cannot take `-r`: the SDK refuses a RuntimeIdentifier on a solution, so name
the project. Each server build also writes the platform apphost beside the DLL, so
`./bin/Release/net11.0/RotMud.Server` starts the same build without a `dotnet` prefix.
`src/RotMud.Server` is the only executable project and sets `PublishAot` and
`OptimizationPreference=Speed`, which take effect in `dotnet publish`, not in `dotnet build`.

## Publish

`dotnet publish` produces the deployable output. The default is Native AOT: a self-contained native
executable with no .NET runtime on the target and no `RotMud.Server.dll` in the directory.

| Shape | Command | Output and target |
| --- | --- | --- |
| Native AOT, self-contained (default) | `dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64 -o ./publish` | `publish/RotMud.Server`, a native executable; the target needs no runtime |
| Native AOT for the build host | the same command without `-r` | a native executable for the host RID |
| Framework-dependent DLL | `dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -p:PublishAot=false -p:EnableRequestDelegateGenerator=true -o ./publish-fd` | `publish-fd/RotMud.Server.dll`; the target needs the .NET 11 runtime |
| Self-contained runtime bundle, not AOT | the DLL command plus `-r linux-x64 -p:SelfContained=true -o ./publish-sc` | an apphost plus the .NET runtime, so the target needs no install |
| Self-contained single file, not AOT | the bundle command plus `-p:PublishSingleFile=true -o ./publish-single` | one `RotMud.Server` executable beside the native SQLite library and `content/` |

The non-AOT publishes pass `EnableRequestDelegateGenerator=true`. That generator, which makes the
endpoint mappings AOT-safe, runs by default only for an AOT publish; with `PublishAot=false` and the
analyzers still on, the direct `MapGet` and `MapPost` delegates report `IL2026` and `IL3050`, which
this repository treats as errors. Publish for the platform you deploy to and name its RID, because
Native AOT does not cross compile between operating systems; an AOT publish also needs `clang` and a
linker on the build host.

The publish directory ships the whole tree under `content/`: the corpus, the help files, the schema
scripts, and the browser client. It does not ship `content/data/` or `content/logs/`, because both are
runtime state, and no `RotMud.slnx` sits above it, so every relative setting resolves inside that
directory. Start the executable from the publish directory, or point the keys at absolute paths:

```bash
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

`content/data/` is created on first boot and holds the database, the one path the process writes. The
rest of the tree can be read only, or `RotMud:DatabasePath` can name a separate writable volume. Never
copy a local `data/` into a bundle: it is runtime state, not shipped content.

For a server, `tools/release/package.sh` builds a versioned tarball from the same publish inside a
pinned Debian container, so the executable links a fixed glibc instead of the build host's. The
archive carries `install.sh`, `update.sh`, and `uninstall.sh` for a systemd host, and
`tools/rotmud-stack.sh` runs the same archive on a host that only has docker.
`tools/release/deploy.sh` drives the install or the update over ssh and verifies the result. The unit,
the ownership rules, and the container stack are in
[release packaging and installation](../operations/release.md).

A TLS reverse proxy is the supported public front end. The runbook's
[behind a reverse proxy (nginx)](../operations/runbook.md#behind-a-reverse-proxy-nginx) section has the
site configuration, the allowed origins, and the real client IP rules.

## Test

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
Microsoft.Testing.Platform filter syntax, where `--filter Dice` matches a substring of the test name.

After a feature change, run the unit and integration suites:

```bash
tools/test-unit.sh
tools/test-integration.sh
```

Every other classification is on demand: run one when the change calls for it or a release gate does.
Each prints what it found and exits nonzero on a failure.

| Classification | Command | What it answers |
| --- | --- | --- |
| Unit | `tools/test-unit.sh` | Pure logic, parsers, commands, the world in memory, the source and layout scans, and the regression goldens |
| Integration | `tools/test-integration.sh` | Boot, migrations, repositories, the frame-level protocol, the OLC round trip, and the served site |
| End to end and QA | `tools/test-e2e.sh` | The browser, the evaluator, and the real WebSocket pipeline, plus [the QA checklist](../development/qa-checklist.md) for what a person has to judge |
| Security | `tools/test-security.sh` | Password policy and the PHC ceilings, the staff rank matrix, transport limits, injection and traversal, log leaks, the package audit, and the fuzz corpus |
| Performance | `tools/test-perf.sh` | Allocation budgets in process and the benchmark baseline |
| Smoke | `tools/smoke.sh` | A built server boots, logs in, plays, and stops; `--release` also migrates a database copy first |
| Load | `tools/k6.sh performance`, `load`, `stress` | Latency, throughput, and the memory a staircase settles at, over the wire |
| WebSocket journey | `tools/ws-journey.sh` | The protocol as one readable terminal session, socket in another process |
| Everything | `tools/test-all.sh` | The five dotnet suites in order, stopping at the first failure |

The five projects split the old single suite by verification classification:
`tests/classification.json` records which project owns each file, and
[the test inventory](test-inventory.md) is the catalogue. [Testing](testing.md) covers the layers,
the determinism rules, and the allocation budgets; [k6](k6.md) covers the load scenarios.

Coverage, mutation, and fuzzing are opt-in:

```bash
dotnet tool restore
tools/coverage.sh      # all five suites under the collector, gated by tools/coverage-floors.json
tools/mutation.sh      # Core and Commands baseline, gated by tools/mutation-floors.json
tools/fuzz.sh          # the seeded SharpFuzz harness; FUZZ_AFL_SECONDS=60 adds an AFL run
```

Reports land under `artifacts/coverage`, `artifacts/mutation`, and `artifacts/fuzz`. Add `--full` to
`tools/mutation.sh` to mutate everything and report without gating.

Load and smoke run over the wire through Grafana k6:

```bash
tools/smoke.sh                 # one session, one pass, keeps nothing
tools/k6.sh performance        # two sessions, every command
tools/k6.sh load               # ramps to 200 concurrent sessions
tools/k6.sh stress             # arrival-rate staircase, plus the settled-heap gate
tools/k6.sh --check            # k6 present, and every script declares its ceilings
```

Each scenario boots a throwaway server on an ephemeral port with a temporary database. Summaries land
under `artifacts/k6`. `tools/k6-stack.sh up` starts Prometheus and Grafana on loopback for runs that
want history; a provisioned dashboard draws throughput, latency, and check rates across runs, and the
stack is optional, so every scenario passes with nothing running.

`tools/smoke.sh --release --database <backup>` is the deploy gate. It copies the database with SQLite's
own backup, applies the shipped migrations to the copy, requires the ledger to agree that nothing is
pending, counts the copy against the source, and only then runs the smoke pass against it. The source
file is read once and never written.

The browser journeys drive the served client in Chromium, so they need a browser once per machine:

```bash
tools/playwright-install.sh
```

Without it those cases report as skipped, with the command in the reason, and the rest of the suite
stays green. `tools/ws-journey.sh` keeps `artifacts/ws/transcript.log` for a person to read rather
than for a number to pass, and `--check` parses the step file without booting a server.

Security and hygiene are one gate:

```bash
tools/security-check.sh
```

It fails on a vulnerable package, a formatting change, a secret when `gitleaks` is installed, or a
test that hangs past the runner's deadline. `--fast` skips the suite; reports land under
`artifacts/security`.

## Run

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

`dotnet run` uses `src/RotMud.Server/Properties/launchSettings.json` unless `--no-launch-profile` is
passed; that file sets the Development environment and the addresses above. The built and published
forms ignore it and read `ASPNETCORE_URLS` or `--urls`. Every form accepts the tool verbs, which run
before Kestrel starts: `dotnet run --project src/RotMud.Server/RotMud.Server.csproj -- --headless`,
and the same with `-- --migrate status`.

Read the `Now listening on:` line at boot. That URL serves the browser client, the WebSocket endpoint,
and `/healthz`, which answers with the loaded counts.

```bash
dotnet build RotMud.slnx -c Release
cd src/RotMud.Server
ASPNETCORE_URLS=http://127.0.0.1:5000 dotnet bin/Release/net11.0/RotMud.Server.dll
```

The admin language is part of the main application and evaluates the live world. It is off by default:
set `RotMud__Repl__Enabled=true` and a non-empty `RotMud__Repl__Token` to start the loopback listener,
or `RotMud__Scripting__Mode=InProcess` for the in-game `eval` command. `tools/smoke.sh` and
`tools/k6.sh` boot throwaway servers of their own, so neither is a way to host a game.

Benchmarks always run in Release:

```bash
dotnet run -c Release --project benchmarks/RotMud.Benchmarks
```

## Connect to the server

| Client | Use |
| --- | --- |
| Browser | `http://localhost:5286/`, the xterm.js client, which opens `/ws` on the page's own origin |
| Terminal, `websocat` | `websocat --text --no-line ws://127.0.0.1:5286/ws` |
| Any WebSocket client | Open `/ws` and send text frames, one line per message |
| Admin REPL | `RotMud__Repl__Enabled=true` and a token; see [the REPL guide](../scripting/repl-guide.md) |
| Health | `curl http://localhost:5286/healthz` |

Use the port the boot printed. `websocat --text` on its own runs line mode, which collapses the
server's `\r\n` breaks into spaces; `--no-line` preserves them. Add `--binary-prefix='@BIN@'` to see
the binary control frames and to send one. `client.hello` is optional: the server sends
`server.hello` as soon as the upgrade completes, and a name as the first text frame works without it.
The wire contract is in [the WebSocket protocol](../protocol/websocket.md).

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

Behind a TLS proxy the scheme is `wss://`, and a browser's `Origin` must appear in
`RotMud:Web:AllowedOrigins`; an empty list allows the page's own origin only.

## The local `.env` file

A server started from `src/RotMud.Server` reads a `.env` beside it at startup, because that directory
is the content root. Every `KEY=VALUE` line sets a process variable that is not already defined, so a
real environment always wins. It is git-ignored: copy the committed `.env.example` from the repository
root and fill in what you need.

```bash
cp .env.example src/RotMud.Server/.env
```

The main app reads the file for its normal settings. The admin REPL is off unless both variables are
set:

```text
RotMud__Repl__Enabled=true
RotMud__Repl__Token=change-me
RotMud__Scripting__Mode=InProcess
```

The main application registers no development account. `docs/development/aot.md` has the boundary, and
`docs/scripting/repl-guide.md` the session itself.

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
