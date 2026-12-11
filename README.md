# RotMud

**A modern C# / .NET port of RoT v1.4 (Rivers of Time), the classic Multi-User Dungeon engine.**

Original game behavior and area data, rebuilt around a deterministic .NET server and modern web clients.

[![.NET 11](https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/) [![C# 15](https://img.shields.io/badge/C%23-15-239120?logo=csharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/) [![C# code license: MIT](https://img.shields.io/badge/C%23%20code%20license-MIT-blue)](LICENSE) [![Release v1.0.0](https://img.shields.io/badge/Release-v1.0.0-informational)](https://github.com/gneissguise/RotMud/releases) [![Live server: mud.jdfio.com](https://img.shields.io/badge/Live%20server-mud.jdfio.com-brightgreen)](https://mud.jdfio.com)

> **CI status:** This repository has no GitHub Actions workflows, so there is no verified build or test status badge. Use the local verification commands below.

[Play Live](#play-live) · [Features](#features) · [Quick Start](#quick-start) · [Installation](#installation) · [Configuration](#configuration-and-operations) · [Testing](#testing-and-benchmarks) · [Architecture](#architecture) · [Resources](#mud-ecosystem-lineage-and-credits)

## Play Live

**Connect now:** open [https://mud.jdfio.com](https://mud.jdfio.com) in a browser. The page is the xterm.js client and connects to the server over secure WebSocket.

Compatible clients can connect to `wss://mud.jdfio.com/ws`. This port does not provide a Telnet listener.

To create a character, enter a new name and follow the prompts for a password, race, sex, class, and alignment. Character names must be 2 to 12 letters. Do not reuse a password from another service. Once in the game, try `look`, `score`, `inventory`, `equipment`, `who`, or `help`.

## Features

### RoT gameplay and content

- Loads the shipped `.are` corpus and preserves the source command order, combat flow, spells, skills, races, classes, socials, help entries, and Oasis OLC behavior.
- Includes the source command table and game systems, with 306 original command rows and the port's additional commands.
- Parses legacy area files without rewriting them. ROM 2.4 area compatibility and ROT-specific normalization are covered by tests.
- Parses MobProgs once at boot into typed trees, then interprets them during play.

### Modern .NET runtime

- Targets .NET 11 and C# 15. The server supports managed JIT runs and Native AOT publishing.
- Uses a single-writer world model and a 4-pulse-per-second game loop. Network and persistence workers enqueue results; only the pulse loop mutates game state.
- Uses `ReadOnlySpan<char>`, `ref struct` scanners, and bounded scratch buffers in hot paths. `AreaSpanLexer` avoids intermediate strings while reading area data.
- Models ROT flag vectors with 64-bit `ulong` values, matching the source bit encoding.
- Hosts the browser terminal and WebSocket endpoint on ASP.NET Core Kestrel. The browser client uses xterm.js and supports password masking through protocol control messages.
- Persists characters, boards, areas, and other world documents in SQLite with WAL. Passwords use Argon2id.
- Exposes `/healthz` and Prometheus metrics at `/metrics`. Metrics are enabled by default; keep the unauthenticated metrics endpoint on a private network or restrict it at the proxy.

See [ARCHITECTURE.md](ARCHITECTURE.md) for the design and [docs/README.md](docs/README.md) for the manuals.

## Architecture

```mermaid
flowchart LR
    C["Browser / WebSocket client"] <-->|"HTTPS + WSS"| K["Kestrel host"]
    K --> R["Session frame readers"]
    R -->|"UTF-8 input lines"| Q[("Per-session bounded channels")]
    Q --> G["Game loop, 250 ms"]
    A[("Queued cross-thread actions")] --> G
    G --> I["Command interpreter"]
    G --> P["Pulse handlers: combat, mobiles, ticks"]
    I --> W["World state, single writer"]
    P --> W
    W --> O["Outbound session buffers"]
    O --> K
    W --> S["Async persistence workers"]
    S <--> D[("SQLite, WAL")]
    S -->|"Loaded results queued for pulse"| A
```

The world is a cyclic in-memory graph. Socket readers, persistence workers, and the optional scripting evaluator do not mutate it directly. See [the system topology](docs/architecture/overview.md) and [the WebSocket protocol](docs/protocol/websocket.md).

## Documentation

- [Quickstart](docs/quickstart.md): first boot, character creation, and the admin REPL.
- [Documentation index](docs/README.md): game, architecture, development, and operations manuals.
- [Contributing guide](CONTRIBUTING.md): coding rules, tests, and pull request expectations.
- [Changelog](CHANGELOG.md): dated development history.
- [Third-party notices](THIRD-PARTY-NOTICES.md): upstream terms and required attributions.

## Quick Start

### Option A: v1.0.0 release archive

The v1.0.0 archive asset names and supported release platforms are not recorded in this source tree, so download and extraction commands are intentionally omitted until the actual assets are published. Check the [GitHub Releases page](https://github.com/gneissguise/RotMud/releases) for the authoritative assets.

The checked-in packaging script currently derives the archive name from the project version, which is `0.1.0`, and packages a Linux x64 Native AOT server. Its archive layout contains `RotMud.Server`, `libe_sqlite3.so`, `appsettings.json`, the `content/` tree, license notices, and install/update scripts. It does not contain `content/data/` or `content/logs/`; those are runtime state created on the host. Player saves are in SQLite, not separate `player/` or `gods/` directories. See [release packaging](docs/operations/release.md) for the verified package format.

### Option B: build and run from source

Prerequisites:

- .NET 11 SDK. [`global.json`](global.json) pins SDK `11.0.100`.
- Python 3 is used by some repository tooling. Docker and k6 are needed only for the optional container and load-testing workflows.
- Native AOT publishing requires a platform toolchain. On Linux, install `clang` and a linker. See [the Native AOT guide](docs/development/aot.md).

Clone and start the managed server:

```bash
git clone https://github.com/gneissguise/RotMud.git
cd RotMud
dotnet restore RotMud.slnx
dotnet build RotMud.slnx
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

For an optimized managed build, run `dotnet build RotMud.slnx -c Release`.

The `dotnet run` `http` launch profile serves the web client at `http://localhost:5286`. Open that URL and create a character. To bind the host without a launch profile, run:

```bash
dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile
```

That profile binds `http://localhost:5000`. Read the `Now listening on:` line at startup if you change the address.

## Installation

For a local install or production deployment, publish a platform-specific server and run it beside its `content/` directory. The server project enables Native AOT for `dotnet publish`; the command below creates a self-contained Linux x64 executable:

```bash
dotnet publish src/RotMud.Server/RotMud.Server.csproj \
  -c Release -r linux-x64 -o ./publish
cd publish
./RotMud.Server
```

Use the RID for the target operating system and architecture. Native AOT does not cross-compile between operating systems. The publish contains `content/area/`, `content/migrations/`, `content/wwwroot/`, help data, and `appsettings.json`; the process creates `content/data/` on first boot. Do not copy a development database into a new deployment.

For a managed DLL publish, see the [build and publish reference](docs/development/build-and-run.md). For systemd installation, containers, backups, rollback, and deployment operations, see the [release guide](docs/operations/release.md) and [runbook](docs/operations/runbook.md).

## Configuration and Operations

Base values are in [`appsettings.json`](src/RotMud.Server/appsettings.json); the Development profile also loads [`appsettings.Development.json`](src/RotMud.Server/appsettings.Development.json). The application accepts environment variables and command-line arguments as well. Environment variables override JSON settings. Use double underscores for nested environment keys, for example `RotMud__Backup__TimeOfDayUtc=03:30`. When started from `src/RotMud.Server`, a local `.env` beside the server project is read at startup; already-defined process environment values take precedence. Copy [`.env.example`](.env.example) to `src/RotMud.Server/.env` and keep secrets out of source control.

### Application settings

| Key | Default | Description |
| --- | --- | --- |
| `AllowedHosts` | `*` | ASP.NET Core allowed-host filter. |
| `ASPNETCORE_ENVIRONMENT` | `Development` with `dotnet run` launch profiles | Host environment. Set `Production` for deployments. |
| `ASPNETCORE_URLS` | Launch profile: `http://localhost:5286`; no profile: `http://localhost:5000` | Listener URLs. A host `--urls` argument can override the environment. |
| `Logging:LogLevel:Default` | `Information` | Default console log level. |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` | ASP.NET Core log level. |
| `Logging:File:Enabled` | `false` | Enable the optional file log sink. |
| `Logging:File:Path` | `content/logs/rotmud.log` | File log path, relative to the application content root unless absolute. |
| `Logging:File:Level` | `Information` | Minimum level for the file sink; category levels also apply. |
| `Logging:File:QueueCapacity` | `4096` | Buffered file-log queue capacity. |
| `RotMud:AreasEnabled` | `true` | Load the area corpus at startup. |
| `RotMud:AreasDirectory` | `content/area` | Directory containing area files and `area.lst`. |
| `RotMud:AreasListPath` | `content/area/area.lst` | Area load order. |
| `RotMud:LicensingHelpPath` | `content/licensing.are` | Supplemental upstream license help entries. Keep these entries intact. |
| `RotMud:ExtraHelpPath` | `content/game-help.are` | Supplemental game help entries. |
| `RotMud:DatabasePath` | `content/data/rotmud.db` | SQLite database for characters and persisted world documents. |
| `RotMud:MigrationsDirectory` | `content/migrations` | Read-only migration scripts applied at startup. |
| `RotMud:BoardsDirectory` | `content/data/boards` | Legacy board and roster import location; current boards are stored in SQLite. |
| `RotMud:StartRoomVnum` | `3001` | Initial room for transient development characters. |
| `RotMud:Web:AllowedOrigins` | Empty | WebSocket origin allowlist. Empty allows same-origin requests only. |
| `RotMud:MetricsEnabled` | `true` | Map the unauthenticated Prometheus endpoint at `/metrics`. |
| `RotMud:AllowAnyLogin` | `false` | Test-only transient login mode. It accepts any login and does not persist characters, but the setting is not blocked outside Development. Never enable on a public or production server. |
| `RotMud:ReuseDevelopmentCharacters` | `false` | Test-only shortcut used with `AllowAnyLogin` in Development. Do not enable for deployment. |
| `RotMud:DefaultPassword` | Empty | Temporary bootstrap password accepted only for accounts with an empty stored hash. Remove it after account setup. |
| `RotMud:TestControl:Enabled` | `false` | Enable the test-control routes. They also require Development, a loopback request, and a token. |
| `RotMud:TestControl:Token` | Empty | Bearer token for the test-control routes. Keep this surface disabled outside disposable local tests. |
| `RotMud:Scripting:Mode` | `Disabled` | `Disabled` or `InProcess`; the latter enables the in-game `eval` command. |
| `RotMud:Repl:Enabled` | `false` | Start the loopback admin REPL. |
| `RotMud:Repl:Port` | `4040` | REPL loopback port. `0` requests an ephemeral port. |
| `RotMud:Repl:Token` | Empty | Required REPL shared secret. The listener does not start without it. |
| `RotMud:Repl:Timeout` | `00:00:05` | Maximum wait for a submission to run on the pulse loop. |
| `RotMud:Repl:MaxRequestChars` | `65536` | Maximum REPL request line length. |
| `RotMud:Backup:Enabled` | `true` | Enable scheduled SQLite backups. |
| `RotMud:Backup:Directory` | Empty | Backup directory. Empty uses the directory containing the database. |
| `RotMud:Backup:Frequency` | `Daily` | `Daily` or `Interval`. |
| `RotMud:Backup:TimeOfDayUtc` | `09:00` | Daily backup time in UTC, formatted `HH:mm`. |
| `RotMud:Backup:IntervalMinutes` | `1440` | Interval between backups when `Frequency` is `Interval`. |
| `RotMud:Backup:Retention` | `Count` | Retention mode: `Count`, `Age`, or `Both`. |
| `RotMud:Backup:RetentionCount` | `14` | Number of backups to retain for `Count` or `Both`. |
| `RotMud:Backup:RetentionDays` | `14` | Age limit in days for `Age` or `Both`. |
| `RotMud:ParitySeed` | Unset | Optional deterministic gameplay seed for parity comparisons; the harness also reads `MUD_PARITY_SEED`. |
| `RotMud:ParityTracePath` | Unset | Optional path for recording gameplay random draws during parity comparisons. |

Parity options are for reproducible comparisons, not production configuration. The complete operating guidance is in the [runbook](docs/operations/runbook.md).

### Runtime and command-line operations

| Command or endpoint | Purpose |
| --- | --- |
| `dotnet run --project src/RotMud.Server/RotMud.Server.csproj` | Run from source with the `http` launch profile. |
| `dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile` | Run from source at `http://localhost:5000`. |
| `./RotMud.Server --urls http://127.0.0.1:5000` | Bind a published executable to a chosen URL. Host arguments go before tool verbs. |
| `./RotMud.Server --headless` | Run the headless transcript tool without starting Kestrel. |
| `./RotMud.Server --migrate status` | Show migration state. Other forms: `--migrate up [--to N] [--dry-run]`, `--migrate down [--to N] [--dry-run] [--force]`, `--migrate dump --table T`, `--migrate snapshot --table T`, and `--migrate verify [--dry-run]`. |
| `./RotMud.Server --backup [--out FILE] [--keep N \| --days N \| --retain count\|age\|both]` | Write a SQLite backup and apply retention. Related verbs: `--restore FILE [--force]`, `--backups`, and `--prune-backups [--keep N \| --days N \| --retain count\|age\|both]`. |
| `GET /` | Serve the browser terminal. |
| `GET /ws` | WebSocket game endpoint. Use `wss://` behind a TLS reverse proxy. |
| `GET /healthz` | Return service and loaded-world health information. |
| `GET /metrics` | Expose Prometheus metrics when enabled. Restrict access at the network or proxy. |

Use a TLS-terminating reverse proxy for public traffic. The server's supported public client transport is WSS; configure `RotMud:Web:AllowedOrigins` for the public site origin. See [the nginx example and forwarded-header guidance](docs/operations/runbook.md#behind-a-reverse-proxy-nginx).

## Testing and Benchmarks

### Test suites

The test projects use xUnit v3 on Microsoft.Testing.Platform. Unit and integration suites cover parsers, the shipped corpus, game logic, persistence, the WebSocket protocol, and host wiring.

```bash
dotnet test --solution RotMud.slnx
tools/test-unit.sh
tools/test-integration.sh
tools/test-unit.sh && tools/test-integration.sh
```

Run an individual classification or focus a suite with the supported filter syntax:

```bash
tools/test-e2e.sh
tools/test-security.sh
tools/test-perf.sh
tools/test-all.sh
tools/test-unit.sh --filter "FullyQualifiedName~AreaLoaderTests"
tools/test-integration.sh --filter "FullyQualifiedName~RoundTripTests"
```

`tools/test-e2e.sh` includes browser journeys; install the browser once with `tools/playwright-install.sh`. `tools/test-perf.sh` runs allocation checks and the short BenchmarkDotNet baseline.

### Data checks, coverage, mutation, fuzzing, and load

```bash
tools/export-content.sh --check
dotnet test --project tests/RotMud.Tests.Integration/RotMud.Tests.Integration.csproj --filter "FullyQualifiedName~ShippedCorpusTests"
dotnet test --project tests/RotMud.Tests.Integration/RotMud.Tests.Integration.csproj --filter "FullyQualifiedName~RoundTripTests"
dotnet tool restore
tools/coverage.sh
tools/mutation.sh
tools/fuzz.sh
FUZZ_AFL_SECONDS=60 tools/fuzz.sh
tools/smoke.sh
tools/ws-journey.sh
tools/security-check.sh
tools/k6.sh --check
tools/k6.sh performance
tools/k6.sh load
tools/k6.sh stress
tools/k6-stack.sh up
tools/k6-stack.sh run load
tools/k6-stack.sh down --purge
```

`tools/export-content.sh --check` detects drift in the checked-in source area corpus. Coverage, mutation, fuzz, smoke, and load scripts are opt-in. The k6 scenarios start a throwaway local server and database; do not aim them at a server someone else is using. See the [test inventory](docs/development/test-inventory.md) and [k6 guide](docs/development/k6.md).

### BenchmarkDotNet

Run the full benchmark suite in Release, or pass a BenchmarkDotNet filter:

```bash
dotnet run -c Release --project benchmarks/RotMud.Benchmarks
dotnet run -c Release --project benchmarks/RotMud.Benchmarks -- --filter "*WordScan*"
```

### Manual client smoke test

Start the server with `dotnet run --project src/RotMud.Server/RotMud.Server.csproj`, open `http://localhost:5286`, create a normal character, then exercise `look`, `score`, `inventory`, `equipment`, `who`, movement, and `help`. A command-line WebSocket client can use:

```bash
websocat --text --no-line ws://localhost:5286/ws
```

For staff-command checks, use a local disposable database and an operator-provisioned immortal account. The seed migration includes `Torvold` as a level-110 Implementor with an empty password hash; a locally configured `RotMud:DefaultPassword` can be used to bootstrap an empty-hash account, then remove the setting after the account has its own password. Normal character creation does not grant immortal privileges. Never use a bootstrap password on the public server. After login, use `wizhelp` and `help` to find available staff commands; `asave list` is a read-only area listing command.

For side-by-side comparisons with the original C engine, run `tools/parity.sh --check` and then `tools/parity.sh`. This optional workflow requires Docker, Compose, .NET 11, `websocat`, Python 3, and curl; see [parallel parity runs](docs/development/parity-runs.md).

## Project Structure

```text
.
├── src/
│   ├── RotMud.Core/          Domain model, world state, flags, combat and game mechanics
│   ├── RotMud.IO/            Span-based area lexer, loaders and ANSI processing
│   ├── RotMud.Commands/      Command dispatch, gameplay verbs, spells and OLC
│   ├── RotMud.MobProg/       MobProg parser and runtime interpreter
│   └── RotMud.Server/        Kestrel host, loop, WebSocket sessions, persistence and scripting
├── content/
│   ├── area/                 Shipped legacy area corpus and music
│   ├── migrations/           Ordered SQLite schema migrations
│   ├── wwwroot/              Browser terminal and xterm.js assets
│   ├── licensing.are         Supplemental license help entries
│   └── game-help.are         Supplemental game help entries
├── tests/
│   ├── RotMud.Tests.Unit/    Unit, parser, and domain tests
│   ├── RotMud.Tests.Integration/ Host, persistence, corpus and protocol tests
│   ├── RotMud.Tests.E2E/     Browser and player journey tests
│   ├── RotMud.Tests.Security/ Security and authorization tests
│   ├── RotMud.Tests.Performance/ Allocation and performance gates
│   ├── RotMud.TestKit/       Shared fixtures and test doubles
│   ├── RotMud.Fuzz/          Seeded parser fuzz harness
│   └── k6/                   WebSocket load scenarios
├── benchmarks/               BenchmarkDotNet hot-path benchmarks
├── docs/                     Player, developer, architecture and operator guides
├── tools/                    Build, test, packaging, data and operations scripts
├── rot14-src/                Read-only original C source reference
├── RotMud.slnx               Solution
└── global.json               .NET SDK and test-runner selection
```

`content/data/` is runtime state created on first boot. Player and world documents live in SQLite; the reference C tree under `rot14-src/` is never read by the running server.

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) and [ARCHITECTURE.md](ARCHITECTURE.md) before changing engine behavior. Preserve source fidelity, keep world mutation on the pulse loop, and avoid allocations in hot paths. The build treats warnings as errors.

Before opening a pull request:

```bash
dotnet format RotMud.slnx --verify-no-changes
dotnet build RotMud.slnx
tools/test-unit.sh
tools/test-integration.sh
```

Add focused tests for behavior changes. Update docs that describe changed behavior, and observe the upstream licensing obligations in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Roadmap

The tracked roadmap currently has one open item: optional CI (milestone 0.9). The gameplay and runtime phases are recorded as implemented. Check [ROADMAP.md](ROADMAP.md) for the current ledger; no additional post-v1.0.0 feature commitments are implied here.

## License

The original C# code is MIT licensed; see [LICENSE](LICENSE). RotMud is derived from RoT, ROM, Merc Diku Mud, and DikuMud, whose separate terms apply to upstream material, distributions, and running instances. Keep the upstream notices and the required in-game credits and help entries. The upstream terms also prohibit charging for the game or code and require the public game to remain reachable. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) before redistributing or operating a server.

## MUD Ecosystem, Lineage, and Credits

The source lineage is DikuMUD -> Merc Diku Mud -> ROM 2.4 -> RoT v1.4. The C# port uses the RoT MUD v1.4 with OLC 2023 source archive provided by [jordan@itbacon.com](mailto:jordan@itbacon.com). The archive is preserved unmodified as behavioral reference in `rot14-src/`.

- RoT v1.4: Russ Walsh. ROM 2.4 beta: Russ Taylor.
- Merc Diku Mud: Michael Chastain, Michael Quan, and Mitchell Tse.
- DikuMud: Sebastian Hammer, Michael Seifert, Hans Henrik Staerfeldt, Tom Madsen, and Katja Nyboe.
- Announcement: [RoT MUD v1.4 with OLC 2023](https://itbacon.com/2023/09/11/rot-mud-v1-4-with-olc-2023/)
- Original source archive: [rot1.4wolc2023.tgz](https://itbacon.com/mud/files/rot1.4wolc2023.tgz)
- Maintainer: [Justin Greisiger Frost](https://github.com/gneissguise)

The C# engine, tests, and documentation are co-written by Justin Greisiger Frost and GitHub Copilot, used as an AI pair programmer in Visual Studio Code. Changes are reviewed and verified by a person; Copilot has no authorship claim on the upstream C source.

### MUD Resources and Community

- **Live test server:** [mud.jdfio.com](https://mud.jdfio.com)
- **MUD Haven:** [mudhaven.net](https://mudhaven.net), MUD listings, community, and resources
- **The Mud Connector:** [mudconnect.com](https://www.mudconnect.com/), classic MUD directory and player forums
- **RotMud source:** [GitHub repository](https://github.com/gneissguise/RotMud)
- **Original RoT v1.4 source:** [itbacon.com archive](https://itbacon.com/mud/files/rot1.4wolc2023.tgz)
