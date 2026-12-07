# Native AOT and the scripting modes

**Status:** Reference. The whole shipping application is one Native AOT executable, `RotMud.Server`.
Roslyn is gone. The scripting evaluator is a typed interpreter with two in-process surfaces: the
in-game `eval` command and the loopback admin REPL. Checked against the AOT publish and the unit
and integration suites on 2026-12-07.

## One application

`src/RotMud.Server` is the only executable. It owns the web host, the pulse loop, the headless
proof, and the scripting evaluator. The old `RotMud.Headless`, `RotMud.Scripting`,
`RotMud.Scripting.Client`, `RotMud.Scripting.Sidecar`, and `RotMud.Server.Repl` projects were
absorbed or deleted. `src/` holds five projects: Core, IO, Commands, MobProg, and Server.

| Layer | Project | Target |
| --- | --- | --- |
| Application | `RotMud.Server` | Native AOT, `OptimizationPreference=Speed` |
| Engine libraries | Core, IO, Commands, MobProg | Native AOT compatible |

`Directory.Build.props` sets `IsAotCompatible` and `EnableTrimAnalyzer` for every `RotMud.*`
shipping project. `RotMud.Server` alone sets `PublishAot` and `OptimizationPreference=Speed`.
Tests, the test kit, the fuzz harness, and the benchmark harness keep their JIT hosts; they are
development tools, not part of the shipped image.

## Publish shapes

`dotnet publish` defaults to the Native AOT shape, which is the shipping image. The other shapes
exist for a JIT host. Each non-AOT shape passes `EnableRequestDelegateGenerator=true`, because
the endpoint generator that keeps the `MapGet` and `MapPost` delegates AOT-safe runs by default
only for an AOT publish; without it the trim and AOT analyzers report `IL2026` and `IL3050`.

| Shape | Command | Output |
| --- | --- | --- |
| Native AOT, self-contained | `dotnet publish src/RotMud.Server -c Release -r linux-x64 -o ./publish` | `publish/RotMud.Server`, no runtime needed |
| Native AOT for the build host | the same command without `-r` | a native executable for the host RID |
| Framework-dependent DLL | `dotnet publish src/RotMud.Server -c Release -p:PublishAot=false -p:EnableRequestDelegateGenerator=true -o ./publish-fd` | `publish-fd/RotMud.Server.dll`, .NET 11 needed |
| Self-contained runtime bundle | the DLL command plus `-r linux-x64 -p:SelfContained=true -o ./publish-sc` | an apphost plus the runtime |
| Self-contained single file | the bundle command plus `-p:PublishSingleFile=true -o ./publish-single` | one `RotMud.Server` executable |

`dotnet build` is a separate step and never produces native code: every build output is managed,
whether it is the framework-dependent DLL that `dotnet run` starts or the same DLL with
`--self-contained true` carrying the .NET runtime beside it. Build in Debug for development and
Release for a performance check; publish for anything that leaves the machine.

## Verbs

The application dispatches tool verbs before it builds the web host, so a tool mode pays no
Kestrel or pulse startup cost:

```bash
# Serve the game.
RotMud.Server --urls http://127.0.0.1:5000

# Serve the game with the loopback admin REPL enabled.
RotMud__Repl__Enabled=true RotMud__Repl__Token=change-me \
RotMud.Server --urls http://127.0.0.1:5000

# Replay the fixed transcript against the shipped corpus.
RotMud.Server --headless

# Run the migration verbs.
RotMud.Server --migrate status
```

`--headless` returns before `ServerProgram` builds the host. The `--migrate` switch keeps its
existing handling inside `ServerProgram`. The admin REPL is configured, not a verb: it starts
inside the normal host when `RotMud__Repl__Enabled=true` and a non-empty
`RotMud__Repl__Token` are set, and it never binds without both.

## The scripting evaluator

`RotMud.Server.Scripting` contains a typed lexer, recursive-descent parser, AST, evaluator, and
session host. It has no reflection and no dynamic code:

- `ScriptSession` keeps variables between submissions and runs `:help`, `:globals`, `:reset`, and
  `:quit`.
- `MemberRegistry` is generated at build time from `MemberRegistry.Types.txt`. The generated file
  references each property and method directly, so the linker preserves exactly the surface the
  language may call. Run `tools/generate-script-registry.sh` after changing the type list.
- `DomainViews` forwards `Character.Vitals` to the live character, so
  `Self.Vitals.Hit = 10` changes the body the pulse loop drives.
- `ScriptingMode` selects `Disabled` (default) or `InProcess` (live world, queued on the pulse
  loop) for the in-game `eval` command.
- `ReplListener` is a second surface over the same world. It binds `127.0.0.1` only, requires the
  configured token, resolves the `EVAL` operator to an in-play immortal, and queues every
  submission through `MudWorld.EnqueueAction`. `ReplHostedService` starts it only when enabled
  and leaves it unbound when the token is empty.

The language covers expressions, member access, method calls, variables, assignment,
`if`/`else`, `foreach`, `new`, object initializers, enums, and enum flags. It does not cover LINQ,
lambdas, anonymous types, string interpolation, `try`/`catch`, or an object-graph `Dump`.

## Guards

`ArchitectureTests` keeps the boundary:

- `TheApplicationStaysOffTheRoslynHost` fails if a deleted project returns, if any `src` project
  references `Microsoft.CodeAnalysis`, or if `Directory.Build.props` loses the AOT properties.
- `RuntimeSourceContainsNoDynamicCode` scans `src/` for `Assembly.Load`, `AssemblyLoadContext`,
  `Expression.Compile`, `Activator.CreateInstance`, `Reflection.Emit`, `MakeGenericType`,
  `Type.GetType`, `RequiresDynamicCode`, `RequiresUnreferencedCode`, and `Microsoft.CodeAnalysis`.
- `TheApplicationPublishesNativeAndFavorsSpeed` checks the server's `PublishAot` and
  `OptimizationPreference=Speed`.

## Verification

```bash
dotnet build RotMud.slnx
tools/test-unit.sh
tools/test-integration.sh
dotnet publish src/RotMud.Server -c Release -r linux-x64
./src/RotMud.Server/bin/Release/net11.0/linux-x64/publish/RotMud.Server --headless
dotnet list package --include-transitive
```

The publish must report zero `IL2xxx` and `IL3xxx` warnings. The published binary must serve
`/healthz` and `/metrics`, run the headless transcript, and answer the admin REPL when it is
started with `RotMud__Repl__Enabled=true` and a token. `ReplListenerTests` covers the protocol
against the live world.

## What this does not prove

- The admin REPL and `eval` both reach live objects, and both are gated at
  `Levels.HighImmortal`; the REPL additionally requires its token and a loopback bind.
- OLC-created MobProgs run through the MobProg interpreter. They are not compiled into native
  code.
- Tests, fuzz, and benchmarks are development-only JIT tools.
