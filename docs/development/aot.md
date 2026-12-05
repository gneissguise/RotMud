# Native AOT and the scripting sidecar

**Status:** Reference. The main server, the engine, and the MobProg runtime are Native AOT
compatible. Roslyn remains optional and lives in a JIT sidecar plus a JIT-only REPL library.
Checked against the AOT publish and the sidecar tests on 2026-12-04.

RotMud has two runtime layers and one optional tool.

| Layer | Projects | Target |
| --- | --- | --- |
| Main server | `RotMud.Server`, `RotMud.Core`, `RotMud.IO`, `RotMud.Commands`, `RotMud.MobProg`, `RotMud.Scripting.Client` | Native AOT published |
| Optional JIT tooling | `RotMud.Scripting`, `RotMud.Server.Repl`, `RotMud.Scripting.Sidecar` | JIT only, because Roslyn needs it |

The boundary is a dependency rule. `RotMud.Server` references `RotMud.Scripting.Client`, never
`RotMud.Scripting`, and the Roslyn REPL files live in `RotMud.Server.Repl`. The architecture test
`TheMainServerStaysOffTheRoslynHost` fails if that edge comes back or if the main project stops
setting `PublishAot`.

## The MobProg runtime

`src/RotMud.MobProg` owns the AST, the parser, the interpreter, and the runnable program index.
`MobProgSet` parses each `#MOBPROGS` record once and builds an `Action<ProgContext>` closure over
the tree; `MobProgLibrary` keeps one set per area. A trigger is a dictionary lookup, and no
assembly is loaded or compiled at runtime.

The interpreter preserves the legacy semantics the transpiler encoded:

- Conditions fold left to right with `&` and `|`, so every test runs even after the answer is settled.
- `break` leaves the whole program, from any nesting depth.
- A `mob` action has its prefix removed once at parse time in `MobProgAction.MobText`.
- A test calls `ProgContext.Test`, and a command calls `ProgContext.Command` or `MobCommand`, the
  same surface the generated delegate uses.

`MobProgTranspiler` and `MobProgCompiler` remain in `RotMud.Scripting` for tooling and tests. The
server boot path never calls them. `WorldBoot.CompileMobProgs` uses the AOT library.

The headless host compiles a synthetic two-line program and executes it, so the AOT transcript
shows both `command:say hello` and `mob:echo hello` without loading Roslyn.

## The main server

`src/RotMud.Server` is the main application and the Native AOT artifact. It sets
`PublishAot`, `IsAotCompatible`, and `EnableTrimAnalyzer`. It uses `ServerProgram` with
`WebApplication.CreateSlimBuilder`, links `wwwroot` and both `appsettings` files, and serves the
health response through `HealthJsonContext` rather than reflection-based JSON.

Publish and run it:

```bash
dotnet publish src/RotMud.Server -c Release -r linux-x64 -p:PublishAot=true

ASPNETCORE_CONTENTROOT="$PWD/src/RotMud.Server/bin/Release/net11.0/linux-x64/publish" \
RotMud__DatabasePath=/tmp/rotmud-aot.db \
./src/RotMud.Server/bin/Release/net11.0/linux-x64/publish/RotMud.Server \
  --urls http://127.0.0.1:5000
```

The publish must report zero `IL2xxx` and `IL3xxx` warnings. The published binary must serve
`/healthz` and the static client from the publish content root. The Phase 16.19 run loaded 62 areas,
4,072 rooms, and 2,803 live characters, served `/healthz` and `/metrics`, and connected to SQLite
through the published `libe_sqlite3.so`. The same gate publishes `RotMud.Headless` and the trimmed
server configuration with no new warnings.

The main app has no in-process Roslyn. `RotMud:Scripting:Mode` selects the evaluator seam:

| Mode | Main app behavior |
| --- | --- |
| `Disabled` | `eval` answers that scripting is unavailable. This is the shipped default. |
| `Sidecar` | `eval` forwards to the optional JIT sidecar. |
| `InProcess` | Only the JIT-only REPL library uses this; the main app falls back to disabled because it does not link Roslyn. |

## The JIT REPL library

`src/RotMud.Server.Repl` is the old loopback C# listener and `EvalConsole`, moved out of the main
app. It is a JIT-only library referenced by the REPL tests and available to a future JIT host. It
is not linked by `RotMud.Server`, which is why the main app can publish AOT.

## The scripting sidecar

`RotMud.Scripting.Sidecar` is a JIT process with two optional modes, both over its own corpus
world:

- **TCP evaluator:** `--port` and `--token` start the loopback `HELLO`/`PING`/`EVAL`/`QUIT`
  service the main app uses when `RotMud:Scripting:Mode=Sidecar`.
- **Interactive REPL:** `--interactive` starts a local `> ` prompt over the same `ScriptHost`.
  `:quit` closes it.

```bash
# TCP evaluator for the main app
dotnet run --project src/RotMud.Scripting.Sidecar -- \
  --port 4041 --token change-me

# Local interactive REPL
dotnet run --project src/RotMud.Scripting.Sidecar -- --interactive
```

The sidecar binds loopback, requires a non-empty token in TCP mode, and serializes submissions
through one world gate. The client is `RotMud.Scripting.Client.ScriptingSidecarClient`; it
reconnects after a dropped connection and refuses a request larger than `MaxRequestChars`. The
remote evaluator queues its reply through `MudWorld.EnqueueAction`, so the command result still
arrives on the pulse thread.

The sidecar scripts its own world, not the main server's live objects. A live-object proxy would
need an RPC surface for every field a script can read or write, which is deliberately not part of
this boundary.

## Verification

```bash
dotnet build RotMud.slnx
tools/test-unit.sh
tools/test-integration.sh
dotnet publish src/RotMud.Server -c Release -r linux-x64 -p:PublishAot=true
dotnet publish src/RotMud.Headless -c Release -r linux-x64 -p:PublishAot=true
```

The AOT publish is warning free, `HeadlessTranscriptTests` and `ScriptingSidecarTests` pass, and
the architecture guard keeps the Roslyn edge out of the main project.

## What this does not prove

- The sidecar scripts its own world. It cannot read or mutate the main server's live characters
  through this transport.
- OLC-created MobProgs run through the interpreter. They are not compiled into native code.
- The main server binds options through the configuration source generator and health through
  `HealthJsonContext`. New reflection in the startup path should fail the trim and AOT analyzers.
- The `RotMud` meter, activity source, and health counters are the AOT-safe observability surface.
  OpenTelemetry hosting and the Prometheus exporter are linked into the main app; the native
  publish stays warning free and serves `/metrics` from the published binary.
