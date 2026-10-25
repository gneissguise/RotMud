# RotMud Implementation Plan & Living Changelog

**Target path:** `ROADMAP.md`
**Repository:** `mud-rot-csharp` | **Solution:** `RotMud.slnx` | **Framework:** .NET 10 (satisfies the ".NET 8/9+" directive) | **Tests:** xUnit 2.9.3
**Ground truth:** `ROT1_4Src/src/` (C reference) + `.github/copilot-instructions.md`

This file is the single source of truth for implementation progress and architectural decisions.

## Autonomous Maintenance Rules (Copilot MUST follow)

1. Before starting any milestone, set its checkbox to `- [/]` and its phase to `[STATUS: IN PROGRESS]`.
2. When a milestone's verification passes, set its checkbox to `- [x]`.
3. When all milestones in a phase are `- [x]`, set the phase to `[STATUS: COMPLETE]`.
4. After any implementation, refactor, or scope cut during a coding session, append a changelog entry to `# Changelog & Architectural Decisions` using `YYYY-MM-DD: [Implemented|Modified|Removed|Architectural Decision] - Description`, chronologically.
5. When a decision changes or supersedes this plan or the instruction file, record `[Architectural Decision]` and update the affected milestone text.
6. Never delete history. Prepend corrections as new entries rather than rewriting.
7. Whenever a feature is implemented, changed, or removed, also add an entry under `## [Unreleased]` in the root `CHANGELOG.md` using Keep a Changelog categories (`Added`, `Changed`, `Removed`, `Fixed`, `Security`).

## Ground Truth Decisions (2026-10-24)

Validated against `ROT1_4Src/`. These supersede conflicting claims in `.github/copilot-instructions.md`:

1. **Currency:** 3 tiers (Platinum, Gold, Silver). 1 Platinum = 100 Gold = 10,000 Silver. No Copper.
2. **Sanctuary:** `ShieldFlags.Sanctuary = 'H' = 1 << 7` (`SHD_SANCTUARY`). Legacy ROM `AFF_SANCTUARY` is also `H = 1 << 7` and maps to `ShieldFlags.Sanctuary`. It is not `1 << 9`.
3. **Vitals:** Hit, Mana, Move (each with a max), plus `int Stun` as a round counter (no max, no prompt token). Default prompt: `<hp m mv> ` with no trailing `\r\n`.
4. **Flags:** 64-bit unsigned (`[Flags] enum : ulong`). Letter bits: `A = 1 << 0` ... `Z = 1 << 25`, lowercase `a = 1 << 26` ... `z = 1 << 51`. `PLR_LONER ('gg') = 1 << 32` requires 64-bit.
5. **Framework:** keep `net10.0` (already scaffolded; satisfies ".NET 8/9+").

## Project Map & Conventions

Projects and dependencies:
- `src/RotMud.Core` (no refs): domain model, flags, currency, dice, vitals, serialization DTOs.
- `src/RotMud.IO` -> Core: span lexer, area ingestion, ROM 2.4 normalization, ANSI parser.
- `src/RotMud.Commands` -> Core: command table, interpreter, keyword resolution, verb handlers.
- `src/RotMud.Scripting` -> Core, IO: MobProg transpiler/compiler, REPL host (Roslyn 5.9.0 already wired).
- `src/RotMud.Server` -> Core, IO, Scripting, Commands (Web SDK): Kestrel/WebSocket, game loop, persistence, security, REPL listener, wwwroot.
- `tests/RotMud.Tests` -> Core, IO, Scripting, Server (add Commands reference at Phase 4).

Hot-path rules (from copilot-instructions.md): zero allocation; `ReadOnlySpan<char>` and `stackalloc`; `System.Buffers.SearchValues<char>`; no `.Split()`, `Substring()`, `Regex`, or LINQ in dispatch/lexing/ticks; `ValueTask` on socket I/O; synchronous internal game logic; `Random.Shared` for gameplay dice only, `RandomNumberGenerator` for all security material.

## Phase 0: Repository Baseline & Diagnostics

[STATUS: IN PROGRESS]

- [x] **0.1** Solution scaffold: 6 projects registered in `RotMud.slnx`. Verify: `dotnet build` green.
- [x] **0.2** xUnit test project. The Phase 0 placeholder was replaced by the Phase 1 suite. Verify: `dotnet test tests/RotMud.Tests/RotMud.Tests.csproj` green.
- [x] **0.3** Roslyn packages in Scripting: `Microsoft.CodeAnalysis.CSharp` 5.9.0 and `Microsoft.CodeAnalysis.CSharp.Scripting` 5.9.0.
- [x] **0.4** Maintain the living plan at `ROADMAP.md` (moved from `.vscode/plan.md`). Files: `ROADMAP.md`. Namespace: n/a. Verify: file exists at `ROADMAP.md`. Depends: none.
- [x] **0.5** Common build properties and version. File: `Directory.Build.props`. Namespace: n/a. Set LangVersion latest, Nullable enable, ImplicitUsings enable, AnalysisLevel latest, TreatWarningsAsErrors for non-test projects, Version 0.1.0. Verify: `dotnet build` clean. Depends: 0.1.
- [x] **0.6** Pin SDK. File: `global.json`. Namespace: n/a. Pin 10.0.x rollForward latestFeature (currently `10.0.302`). Verify: `dotnet --version` honors pin. Depends: 0.1.
- [x] **0.7** Ignore rules. File: `.gitignore`. Namespace: n/a. Ignore bin/, obj/, *.db, *.db-wal, *.db-shm, ROT1_4Src/player/, ROT1_4Src/log/. Verify: `git status` clean of build artifacts. Depends: 0.1.
- [x] **0.8** Benchmark harness. Files: `benchmarks/RotMud.Benchmarks/RotMud.Benchmarks.csproj`, `benchmarks/RotMud.Benchmarks/Program.cs`. Namespace: `RotMud.Benchmarks`. Add BenchmarkDotNet 0.15.8; register project in `RotMud.slnx`. Verify: `dotnet run -c Release --project benchmarks/RotMud.Benchmarks` prints results. Depends: 0.1.
- [ ] **0.9** CI (optional). File: `.github/workflows/ci.yml`. Namespace: n/a. Build and test on push/PR. Verify: workflow passes in GitHub Actions. Depends: 0.5, 0.6.
- [x] **0.10** Reference documentation set. Files: `docs/README.md`, `docs/architecture/overview.md`, `docs/formats/area-file-spec.md`, `docs/formats/bitvectors-and-flags.md`, `docs/scripting/mobprogs-and-roslyn.md`, `docs/scripting/repl-guide.md`, `docs/persistence/schema.md`. Namespace: n/a. Target design and legacy contracts, sourced from `ROT1_4Src/`. Verify: files exist, links resolve, and claims match the cited C source. Depends: 0.4.
- [x] **0.11** Extended reference documentation. Files: `docs/protocol/websocket.md`, `docs/systems/engine-mechanics.md`, `docs/reference/commands.md`, `docs/reference/ansi-and-prompt.md`. Namespace: n/a. Wire protocol, ROT mechanics, command dispatch, and ANSI/prompt contracts. Verify: index links resolve and constants match `merc.h`, `interp.c`, `fight.c`, `update.c`, and `comm.c`. Depends: 0.10.
- [x] **0.12** Documentation audit against `ROT1_4Src/`. Files: `docs/formats/bitvectors-and-flags.md`, `docs/formats/area-file-spec.md`, `docs/scripting/mobprogs-and-roslyn.md`, `docs/systems/engine-mechanics.md`, plus new `docs/architecture/security.md`, `docs/operations/runbook.md`, `docs/development/testing.md`, `docs/client/web-terminal.md`, `docs/scripting/olc.md`, `docs/systems/progression.md`, `docs/GLOSSARY.md`. Verify: every corrected claim cites `merc.h`, `mob_prog.c`, `olc.c`, or `db.c`. Depends: 0.11.

Phase 0 verification: `dotnet build` and `dotnet test tests/RotMud.Tests/RotMud.Tests.csproj` green after 0.5-0.7.

## Phase 1: Ingestion & Compatibility Layer

[STATUS: COMPLETE]

- [x] **1.1** Span cursor. File: `src/RotMud.IO/Lexing/AreaSpanLexer.cs`. Namespace: `RotMud.IO.Lexing`. `ref struct` over `ReadOnlySpan<char>` with `ReadTildeString`, `ReadNumber`, `ReadWordSpan`, `ReadLetter`, `ReadFlag`, `ReadToEol`. Zero allocation; strips `\r`; leading `\n` clean on tilde strings. Verify: xUnit `AreaSpanLexerTests` (tilde, CRLF, signed numbers with `|`, flag negation). Depends: Phase 0.
- [x] **1.2** Dice. Files: `src/RotMud.Core/Dice/DiceRoll.cs`, `src/RotMud.Core/Dice/DiceRollParser.cs`. Namespace: `RotMud.Core.Dice`. Stack parser for `3d8+12`, `18d9+100`, `2d6+3`; roll via `Random.Shared`. Verify: xUnit `DiceRollParserTests`, `DiceRollRollTests`. Depends: Phase 0. Parallel with 1.1.
- [x] **1.3** 64-bit flags. Files: `src/RotMud.Core/Flags/`: `ActFlags.cs`, `PlayerFlags.cs`, `AffectedBy.cs`, `ShieldFlags.cs`, `WearFlags.cs`, `RoomFlags.cs`, `ExtraFlags.cs`, `ExitFlags.cs`, `OffenseFlags.cs`, `ImmunityFlags.cs`, `ResistanceFlags.cs`, `VulnerabilityFlags.cs`, `FormFlags.cs`, `PartFlags.cs`, `CommFlags.cs`, `WiznetFlags.cs`, `FlagParser.cs`. Namespace: `RotMud.Core.Flags`. `[Flags] enum : ulong`; `FlagParser` maps `A`=1<<0 ... `Z`=1<<25, `a`=1<<26 ... `z`=1<<51; supports `-` negation and `|` chaining with `fread_flag` addition semantics. Verify: xUnit `FlagParserTests`, `FlagVectorTests`. Depends: Phase 0. Parallel with 1.1.
- [x] **1.4** Area records. Files: `src/RotMud.Core/Domain/AreaHeader.cs`, `MobileData.cs`, `ObjectData.cs`, `RoomData.cs`, `DoorData.cs`, `ResetData.cs`, `ShopData.cs`, `MobProgData.cs`, `ExtraDescription.cs`, `AffectData.cs`. Namespace: `RotMud.Core.Domain`. Plain record types matching ROT field layout, including `MobProgTrigger`, `MobProgBinding`, and `AffectWhere`. Verify: compile; consumed by 1.5; `AreaRecordTests` guards slots and defaults. Depends: 1.2, 1.3.
- [x] **1.5** Area loader. Files: `src/RotMud.IO/Area/AreaLoader.cs`, `AreaFile.cs`, `AreaLookups.cs`; `AreaSpanLexer` gains `PushBack` and `ReadLineSpan`. Namespace: `RotMud.IO.Area`. Dispatch `#AREADATA`, `#AREA`, `#MOBILES` (new format), `#MOBOLD`, `#OBJECTS` (new), `#OBJOLD`, `#ROOMS`, `#RESETS`, `#MOBPROGS`, `#SHOPS`, `#SPECIALS`, `#HELPS`, `#SOCIALS`, `#$`. Verify: xUnit `AreaLoaderTests` on `limbo.are`, `shire.are`, `chapel.are`, plus synthetic legacy, reset-order, door-reset, and MobProg cases. A manual probe loaded all 62 listed files plus the `$` terminator. Depends: 1.1, 1.4.
- [x] **1.6** ROM 2.4 normalizer. Files: `src/RotMud.IO/Area/Rom24Normalizer.cs`, `AreaFile.cs` (`AreaFlavor`, `Flavor`), `AreaLoader.cs` (format-string detection). Namespace: `RotMud.IO.Area`. Detect flavor from the legacy `#AREA` format string; modern `#AREADATA` is ROT 1.4. Move legacy `AFF_SANCTUARY` (1<<7) to `ShieldFlags.Sanctuary` and clear the unused `affected_by` bits `B`, `H`, `N`, and `O`. ROM has no stun column; the runtime character starts at `Stun = 0` in 2.2. Verify: xUnit `Rom24NormalizerTests`. Depends: 1.5.
- [x] **1.7** Full corpus probe. File: `tests/RotMud.Tests/AreaLoaderFullCorpusTests.cs`. Loads all 62 files listed in `ROT1_4Src/area/area.lst` in order, including the five helper files, and asserts no exceptions, ROT flavor, header names, rooms per area file, and aggregate nonzero mobiles, objects, rooms, resets, shops, and specials. Per-file counts are written to test output. Depends: 1.6.

## Phase 2: Core Domain Model & Deterministic Loop

[STATUS: COMPLETE]

- [x] **2.1** Currency. File: `src/RotMud.Core/Money/Currency.cs`. Namespace: `RotMud.Core.Money`. `readonly record struct` with `long Platinum, Gold, Silver`; `TotalSilver`; `Normalize()`; add/subtract; weight. Verify: xUnit `CurrencyTests` (1 plat = 100 gold = 10,000 silver; carry). Depends: Phase 1.
- [x] **2.2** Vitals. File: `src/RotMud.Core/Domain/Vitals.cs`. Namespace: `RotMud.Core.Domain`. `Hit/Mana/Move` with `MaxHit/MaxMana/MaxMove` (signed `short`, cap 32767); `int Stun` counter. Verify: xUnit `VitalsTests`. Depends: Phase 1. Parallel with 2.1.
- [x] **2.3** Cyclic entity graph. Files: `src/RotMud.Core/Domain/Character.cs`, `Area.cs`, `Room.cs`, `Exit.cs`, `GameObject.cs`. Namespace: `RotMud.Core.Domain`. Cyclic refs: `Character.Fighting`, `Character.InRoom`, `Room.People`, `Character.Leader/Followers` (followers by scan). Verify: xUnit `EntityGraphTests` (cycles traverse safely, abandoned cycles collected). Depends: 2.2.
- [x] **2.4** World + action queue. Files: `src/RotMud.Core/Domain/MudWorld.cs`, `src/RotMud.IO/Area/AreaCorpusLoader.cs`, `LegacyObjectConverter.cs`, `WorldAssembler.cs`. Namespace: `RotMud.Core.Domain` and `RotMud.IO.Area`. Indexes for rooms/mobiles/objects; `EnqueueAction(Action)` over `ConcurrentQueue<Action>` with a bounded drain. World assembly also applies `convert_objects`/`convert_object` to legacy `#OBJOLD` records, because level derivation needs resets, mobiles, and shops from every area. Verify: xUnit `MudWorldTests`, `LegacyObjectConverterTests`, `WorldAssemblerTests`, plus `MudWorldLookupBenchmarks`. Depends: 2.3.
- [x] **2.5** Pulse constants. File: `src/RotMud.Core/Domain/PulseConstants.cs`. Namespace: `RotMud.Core.Domain`. `PulsesPerSecond = 4`, `PulseViolence = 12`, `PulseMobile = 16`, `PulseMusic = 24`, `PulseTick = 240`, `PulseArea = 480`, plus `PulseScheduler`. Verify: xUnit `PulseSchedulerTests`. Depends: Phase 1. Parallel with 2.1-2.4.
- [x] **2.6** Game loop. File: `src/RotMud.Server/Loop/GameLoop.cs`. Namespace: `RotMud.Server.Loop`. `PeriodicTimer(250ms)`; synchronous step drains action queue then one command per connection; pulse phase scheduling. Verify: xUnit `GameLoopTests` (`Step()` driven) + `RunAsync` cancellation probe. Depends: 2.4, 2.5.
- [x] **2.7** Connection mailbox. Files: `src/RotMud.Server/Net/ConnectionChannel.cs`, `CommandInput.cs`. Namespace: `RotMud.Server.Net`. `Channel<string>` with `SingleWriter = true`, `SingleReader = true` per connection, bounded with a dropped-input counter; C `read_from_buffer` canonicalisation. Verify: xUnit `ConnectionChannelTests`, `CommandInputTests`. Depends: Phase 1. Parallel with 2.6.

## Phase 3: Network Transport & WebSocket Protocol

[STATUS: COMPLETE]

- [x] **3.1** WebSocket endpoint. Files: `src/RotMud.Server/Net/RotMudWebSocketEndpoint.cs`, `WebConstants.cs`, `WebSocketCloseCode`, `TextFrameLineReader.cs`, `ClientControlMessage.cs`, `ControlMessageReader.cs`, `ControlMessageWriter.cs`. Namespace: `RotMud.Server.Net`. Accepts `/ws`, rejects a foreign `Origin` with 4003, splits text frames into canonical lines and queues them on `ConnectionChannel`, enforces the 8 KiB frame cap and the 64-line cap (1008), rejects NUL and invalid UTF-8 (1007), and parses binary control frames strictly. Verify: xUnit `TextFrameLineReaderTests`, `ControlMessageReaderTests`, `WebSocketTransportTests`. Depends: 2.7.
- [x] **3.2** Descriptor state machine and login. Files: `src/RotMud.Server/Net/ConnectionState.cs`, `DescriptorData.cs`, `SessionRegistry.cs`, `ILoginAuthenticator.cs`, `LoginFlow.cs`, `LoginOptions.cs`, `DevelopmentAuthenticator.cs`, `RejectingAuthenticator.cs`, `DescriptorRouter.cs`, `ICommandExecutor.cs`, `PlaceholderCommandExecutor.cs`, `RoomDescriber.cs`. Namespace: `RotMud.Server.Net`. All 16 `CON_*` states with ROT numbering and kebab wire names; a working banner, name, masked-password, then `CON_PLAYING` loop behind `ILoginAuthenticator`; a transient-character development authenticator until Phase 6. Verify: xUnit `ConnectionStateTests`, `SessionRegistryTests`, `WebSocketTransportTests`. Depends: 2.7, 2.4. Parallel with 3.1.
- [x] **3.3** Outbound writer. Files: `src/RotMud.Server/Net/OutboundBuffer.cs`, `PooledBufferWriter.cs`, `PromptWriter.cs`. Namespace: `RotMud.Server.Net`. Bounded 1 MiB outbound queue closed with 4002 when a client stops reading; `bust_a_prompt` port with `comm` gating, the battle block, the compact newline, and no trailing `\r\n`; `\n\r` normalized to `\r\n`; the `!fcommand` leading break. `Character` gains `Comm`, `Prompt`, `Prefix`, `Experience`, and `Color`. Verify: xUnit `OutboundBufferTests`, `PromptWriterTests` including an allocation guard. Depends: 3.5.
- [x] **3.4** Program wiring. Files: `src/RotMud.Server/Program.cs`, `src/RotMud.Server/Loop/PulseLoopService.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/wwwroot/index.html`, `appsettings.json`, `appsettings.Development.json`. Namespace: `RotMud.Server`. Binds `RotMud:*`, boots the corpus synchronously with a `AreasEnabled` switch and fail-fast errors, hosts `GameLoop` as a background service, enables WebSockets, maps `/ws`, serves `wwwroot`, and adds `GET /healthz`. Verify: `dotnet run --project src/RotMud.Server/RotMud.Server.csproj`, `curl /healthz`, and a live WebSocket login. Depends: 3.1, 3.2, 3.3, 3.5, 2.6.
- [x] **3.5** ANSI token transform, pulled forward from 4.3. Files: `src/RotMud.IO/Ansi/AnsiParser.cs`, `AnsiPalette.cs`, `AnsiColorState.cs`, `AnsiChannelPalette.cs`. Namespace: `RotMud.IO.Ansi`. One-pass brace token transform to UTF-8 SGR across the base, bright, control, and 22 channel tables, with `{{`, unknown-token reset, colour-off passthrough, and per-channel overrides. Verify: xUnit `AnsiParserTests` byte-exact per token. Depends: Phase 1.
- [x] **3.6** Transport probes. Files: `tests/RotMud.Tests/RotMudServerFactory.cs`, `WebSocketTransportTests.cs`. Namespace: `RotMud.Tests`. Adds `Microsoft.AspNetCore.Mvc.Testing` and drives the real pipeline in memory through `WebApplicationFactory<Program>` plus `WebSocketClient`, covering upgrade, login masking, look, one command per pulse, overlong lines, invalid UTF-8, malformed control JSON, the 64-line cap, version mismatch, and origin rejection. Verify: `dotnet test tests/RotMud.Tests/RotMud.Tests.csproj`. Depends: 3.1 to 3.4.

## Phase 4: Fast Command Dispatcher & ANSI Engine

[STATUS: NOT STARTED]

- [ ] **4.1** Command table. Files: `src/RotMud.Commands/Interp/CommandDef.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`. Namespace: `RotMud.Commands.Interp`. Fields `Name, Position, Level, Tier, Log, Show`; ordered as ROT `cmd_table` (`k`/kill before `kick`). Verify: xUnit `CommandTableOrderingTests`. Depends: Phase 2.
- [ ] **4.2** Interpreter. File: `src/RotMud.Commands/Interp/Interpreter.cs`. Namespace: `RotMud.Commands.Interp`. First-match-wins prefix via `ReadOnlySpan<char>.StartsWith(..., StringComparison.OrdinalIgnoreCase)`; first-char equality; position/level/tier gating. Verify: xUnit `InterpreterTests` (`k`->kill, `kic`->kick, position blocks). Depends: 4.1.
- [ ] **4.3** ANSI command output. File: `src/RotMud.Commands/Verbs/SendToCharacter.cs`. Namespace: `RotMud.Commands.Verbs`. The brace transform itself landed early as milestone 3.5 in `RotMud.IO.Ansi`; 4.3 keeps only the `send_to_char` equivalent that resolves `PLR_COLOUR`, `ch->color`, and the channel overrides per recipient. Verify: xUnit `SendToCharacterTests`. Depends: 3.5, 4.2.
- [ ] **4.4** Keyword resolution. File: `src/RotMud.Commands/Lookup/KeywordResolver.cs`. Namespace: `RotMud.Commands.Lookup`. `is_name` equivalent over space-delimited keyword lists. Verify: xUnit `KeywordResolverTests`. Depends: Phase 1. Parallel with 4.1-4.3.
- [ ] **4.5** Core verb stubs. Files: `src/RotMud.Commands/Verbs/LookCommand.cs`, `MovementCommands.cs`, `SayCommand.cs`. Namespace: `RotMud.Commands.Verbs`. Minimal `look`, directions, `say` to smoke test the loop end to end. Verify: integration probe. Depends: 4.2.

## Phase 5: Roslyn CIL MobProg Engine

[STATUS: NOT STARTED]

- [ ] **5.1** ProgContext. File: `src/RotMud.Core/Domain/ProgContext.cs`. Namespace: `RotMud.Core.Domain`. Ambient `ch`, `victim`, `room`, `args`, `rnd`. Verify: compile. Depends: 2.3.
- [ ] **5.2** MobProg parser. Files: `src/RotMud.Scripting/MobProg/MobProgAst.cs`, `src/RotMud.Scripting/MobProg/MobProgParser.cs`. Namespace: `RotMud.Scripting.MobProg`. Parse `if ispc($n)`, `level($n) < 10`, `rand(50)`, else/endif, actions. Verify: xUnit `MobProgParserTests`. Depends: 5.1.
- [ ] **5.3** Transpiler. File: `src/RotMud.Scripting/MobProg/MobProgTranspiler.cs`. Namespace: `RotMud.Scripting.MobProg`. AST to C# `SyntaxTree` via Roslyn `SyntaxFactory`. Verify: xUnit `MobProgTranspilerTests`. Depends: 5.2.
- [ ] **5.4** Compiler + emit. File: `src/RotMud.Scripting/MobProg/MobProgCompiler.cs`. Namespace: `RotMud.Scripting.MobProg`. `CSharpCompilation` in-memory emit; strongly typed `Action<ProgContext>` delegates. Verify: xUnit `MobProgCompilerTests`. Depends: 5.3.
- [ ] **5.5** Collectible ALC. File: `src/RotMud.Scripting/MobProg/MobProgAssemblyLoadContext.cs`. Namespace: `RotMud.Scripting.MobProg`. `AssemblyLoadContext(isCollectible: true)`; unload on area reload. Verify: unload probe. Depends: 5.4.
- [ ] **5.6** Area MobProg wiring. Load `#MOBPROGS` records and bind compiled delegates; invoke on trigger. Verify: integration probe with a test area. Depends: 5.5, 1.7.

## Phase 6: Modern Persistence & Cryptography

[STATUS: NOT STARTED]

- [ ] **6.1** SQLite WAL. File: `src/RotMud.Server/Persistence/SqliteDatabase.cs`. Namespace: `RotMud.Server.Persistence`. Add `Microsoft.Data.Sqlite` to Server; WAL mode; schema `characters(id PK, name_normalized UNIQUE, account_id, level, clan_id, password_hash, updated_at, data)`. Verify: xUnit `SqliteDatabaseTests`. Depends: Phase 2. Parallel with Phases 3-5.
- [ ] **6.2** Save DTO + JSON. File: `src/RotMud.Core/Serialization/CharacterSaveData.cs`. Namespace: `RotMud.Core.Serialization`. `System.Text.Json` source-generated context; whole graph in single `data` column. Verify: xUnit `CharacterSaveDataSerializationTests`. Depends: Phase 2. Parallel with 6.1.
- [ ] **6.3** Async repository. File: `src/RotMud.Server/Persistence/CharacterRepository.cs`. Namespace: `RotMud.Server.Persistence`. `SELECT data FROM characters WHERE name_normalized = @name LIMIT 1`; upsert; `ValueTask`; never blocks pulse loop. Verify: xUnit `CharacterRepositoryTests` (in-memory SQLite). Depends: 6.1, 6.2.
- [ ] **6.4** Argon2id. File: `src/RotMud.Server/Security/PasswordHasher.cs`. Namespace: `RotMud.Server.Security`. Add `Konscious.Security.Cryptography.Argon2` (or platform binding); salt >= 16 bytes via `RandomNumberGenerator`; memory >= 64 MB, iterations >= 3, parallelism >= 2. Verify: xUnit `PasswordHasherTests` (roundtrip). Depends: Phase 2. Parallel with 6.1-6.3.
- [ ] **6.5** Constant-time compare. File: `src/RotMud.Server/Security/TokenComparer.cs`. Namespace: `RotMud.Server.Security`. `CryptographicOperations.FixedTimeEquals` for hashes/tokens. Verify: xUnit `TokenComparerTests`. Depends: Phase 2. Parallel with 6.4.

## Phase 7: Live Roslyn REPL

[STATUS: NOT STARTED]

- [ ] **7.1** ScriptHost. File: `src/RotMud.Scripting/Repl/ScriptHost.cs`. Namespace: `RotMud.Scripting.Repl`. `ScriptState<object>`; ambient `World`, `Self`, `Dump`, `Announce`. Verify: xUnit `ScriptHostTests`. Depends: 2.4.
- [ ] **7.2** Loopback listener. File: `src/RotMud.Server/Repl/ReplServer.cs`. Namespace: `RotMud.Server.Repl`. `TcpListener` on `127.0.0.1:4040`. Verify: xUnit `ReplServerTests` (connect, send line). Depends: 7.1. Parallel with 7.3.
- [ ] **7.3** Immortal eval command. File: `src/RotMud.Commands/Verbs/EvalCommand.cs`. Namespace: `RotMud.Commands.Verbs`. Level 105+ gate; compile async; invoke via `MudWorld.EnqueueAction`. Verify: xUnit `EvalCommandTests` + probe. Depends: 7.1, 4.2.
- [ ] **7.4** Thread-safety integration. Confirm compile off-loop and invocation enqueued. Verify: integration probe from REPL and eval. Depends: 7.2, 7.3.

## Phase 8: In-Browser Web Terminal (Front End)

[STATUS: NOT STARTED]

- [ ] **8.1** Static SPA. Files: `src/RotMud.Server/wwwroot/index.html`, `style.css`. Serve via `UseDefaultFiles`/`UseStaticFiles`. Verify: GET `/` returns index.html. Depends: 3.4. Parallel with Phases 5-7.
- [ ] **8.2** xterm.js terminal. File: `src/RotMud.Server/wwwroot/index.html`. Include `xterm`, `@xterm/addon-fit`, `@xterm/addon-webgl` (CDN or bundled npm); ANSI render. Verify: manual browser. Depends: 8.1.
- [ ] **8.3** WebSocket framing client. File: `src/RotMud.Server/wwwroot/terminal.js`. Open `ws://host/ws`; UTF-8/binary frames; send input lines; render output. Verify: manual browser + `ClientWebSocket` probe. Depends: 8.2.
- [ ] **8.4** Password masking. File: `src/RotMud.Server/wwwroot/terminal.js` + `DescriptorData.cs`. Client/server control messages toggle masking (no Telnet IAC). Verify: manual. Depends: 8.3, 3.2.

## Cross-Phase Dependencies

- Phase 1 depends on Phase 0.
- Phase 2 depends on Phase 1 (records, flags, dice) for domain types.
- Phase 3 depends on Phase 2 (loop, mailbox).
- Phase 4 depends on Phase 2 and Phase 3 (interpreter over descriptors) and Phase 1 (ANSI tokens from area strings).
- Phase 5 depends on Phase 1 (MOBPROGS parsed) and Phase 2 (ProgContext/entities).
- Phase 6 depends on Phase 2 (character graph to serialize); independent of Phases 3-5 and 7-8.
- Phase 7 depends on Phase 2 (EnqueueAction) and Phase 4 (eval command).
- Phase 8 depends on Phase 3 (WebSocket) and Phase 4 (ANSI output); independent of Phases 5-7.

Parallel opportunities: Core-side work (1.2, 1.3, 2.1, 2.2, 2.5) vs IO-side (1.1, 1.5); Phase 6 crypto/serialization parallel to Phases 3-5; Phase 8 front-end parallel to Phases 5-7.

## Changelog & Architectural Decisions

2026-10-24: [Architectural Decision] - Currency is 3-tier (Platinum/Gold/Silver), no Copper; supersedes the 4-tier claim in copilot-instructions.md.
2026-10-24: [Architectural Decision] - ShieldFlags.Sanctuary = 1<<7 (SHD_SANCTUARY); legacy ROM AFF_SANCTUARY (H = 1<<7) maps to ShieldFlags.Sanctuary, not 1<<9.
2026-10-24: [Architectural Decision] - Stun is an int round-counter with no max and no prompt token; default prompt is <hp m mv> with no trailing CRLF.
2026-10-24: [Architectural Decision] - Keep net10.0 target framework (satisfies the .NET 8/9+ directive).
2026-10-24: [Verified] - Solution scaffold exists: 6 projects, xUnit 2.9.3, Roslyn 5.9.0 packages in RotMud.Scripting; dotnet build and dotnet test green with placeholder test.
2026-10-24: [Implemented] - Created the living plan tracker (milestone 0.4 complete).
2026-10-24: [Implemented] - Added repo-root `README.md`, MIT `LICENSE`, and `.gitignore` (milestone 0.7 complete).
2026-10-24: [Implemented] - Added root `CHANGELOG.md`; versioned the first pass as v0.1.0.
2026-10-24: [Implemented] - Added `Directory.Build.props` with `Version` 0.1.0 and common build properties (milestone 0.5 complete).
2026-10-24: [Implemented] - Added root `CONTRIBUTING.md` covering zero-allocation, loop determinism, testing, and Git conventions.
2026-10-24: [Modified] - Moved the living plan from `.vscode/plan.md` to `ROADMAP.md`; updated `CONTRIBUTING.md` and `CHANGELOG.md` references.
2026-10-24: [Modified] - Added links to `ROADMAP.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, and `LICENSE` in `README.md`.
2026-10-24: [Modified] - Added a living-documentation maintenance directive to `.github/copilot-instructions.md` requiring `ROADMAP.md` and `CHANGELOG.md` updates for implemented, changed, or removed features.
2026-10-24: [Modified] - Corrected ROT 1.4 invariants in `.github/copilot-instructions.md` to match `ROT1_4Src/` (3 vitals plus Stun counter, 3-tier currency, `SHD_*` shield bits, ANSI tokens, legacy `AFF_SANCTUARY` at `1 << 7`).
2026-10-24: [Modified] - Updated `.github/copilot-instructions.md` title and introduction from .NET 8/9 to .NET 10 to match the `net10.0` target.
2026-10-24: [Modified] - Fixed prefix-match direction, `eval` level gate, dice notation, and C source path in `.github/copilot-instructions.md`; added a Source Fidelity Contract section (area dispatch, dual formats, command gating, login states, flag reading, shared `act` field, `affected_by` gaps, `is_name`, constants).
2026-10-24: [Modified] - Folded the remaining ROT 1.4 fidelity details into `.github/copilot-instructions.md` (area record details, door/reset/vnum/object-condition rules, mob AC scaling, vitals/currency/stun tick rules, prompt and ANSI token extras).
2026-10-24: [Implemented] - Added path-scoped Copilot instruction files under `.github/instructions/` for Core, IO, Commands, Scripting, Server, Tests, and docs.
2026-10-24: [Implemented] - Added root `global.json` pinning SDK `10.0.302` with `rollForward: latestFeature` and `allowPrerelease: false` (milestone 0.6 complete).
2026-10-24: [Implemented] - Added `benchmarks/RotMud.Benchmarks` (BenchmarkDotNet 0.15.8, exe, Core and IO references) registered in `RotMud.slnx`; added `Lexing/WordScanBenchmarks` as a runnable smoke benchmark (milestone 0.8 complete).
2026-10-24: [Architectural Decision] - `WordScanBenchmarks` is scaffolding only. It previews the `AreaSpanLexer` word-scan contract and is replaced by real lexer and dice benchmarks in Phase 1.
2026-10-24: [Implemented] - Replaced the VS Code task set with `rotmud: build`, `rotmud: test`, `rotmud: verify`, `rotmud: run`, `rotmud: benchmark`, and `rotmud: benchmark (smoke)`; added a browser launch profile that opens the app URL from the Kestrel log line.
2026-10-24: [Implemented] - Added the `docs/` reference set (system topology, area file spec, 64-bit flag map, MobProg/Roslyn pipeline, REPL guide, persistence schema) and linked it from `README.md` (milestone 0.10).
2026-10-24: [Verified] - `ROT1_4Src/src/merc.h` defines `PULSE_TICK` as 240 pulses (60 s) and `PULSE_AREA` as 480 pulses (120 s). Milestone 2.5 lists `PulseTick = 120`; the source value wins under the Source Fidelity Contract, so milestone 2.5 needs correction before Phase 2.
2026-10-24: [Verified] - The `eval` trust gate is recorded as `LEVEL_IMMORTAL` (102) in `.github/copilot-instructions.md` and as 105+ in milestone 7.3. The two must be reconciled before Phase 7; `docs/scripting/repl-guide.md` documents both.
2026-10-24: [Implemented] - Added `docs/protocol/websocket.md`, `docs/systems/engine-mechanics.md`, `docs/reference/commands.md`, and `docs/reference/ansi-and-prompt.md`; updated the docs index (milestone 0.11 complete).
2026-10-24: [Implemented] - Audited the docs against `ROT1_4Src/`; corrected MobProg keyword behavior, added the remaining flag vectors, documented socials and exit fixups, and added security, operations, testing, client, OLC, and glossary references (milestone 0.12 complete).
2026-10-24: [Modified] - Polished the docs set: unified status labels, terminology, related-document sections, and added a status legend, reading paths, and a C source map to `docs/README.md`.
2026-10-24: [Architectural Decision] - Phase 0 remains `[STATUS: IN PROGRESS]` because optional milestone 0.9 (GitHub Actions CI) is still open.
2026-10-25: [Implemented] - Added `AreaSpanLexer` and `AreaFormatException` in `src/RotMud.IO/Lexing/`, with `AreaSpanLexerTests`, a `WordScanBenchmarks` rework, and a new `TildeStringBenchmarks` (milestone 1.1 complete; Phase 1 in progress).
2026-10-25: [Architectural Decision] - The `WordScanBenchmarks` scaffolding is now a real `AreaSpanLexer.ReadWordSpan` comparison, superseding the 2026-10-24 note that it would be replaced in Phase 1. A dice benchmark is still pending with milestone 1.2.
2026-10-25: [Fixed] - `AreaSpanLexer.ReadNumber` applies the sign before the `|` chain, matching `db.c:2714-2718`; `-1|2` is `1`, not `-3`.
2026-10-25: [Implemented] - Added `DiceRoll` and `DiceRollParser` in `src/RotMud.Core/Dice/`, with `DiceRollParserTests`, `DiceRollRollTests`, and `DiceRollBenchmarks` (milestone 1.2 complete).
2026-10-25: [Architectural Decision] - Dice notation is `NdS+B` parsed over `ReadOnlySpan<char>` with zero allocation; the separator is a lowercase `d`, whitespace is allowed around tokens, and a `-` bonus is accepted as a port extension while `.are` files keep the three-token form.
2026-10-25: [Implemented] - The dice benchmark promised on 2026-10-25 now exists as `DiceRollBenchmarks`, closing the pending item recorded with milestone 1.2.
2026-10-25: [Modified] - Polished `DiceRoll` and `DiceRollParser`: shared the maximum formula, replaced the roll branches with a switch expression, formatted the bonus with one invariant format string, and removed a redundant second-`d` guard that the digit scanner already rejects.
2026-10-25: [Implemented] - Added the 64-bit flag vectors under `src/RotMud.Core/Flags/` and `FlagParser` with `fread_flag` semantics, plus `FlagParserTests` and `FlagVectorTests` (milestone 1.3 complete).
2026-10-25: [Architectural Decision] - Player flags get their own `PlayerFlags` enum over the shared `act` field, selected by `IS_NPC`. The documented extra vectors (`ExtraFlags`, `FormFlags`, `PartFlags`, `CommFlags`, `WiznetFlags`) ship in milestone 1.3 instead of waiting for later phases.
2026-10-25: [Modified] - `AreaSpanLexer` now calls `FlagParser.LetterBit` instead of carrying a private copy of the letter mapping.
2026-10-25: [Fixed] - Corrected `docs/formats/bitvectors-and-flags.md`: flag negation sign-extends, so the 64-bit form is `0UL - value`, not `~value`, and `|` chains add (`A|A` is 2).
2026-10-25: [Modified] - Replaced the recursive `|` handling in `FlagParser.TryParse` with a bounded loop that tracks the running sign; semantics are unchanged and long chains cannot exhaust the stack.
2026-10-25: [Implemented] - Added the area record set under `src/RotMud.Core/Domain/` (`AreaHeader`, `MobileData`, `ObjectData`, `RoomData`, `DoorData`, `ResetData`, `ShopData`, `MobProgData`, `ExtraDescription`, `AffectData`) plus `ExitFlags`, `MobProgTrigger`, `MobProgBinding`, and `AreaRecordTests` (milestone 1.4 complete).
2026-10-25: [Architectural Decision] - Area records hold file-derived prototype data only. C list pointers, runtime counters, the shop link, and `special` bindings are omitted; exit targets stay vnums, and the cyclic room and character graph is deferred to Phase 2.3. MobProg code is bound after load through `MobProgBinding.Code`.
2026-10-25: [Modified] - Polished the area records: corrected the `ShopData` profit direction comments against `get_cost`, renamed the dice record test, and documented `ExitFlags` and `MobProgTrigger` in the flag reference.
2026-10-25: [Implemented] - Added `AreaLoader`, `AreaFile`, and `AreaLookups` in `src/RotMud.IO/Area/`, with `AreaLoaderTests` covering `limbo.are`, `shire.are`, `chapel.are`, legacy headers and records, deferred resets, door resets, and MobProg bindings (milestone 1.5 complete). A manual probe loaded all 63 `area.lst` entries without exceptions.
2026-10-25: [Architectural Decision] - The loader accepts sections in any order and defers resets and door resets until every room exists. Cross-file references (shop keepers, MobProg bindings, exits) stay unresolved in the single-file result and are joined by the world loader. Header-less `#HELPS` and `#SOCIALS` files get a synthesized header so the helper files in `area.lst` load. Legacy `#AREA`, `#MOBOLD`, and `#OBJOLD` records are normalized at load time (`convert_mobile`, `convert_object`), including the legacy random attack type drawn from `Random.Shared`.
2026-10-25: [Modified] - `AreaSpanLexer` gained `PushBack` and `ReadLineSpan`; `ReadLineSpan` consumes the first character and handles CRLF pairs.
2026-10-25: [Fixed] - `D` resets adjust the door and are not stored in the room reset list, matching `load_resets`.
2026-10-25: [Fixed] - Door resets reject door numbers outside 0 to 5, matching the `MAX_DIR - 1` bound in `load_resets`, and MobProg bindings are stored in execution order (last file record first) to match the C prepend in `db2.c`.
2026-10-25: [Implemented] - Added `AreaFlavor`, `AreaFile.Flavor`, and `Rom24Normalizer`; the legacy `#AREA` format string now selects ROM 2.4 or ROT 1.4 normalization, ROM sanctuary moves to `ShieldFlags.Sanctuary`, and unused `affected_by` bits are cleared (milestone 1.6 complete).
2026-10-25: [Architectural Decision] - Flavor detection uses the first token of the legacy `#AREA` format string; a `ROM` prefix selects ROM 2.4 and modern `#AREADATA` files are always ROT 1.4. Stun stays runtime state: ROM has no stun column and the character's `Vitals.Stun` starts at 0 in Phase 2.2, so no prototype field is added.
2026-10-25: [Architectural Decision] - The ROM 2.4 normalizer adjusts flag semantics on records the ROT loader already parsed. It does not add a separate ROM field-order parser; raw ROM records with different column counts would need a loader-level flavor branch before normalization.
2026-10-25: [Implemented] - Added `AreaLoaderFullCorpusTests`; all 62 files listed in `area.lst` load in order, helper files are recognized, every area file has rooms, and aggregate mobile/object/room/reset/shop/special counts are nonzero (milestone 1.7 complete; Phase 1 complete).
2026-10-25: [Architectural Decision] - The corpus probe validates parsing only. Exit target resolution, the `ROOM_NO_MOB` fixup, and MobProg delegate binding remain post-load world work in Phases 2.3 and 5.6.
2026-10-25: [Modified] - Phase 1 review clarification: `#OBJOLD` loading produces pre-conversion records. The cross-area `convert_objects` level derivation and `convert_object` rewrites need resets, mobiles, and shops from every area, so they are tracked under milestone 2.4 world assembly.
2026-10-25: [Removed] - Removed the Phase 0 `UnitTest1` placeholder now that Phase 1 has real test coverage.
2026-10-25: [Modified] - Replaced recursive `|` parsing in `AreaSpanLexer.ReadNumber` and `ReadFlag` with bounded loops, preserving C sign and chain semantics while preventing stack growth on long flag or number chains. Added nested-sign and 2048-term chain tests.
2026-10-25: [Implemented] - Added `Currency` with `TotalSilver`, `Normalize`, `Add`, `Subtract`, `TrySpend`, and the `get_carry_weight` contribution, plus `CurrencyTests` (milestone 2.1 complete).
2026-10-25: [Architectural Decision] - The currency type lives in `RotMud.Core.Money`, not `RotMud.Core.Currency`. A namespace named `Currency` shadows the `Currency` type inside every `RotMud.Core` file, so the milestone 2.1 namespace was corrected.
2026-10-25: [Implemented] - Added `Vitals` with signed 16-bit vital pairs, the stun round counter, clamping, and the regeneration helpers, plus `VitalsTests` (milestone 2.2 complete).
2026-10-25: [Architectural Decision] - `Vitals` uses signed `short`, superseding the `ushort` noted in milestone 2.2, because `damage()` lets `hit` go negative before `update_pos` resolves the strike. `Character.Vitals` is a ref-returning property so the pulse loop can adjust it in place.
2026-10-25: [Implemented] - Added `PulseConstants`, `PulseDue`, `PulsePhase`, and `PulseScheduler` replicating the `update_handler` counters, plus `PulseSchedulerTests` (milestone 2.5 complete).
2026-10-25: [Architectural Decision] - Pulse periods follow `merc.h`: 12 violence, 16 mobile, 24 music, 240 tick, 480 area. Milestone 2.5, `CHANGELOG.md`, and `.github/instructions/server.instructions.md` were corrected from the earlier `PulseTick = 120`.
2026-10-25: [Implemented] - Added the runtime entity graph (`Character`, `Room`, `Exit`, `GameObject`, `Area`) with prototype factories, room and object linkage helpers, and `EntityGraphTests` including a garbage-collection check for abandoned cycles (milestone 2.3 complete).
2026-10-25: [Architectural Decision] - Runtime state lives on new entity classes. The Phase 1 area records stay immutable prototypes with no back-pointers, and `MudWorld` supplies the area and vnum lookups instead.
2026-10-25: [Implemented] - Added `MudWorld` with vnum indexes, ordered area and entity lists, a bounded action queue, and the follower scan, plus `MudWorldTests` and `MudWorldLookupBenchmarks`.
2026-10-25: [Implemented] - Added `AreaCorpusLoader`, `LegacyObjectConverter`, and `WorldAssembler`, including the `fix_exits` pass and the `ROOM_NO_MOB` fixup, plus `LegacyObjectConverterTests`, `WorldAssemblerTests`, and a full-corpus assembly case (milestone 2.4 complete).
2026-10-25: [Architectural Decision] - `WorldAssembler` and `LegacyObjectConverter` live in `RotMud.IO` because they consume `AreaFile`, which `RotMud.Core` cannot reference. Converted prototypes are produced with `with` expressions and a fresh `Value` array, so no record becomes mutable. MobProg delegate binding stays in Phase 5.
2026-10-25: [Architectural Decision] - `convert_objects` resets the current mobile per room instead of reproducing the C function-scope carry-over. Legacy object levels can differ from the C build where a reset relies on that carry-over.
2026-10-25: [Fixed] - `AreaLoader` retains resets that target rooms in another file on `AreaFile.OrphanResets` and `AreaFile.OrphanDoorResets`; `WorldAssembler` attaches them after every room exists, matching the ordering `load_resets` relies on.
2026-10-25: [Fixed] - The converter reads the container's pending level for `P` resets and applies shopkeeper floors as a `UMAX` floor rather than an `UMIN` clamp.
2026-10-25: [Implemented] - Added `ConnectionChannel` (bounded, single writer and reader, one command per pulse, dropped-input counter) and `CommandInput` (the `read_from_buffer` canonicalisation rules), plus `ConnectionChannelTests` and `CommandInputTests` (milestone 2.7 complete).
2026-10-25: [Implemented] - Added `GameLoop` and `IPulseHandler` with the documented pulse order, guarded dispatch, and `PeriodicTimer` host, plus `GameLoopTests` (milestone 2.6 complete; Phase 2 complete).
2026-10-25: [Architectural Decision] - The mailbox is bounded at 64 lines with `BoundedChannelFullMode.Wait`, and the transport uses a non-blocking `TryWrite` so a full queue is detected and counted. `MudWorld.DrainActions` stops at `ActionDrainLimit` (4096) and leaves the remainder queued.
2026-10-25: [Modified] - `tests/RotMud.Tests` now references `RotMud.Server` so the loop and mailbox are tested through `Step()` rather than a wall clock.
2026-10-25: [Verified] - `dotnet build RotMud.slnx` is warning clean, 376 tests pass, the corpus assembler loads all 62 areas with no diagnostics, and the world lookup benchmark smoke run completes.
2026-10-25: [Fixed] - `Character.FromPrototype` now copies the fields `create_mobile` copies (damage dice, `DamRoll` from the damage bonus, damage type with the slash/pound/pierce roll, the four armour slots, offense/immunity/resistance/vulnerability flags, form, parts, size, material, group, and default position) and rolls a fixed sex when the prototype asks for a random one. `Trust` is left at 0 because `get_trust` derives it from level.
2026-10-25: [Fixed] - `Character.StartFighting` and `StopFighting` mirror `set_fighting` and `stop_fighting`: a second fight is refused, the fighting position is taken, the default position is restored, and the stun counter is cleared. Added `Positions` for the `POS_*` table.
2026-10-25: [Fixed] - Legacy weapon conversion clamps the dice count to at least one, because the C version divides by a dice count that reaches zero on a deeply negative level.
2026-10-25: [Modified] - Review cleanup: `MudWorld.Diagnostics` is read-only behind `AddDiagnostic`, duplicate rooms no longer allocate a discarded wrapper, `Room.AddCharacter` owns the zone link, the `GameObject` move helpers no longer detach twice, and the pulse phase switch throws on an unknown phase instead of silently running every pulse.
2026-10-25: [Modified] - Final Phase 2 polish: the input-limit documentation now matches `CommandInput` (254-character line cap, rejected rather than truncated, blank line becomes a space, `!` repeat counters) across the protocol, security, client, and command references; the architecture overview documents the boot sequence; the testing reference and README status were refreshed; and the converter switch blocks were reformatted to the repository formatting rules (`dotnet format` is clean).
2026-10-25: [Implemented] - Phase 3.1: added `MapRotMudWebSocket` with `/ws`, the `Origin` allowlist, `WebConstants` and `WebSocketCloseCode`, `TextFrameLineReader`, and a strict `ControlMessageReader`/`ControlMessageWriter`.
2026-10-25: [Implemented] - Phase 3.2: added `ConnectionState` with all 16 `CON_*` values, `DescriptorData`, `SessionRegistry`, `LoginFlow` with a masked password prompt, `ILoginAuthenticator` with development and rejecting implementations, and `DescriptorRouter` over an `ICommandExecutor` seam.
2026-10-25: [Implemented] - Phase 3.3: added `OutboundBuffer` with a 1 MiB backlog cap, `PooledBufferWriter`, and `PromptWriter` covering the `bust_a_prompt` gating, the battle block, the compact newline, and the no-trailing-newline rule.
2026-10-25: [Implemented] - Phase 3.4: wired `Program.cs` with `RotMud:*` options, synchronous fail-fast area boot behind `AreasEnabled`, `PulseLoopService`, `/ws`, static files, and `GET /healthz`.
2026-10-25: [Implemented] - Phase 3.5: pulled the ANSI brace transform forward from 4.3 as `RotMud.IO.Ansi` (`AnsiParser`, `AnsiPalette`, `AnsiColorState`, `AnsiChannelPalette`); 4.3 now keeps only the `send_to_char` equivalent.
2026-10-25: [Implemented] - Phase 3.6: added `RotMudServerFactory` and `WebSocketTransportTests`, driving the real pipeline in memory with `Microsoft.AspNetCore.Mvc.Testing` and `WebSocketClient`.
2026-10-25: [Architectural Decision] - `ConnectionState` carries all 16 `CON_*` names and ROT numeric values, superseding the three-value enum in the earlier 3.2 text, so `server.state` and the link-dead takeover state can round trip.
2026-10-25: [Architectural Decision] - The outbound queue is a multi-writer `Channel<byte[]>` with `Interlocked` byte accounting, not `System.IO.Pipelines`. `PipeWriter` allows one concurrent writer and both the socket receive loop and the pulse loop produce output for the same connection.
2026-10-25: [Architectural Decision] - Every `PromptWriter` call runs on the pulse thread. The receive loop keeps its own `PooledBufferWriter` for protocol errors and repeat warnings, because `DescriptorData.Staging` is pulse-thread state.
2026-10-25: [Architectural Decision] - `WriteLine` appends a terminator when the text does not already end with one, and `WriteText` writes verbatim. Login prompts use `WriteText` so the browser cursor stays on the prompt line, matching `send_to_char` calls that pass no trailing break.
2026-10-25: [Architectural Decision] - `PromptWriter.DefaultPrompt` is `<%hhp %mm %vmv> `. The C default is a `sprintf` format string, so its `%d` conversions are plain integers and its `%s` is `ch->prefix`; the port appends the prefix after expansion, exactly once.
2026-10-25: [Architectural Decision] - `%X` renders `none` for every recipient until the per-level experience table is ported. `%O` and `%R` emit nothing until OLC exists.
2026-10-25: [Architectural Decision] - Heartbeat timers are deferred to a later hardening pass. `WebConstants` names the 30 s ping and 90 s idle windows and `DescriptorData.MarkActivity` records activity, but no timer runs yet. The 1 MiB backlog cap and the 4002 close are implemented because they are the writer's design constraint.
2026-10-25: [Fixed] - `docs/architecture/overview.md` now documents drop-and-count backpressure for a full inbound queue, matching `ConnectionChannel.TryWrite`.
2026-10-25: [Fixed] - `docs/reference/ansi-and-prompt.md` now states that `%s` in the default prompt literal is `ch->prefix`, not silver; silver is `%s` only inside a player-configured prompt.
2026-10-25: [Fixed] - `.github/copilot-instructions.md` now records `PULSE_TICK = 240`, matching `merc.h`, `server.instructions.md`, and `PulseConstants`.
2026-10-25: [Verified] - `dotnet build RotMud.slnx` is warning clean and 539 tests pass. A live run against the full corpus loaded 62 areas and 4072 rooms with no diagnostics, `/healthz` reported both counts, and a WebSocket login reached play with correct prompt framing.2026-10-25: [Fixed] - Phase 3 review pass, lifecycle. The descriptor is now disposed on the pulse thread after `RemoveConnection`, never on the receive thread, so a flush or dispatch cannot observe a returned pooled buffer. `RequestClose` is a no-op after disposal, `Lifetime` returns a token captured at construction, and teardown detaches the character with `LeaveRoom` plus `MudWorld.RemoveCharacter`. Verified by `DeferredResultIsDiscardedWhenTheConnectionEnded`, and live by `/healthz` reporting zero characters after a disconnect.
2026-10-25: [Fixed] - Phase 3 review pass, leaks. `OutboundBuffer.Dispose` now drains queued payloads back to `ArrayPool`, and the password buffer is cleared and returned when the authenticator throws instead of on the success path only.
2026-10-25: [Fixed] - Phase 3 review pass, limits. Each receive fragment is capped at the remaining bytes of `WebConstants.MaxFrameBytes`, so an oversized frame closes with 1008 instead of overflowing the decode buffer. Covered by `OversizedFrameClosesTheSocket`.
2026-10-25: [Fixed] - Phase 3 review pass, protocol. A full inbound mailbox now closes the connection with 1008 instead of silently dropping input, the 45-repeat cutoff announces `*** I WARNED YOU!!! ***` before `quit`, and transport notices get a leading break so they never land on the prompt line.
2026-10-25: [Fixed] - Phase 3 review pass, login. An over-long name is rejected with `Illegal name, try another.` rather than truncated, and the first letter is capitalised the way `nanny` does.
2026-10-25: [Fixed] - Phase 3 review pass, configuration. `AllowedOrigins` binds the documented `RotMud:Web:AllowedOrigins` key; the earlier flat `RotMud:AllowedOrigins` key would have been ignored.
2026-10-25: [Modified] - Phase 3 review pass, cleanup. Removed the unused `SessionRegistry.Snapshot`, `DescriptorData.ModalState`, and `AnsiChannelPalette.Default`; added connection open and close logging so `DescriptorData.Id` and `RemoteAddress` are used; `/healthz` also reports `characters`; raised the control parser depth so an ignored nested field is not misreported as malformed; corrected the `TryDequeueCommand` doc and the `4001` close-code description.
2026-10-25: [Verified] - After the review pass: `dotnet build RotMud.slnx` is warning clean, `dotnet format --verify-no-changes` is clean, 553 tests pass, and a live login, `look`, and disconnect left `/healthz` at `characters` 0 and `connections` 0.
