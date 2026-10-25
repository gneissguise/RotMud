# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `MapRotMudWebSocket`: the `/ws` endpoint, with the `Origin` allowlist that
  rejects with 4003, an 8 KiB frame cap, a 64-line frame cap, NUL and invalid
  UTF-8 rejection, and strict binary control message parsing (`ROADMAP`
  milestone 3.1).
- `TextFrameLineReader`: span-based splitting on `\n`, `\r`, and `\r\n` with
  consecutive terminators consumed as one break, NUL detection, and the 64-line
  limit.
- `ConnectionState` and `ConnectionStates`: all 16 `CON_*` states with ROT
  numeric values, kebab-case wire names, and the password-state predicate.
- `DescriptorData`, `SessionRegistry`, and `ClientInfo`: the `DESCRIPTOR_DATA`
  equivalent, holding the inbound mailbox, the bounded outbound queue, the login
  state, the client's declared terminal, and the pulse-thread staging buffer.
- `LoginFlow`, `ILoginAuthenticator`, `LoginOptions`, `DevelopmentAuthenticator`,
  and `RejectingAuthenticator`: the `nanny` subset that reaches
  `CON_PLAYING` through a banner, a name prompt, and a masked password prompt,
  with a transient-character development authenticator standing in for Phase 6
  (`ROADMAP` milestone 3.2).
- `DescriptorRouter` and `ICommandExecutor` with a `PlaceholderCommandExecutor`:
  the seam Phase 4 replaces with the ordered command table.
- `RoomDescriber`: room name, description, and exit list for the login greeting
  and the `look` placeholder.
- `OutboundBuffer` and `PooledBufferWriter`: a multi-writer outbound queue with a
  1 MiB backlog cap that closes a slow consumer with 4002, and a pool-backed
  `IBufferWriter<byte>` for building payloads without allocating
  (`ROADMAP` milestone 3.3).
- `PromptWriter`: the `bust_a_prompt` and `write_to_buffer` port, covering the
  `comm` gating, the battle health meters, the compact newline, the prefix, the
  leading break, `\n\r` to `\r\n` normalization, and the rule that a prompt never
  ends with a newline.
- `RotMud.IO.Ansi` (`AnsiParser`, `AnsiPalette`, `AnsiColorState`,
  `AnsiChannelPalette`): the one-pass brace token transform to UTF-8 SGR for the
  base, bright, control, and 22 channel tables, with `{{`, unknown-token reset,
  colour-off passthrough, and per-channel overrides. Pulled forward from
  milestone 4.3 (`ROADMAP` milestone 3.5).
- `PulseLoopService`, `ServerOptions`, a `wwwroot` placeholder page, and
  `GET /healthz`: host wiring for the pulse loop, configuration binding,
  synchronous fail-fast area boot behind a `RotMud:AreasEnabled` switch, static
  files, and a health endpoint (`ROADMAP` milestone 3.4).
- `RotMudServerFactory` and `WebSocketTransportTests`: in-memory integration
  probes over `Microsoft.AspNetCore.Mvc.Testing` and `WebSocketClient` covering
  upgrade, password masking, `look`, one command per pulse, overlong lines,
  invalid UTF-8, malformed control JSON, the line cap, protocol version
  mismatch, and origin rejection (`ROADMAP` milestone 3.6).
- Unit suites for the new codecs: `AnsiParserTests`, `ControlMessageReaderTests`,
  `OutboundBufferTests`, `PromptWriterTests`, `SessionRegistryTests`,
  `ConnectionStateTests`, and `TextFrameLineReaderTests`.
- `Character` now carries `Comm`, `Prompt`, `Prefix`, `Experience`, and `Color`,
  mirroring `char_data` fields the prompt path needs.
- `Levels`: the `MAX_LEVEL`, `LEVEL_HERO`, and `LEVEL_IMMORTAL` constants from
  `merc.h`.
- `WorldAssembler` and `AreaCorpusLoader`: `area.lst` driven boot that builds a
  live world, resolves exits with the `fix_exits` rule, attaches resets whose
  rooms live in another file, and flags rooms with no usable exit as
  `ROOM_NO_MOB` (`ROADMAP` milestone 2.4).
- `LegacyObjectConverter`: port of `convert_objects` and `convert_object`,
  including the reset-program level derivation, shopkeeper item-type floors,
  and the weapon, armour, wand, and money value rewrites (`ROADMAP` milestone
  2.4).
- `MudWorld`: vnum indexes for rooms and prototypes, ordered area and entity
  lists, a bounded `ConcurrentQueue<Action>` drained each pulse, and the
  follower scan that replaces the missing `follower` pointer (`ROADMAP`
  milestone 2.4).
- `MudWorldLookupBenchmarks`: hit and miss costs for the room, mobile, and
  object indexes plus the area range scan.
- Runtime entity graph: `Character`, `Room`, `Exit`, `GameObject`, and `Area`
  hold the mutable cyclic links and leave the Phase 1 records as immutable
  prototypes, with `FromPrototype` factories for mobile and object instances
  (`ROADMAP` milestone 2.3).
- `PulseScheduler`, `PulseDue`, `PulsePhase`, and `PulseConstants`: the
  `update_handler` counters and the 12, 16, 24, 240, and 480 pulse periods from
  `merc.h` (`ROADMAP` milestone 2.5).
- `Vitals`: signed 16-bit hit, mana, and move pairs plus the stun round
  counter, with clamping helpers that match `UMIN(gain, max - current)`
  (`ROADMAP` milestone 2.2).
- `Currency`: three-tier platinum, gold, and silver purse with
  `TotalSilver`, `Normalize`, `Add`, `Subtract`, `TrySpend`, and the
  `get_carry_weight` contribution (`ROADMAP` milestone 2.1).
- `GameLoop`, `IPulseHandler`, `ConnectionChannel`, and `CommandInput`: the
  deterministic 250 ms pulse loop, the per-connection bounded mailbox that
  yields one command per pulse, and the `read_from_buffer` input rules
  (`ROADMAP` milestones 2.6 and 2.7).
- Tests for every Phase 2 milestone: `CurrencyTests`, `VitalsTests`,
  `PulseSchedulerTests`, `EntityGraphTests`, `MudWorldTests`,
  `LegacyObjectConverterTests`, `WorldAssemblerTests`, `ConnectionChannelTests`,
  `CommandInputTests`, and `GameLoopTests`.
- `AreaLookupsTests`: direct checks for the C lookup table order and the
  fallback values used for unknown names.
- `AreaLoaderFullCorpusTests`: loads every file in `ROT1_4Src/area/area.lst`
  in order, verifies all 62 files parse, recognizes the helper files, checks
  that each area file has rooms, and asserts aggregate counts are nonzero for
  mobiles, objects, rooms, resets, shops, and specials (`ROADMAP` milestone
  1.7).
- `AreaFlavor`, `AreaFile.Flavor`, and `Rom24Normalizer`: legacy ROM 2.4
  areas are detected from the `#AREA` format string, sanctuary moves to
  `shielded_by`, and unused `affected_by` bits are cleared (`ROADMAP`
  milestone 1.6).
- `Rom24NormalizerTests`: flavor detection, sanctuary and gap-bit
  normalization, ROT pass-through, and loader integration.
- `src/RotMud.IO/Area/` area ingestion: `AreaLoader` dispatches every ROT 1.4
  section, `AreaFile` carries the parsed result, and `AreaLookups` ports the
  word-to-number tables from `const.c`, `tables.c`, `clans.c`, and
  `handler.c` (`ROADMAP` milestone 1.5).
- `AreaLoaderTests`: corpus checks for `limbo.are`, `shire.are`, and
  `chapel.are`, plus synthetic legacy headers, `#MOBOLD`/`#OBJOLD` records,
  reset ordering, door resets, and MobProg bindings.
- `AreaSpanLexer.PushBack` and `ReadLineSpan` for one-character lookahead and
  line-oriented sections.
- `global.json` pinning SDK `10.0.302` with `rollForward: latestFeature`.
- `benchmarks/RotMud.Benchmarks`, a BenchmarkDotNet 0.15.8 harness registered in
  `RotMud.slnx`, with `WordScanBenchmarks` (`AreaSpanLexer.ReadWordSpan` against
  `string.Split`) and `TildeStringBenchmarks` (multi-line `ReadTildeString`).
- `src/RotMud.IO/Lexing/AreaSpanLexer.cs` and `AreaFormatException`: a
  zero-allocation span cursor mirroring `fread_letter`, `fread_number`,
  `fread_flag`, `fread_word`, `fread_string`, and `fread_to_eol`, reporting line
  and column on malformed input (`ROADMAP` milestone 1.1).
- `AreaSpanLexerTests`: behavior tests for CRLF rewriting, quoted words, `|`
  chains, two's complement flag negation, and allocation assertions.
- `src/RotMud.Core/Dice/DiceRoll.cs` and `DiceRollParser`: an immutable
  `NdS+B` expression with `Minimum`, `Maximum`, and `Roll`, plus a
  zero-allocation span parser. Degenerate `dice( n, 0 )` and `dice( n, 1 )`
  cases match `db.c`, and gameplay rolls use `Random.Shared` (`ROADMAP`
  milestone 1.2).
- `DiceRollParserTests` and `DiceRollRollTests`: notation parsing, malformed
  input, `Int32` bounds, allocation assertions, and seeded roll invariants.
- `DiceRollBenchmarks`: notation parsing and light and heavy rolls, with the
  parse path reporting 0 B allocated.
- `src/RotMud.Core/Flags/`: fifteen `[Flags] enum : ulong` vectors covering
  mobile and player act bits, affects, shields, wear, rooms, object extras,
  offenses, immunities, resistances, vulnerabilities, forms, parts,
  communication, and wiznet. Each vector has a `None` member and explicit bit
  values from `merc.h` (`ROADMAP` milestone 1.3).
- `FlagParser`: zero-allocation parsing of `A` to `z` letter tokens, decimal
  digits, `|` chains, and `-` negation with `fread_flag` semantics.
- `FlagParserTests` and `FlagVectorTests`: parsing behavior, allocation
  assertions, single-bit structural checks, letter round trips, and spot checks
  against the C header.
- `src/RotMud.Core/Domain/`: area prototype records for headers, mobiles,
  objects, rooms, doors, resets, shops, MobProgs, extra descriptions, and
  affects. They mirror the `merc.h` field layout and reuse `DiceRoll` and the
  flag vectors (`ROADMAP` milestone 1.4).
- `ExitFlags`, plus `MobProgTrigger`, `MobProgBinding`, and `AffectWhere` for
  door state, MobProg triggers, resolved program bindings, and affect targets.
- `AreaRecordTests`: fixed slot counts, loader defaults, and trigger and affect
  discriminants.
- VS Code task set in `.vscode/tasks.json`: `rotmud: build`, `rotmud: test`,
  `rotmud: verify`, `rotmud: run`, `rotmud: benchmark`, and
  `rotmud: benchmark (smoke)` (a single dry job).
- `.vscode/launch.json` with a `RotMud: Server (open browser)` configuration that
  opens the app URL once Kestrel reports it is listening.
- Reference documentation under `docs/`:
  - `docs/architecture/overview.md`: transport, pulse loop, and threading model.
  - `docs/formats/area-file-spec.md`: `.are` grammar and ROM 2.4 normalization.
  - `docs/formats/bitvectors-and-flags.md`: letter tokens to 64-bit masks.
  - `docs/scripting/mobprogs-and-roslyn.md`: MobProg grammar and CIL pipeline.
  - `docs/scripting/repl-guide.md`: admin REPL operator guide.
  - `docs/persistence/schema.md`: SQLite WAL, JSON document, migration, Argon2id.
  - `docs/protocol/websocket.md`: framing, control messages, login states,
    password masking, heartbeat, and close codes.
  - `docs/systems/engine-mechanics.md`: vitals, stun, combat, regeneration,
    currency, entity graph, and area resets.
  - `docs/reference/commands.md`: command table order, prefix matching, and
    position, level, and tier gating.
  - `docs/reference/ansi-and-prompt.md`: brace tokens, SGR mappings, channel
    overrides, and prompt tokens.
  - `docs/architecture/security.md`: authentication, authorization, transport,
    input handling, audit, and a feature security checklist.
  - `docs/operations/runbook.md`: build, ports, configuration, startup,
    shutdown, health checks, backup and restore, and incident procedures.
  - `docs/development/testing.md`: test layers, determinism, corpus tests,
    security tests, and benchmark methodology.
  - `docs/client/web-terminal.md`: xterm.js rendering, input, masking, resize,
    reconnect, and close-code handling.
  - `docs/scripting/olc.md`: area, room, object, mobile, and program editors,
    builder gating, save validation, and reload.
  - `docs/systems/progression.md`: class and race tables, experience cost,
    level gain, and skill storage.
  - `docs/GLOSSARY.md`: shared project vocabulary.

### Changed

- Documentation now matches the implemented input path: the protocol, security,
  client, and command references use the 254-character line cap, say the server
  rejects an overlong line instead of truncating it, and describe the blank-line
  and `!` repeat rules. The architecture overview gained a boot sequence section,
  and the testing reference and README status were refreshed.
- `Character.FromPrototype` copies the mobile fields that `create_mobile` copies:
  damage dice, damage roll from the damage bonus, armour slots, offense,
  immunity, resistance, and vulnerability flags, form, parts, size, material,
  group, and default position. A prototype damage type of 0 now rolls slash,
  pound, or pierce, and sex 3 rolls a fixed sex.
- `Character.StartFighting` refuses a second opponent, takes the fighting
  position, and clears stun; `StopFighting` restores the default position. New
  `Positions` constants cover the `POS_*` table.
- Corrected the pulse constants to match `merc.h`: `PULSE_TICK` is 240 pulses
  (60 s), not 120, and `PULSE_AREA` is 480 while `PULSE_MUSIC` is 24. The
  ROADMAP milestone and the Server instruction file were corrected with it.
- Moved the currency type into the `RotMud.Core.Money` namespace. A
  `RotMud.Core.Currency` namespace would shadow the `Currency` type name inside
  every `RotMud.Core` file.
- `Vitals` stores signed `short` values, matching `sh_int` on the Linux build,
  so hit points can go negative before `update_pos` resolves the strike.
- `LegacyObjectConverter` resets the current mobile per room instead of
  carrying it across rooms as the C function does. Documented as a deliberate
  divergence.
- The test project now references `RotMud.Server` so the pulse loop and mailbox
  can be tested through `Step()` instead of a wall clock.
- `AreaSpanLexer.ReadNumber` and `ReadFlag` use bounded loops for `|`
  chains instead of recursion, so malformed long chains cannot grow the stack.
- `RotMud.IO` grants `InternalsVisibleTo` to `RotMud.Tests` so the area lookup
  tables can be asserted directly.
- Clarified that legacy `#OBJOLD` loading stops at the pre-conversion record.
  `convert_objects` level derivation and `convert_object` rewrites are tracked
  with Phase 2.4 world assembly.
- Legacy `#AREA` headers retain the format string long enough to distinguish
  ROM 2.4 from ROT 1.4. The detected flavor is stored on `AreaFile.Flavor`.
- ROM 2.4 normalization leaves stun to the runtime character: area records
  carry no stun column, and `Vitals.Stun` starts at 0 in Phase 2.2.
- MobProg bindings are stored in execution order, so the last `M` block in a
  mobile record runs first, matching the C prepend in `db2.c`.
- The area loader normalizes legacy `#AREA`, `#MOBOLD`, and `#OBJOLD` records
  at load time, including AC interpolation, wealth division, the two-handed
  weapon bit, slot translation, and lower/upper casing of old descriptions.
- Documented `ExitFlags` (doors) and the `MobProgTrigger` mapping in the flag
  reference, and renumbered the following sections.
- Reworked `FlagParser` pipe handling into a bounded loop that tracks the
  running sign, so long chains cannot exhaust the stack. Parsing results are
  unchanged.
- `AreaSpanLexer.ReadFlag` now uses the shared `FlagParser.LetterBit` mapping
  instead of a private copy.
- Simplified `DiceRoll` and `DiceRollParser`: one shared maximum formula, a
  switch expression for the degenerate roll cases, a single invariant format
  string for `ToString`, and a single bonus-parsing path. Parsing and rolling
  behavior is unchanged; only the `FormatException` message text differs.
- Reworked `WordScanBenchmarks` to compare `AreaSpanLexer.ReadWordSpan` against
  `string.Split`, and added `TildeStringBenchmarks` for the multi-line
  `ReadTildeString` path.
- Polished the `docs/` reference set: consistent status labels, mobile and
  MobProg terminology, related-document sections, a status legend, reading
  paths, and a C source map in `docs/README.md`.
- Expanded the flag reference with extra, offense, immunity, resistance,
  vulnerability, form, part, communication, and wiznet vectors.

### Removed

- Removed the Phase 0 `UnitTest1` placeholder test.

### Fixed

- The descriptor is now disposed on the pulse thread after the connection is
  removed, not on the socket thread, so a flush or dispatch can no longer observe
  a staging buffer that was already returned to the pool. `RequestClose` is a
  no-op after disposal and `Lifetime` returns a token captured at construction.
- A disconnected player is detached from the room and from
  `MudWorld.Characters`, and a character produced by an authentication that
  finishes after the connection ended is dropped instead of left orphaned.
- `OutboundBuffer.Dispose` drains queued payloads back to `ArrayPool`, so a
  slow-consumer close no longer strands rented buffers.
- The password buffer is cleared and returned when the authenticator throws, not
  only on the success path.
- Each receive fragment is capped at the remaining bytes of the 8 KiB frame
  limit, so an oversized frame closes with 1008 instead of overflowing the decode
  buffer.
- A full inbound mailbox now closes the connection with 1008 rather than
  silently dropping input, and the 45-repeat cutoff announces
  `*** I WARNED YOU!!! ***` before `quit`, matching `read_from_buffer`.
- Transport notices get a leading line break so they do not overwrite the prompt
  that is already on screen.
- A name longer than 12 characters is rejected with `Illegal name, try another.`
  instead of being silently truncated, and the first letter is capitalised the
  way `nanny` does.
- `AllowedOrigins` binds the documented `RotMud:Web:AllowedOrigins` key; the
  earlier flat key was never read.
- The default prompt is `<%hhp %mm %vmv> `, not a `sprintf` format string, so
  token expansion produces `<100hp 100m 100mv> ` and the prefix appears once.
- `PromptWriter` terminates every line of game text, so `Welcome, X.` and the
  room name no longer run together in the same frame.
- `docs/architecture/overview.md` describes drop-and-count backpressure for a
  full inbound queue, which is what `ConnectionChannel.TryWrite` does.
- `docs/reference/ansi-and-prompt.md` records that `%s` in the default prompt
  literal is `ch->prefix`; silver is `%s` only in a player-configured prompt.
- `.github/copilot-instructions.md` records `PULSE_TICK = 240`, matching
  `merc.h`, the server instructions, and `PulseConstants`.
- Legacy weapon conversion clamps the dice count to at least one; the C
  version divides by zero when a deeply negative level yields no dice.
- `AreaLoader` keeps resets that target rooms in another area file on
  `AreaFile.OrphanResets` and `AreaFile.OrphanDoorResets` instead of dropping
  them; the world assembler joins them once every room exists.
- The legacy object converter reads the container's already-updated level for
  `P` resets and applies shop floors as a `UMAX` floor rather than an `UMIN`
  clamp.
- Door resets (`D`) now reject door numbers outside the six standard
  directions, matching the `MAX_DIR - 1` bound in `load_resets`.
- Door resets (`D`) now only change the door state; they are no longer added
  to the room reset list, matching `load_resets`.
- `AreaSpanLexer.ReadLineSpan` consumes the first character before slicing,
  so a pushed-back character and blank-line skipping no longer truncate the
  line.
- Corrected the `ShopData` profit comments: `profit_buy` applies when a player
  buys from the shop and `profit_sell` when a player sells to it, matching
  `get_cost`.
- Corrected the flag reference: negation sign-extends, so a 64-bit `-AB` is
  `0UL - 3UL`, not `~3UL`, and `|` chains add rather than OR (`A|A` is 2).
- `AreaSpanLexer.ReadNumber` applies the sign to the leading term before adding
  `|` chained values, matching `fread_number` in `db.c` (`-1|2` is `1`).
- Corrected MobProg documentation against `mob_prog.c`: `mobexists` and
  `objexists` match names only, `exists` and `class` are accepted keywords that
  are not implemented, `$r`/`$R` pick player characters, and `grpsize` counts
  visible group members excluding the subject.
- Documented `#SOCIALS` records, `#SPECIALS` comments, the `#HELPS` terminator,
  and the `fix_exits` `ROOM_NO_MOB` fixup.
- Clarified the damage clamp conditions in the engine mechanics reference.

## [0.1.0] - 2026-10-24

### Added

- Solution scaffold (`RotMud.slnx`) with six projects targeting .NET 10:
  `RotMud.Core`, `RotMud.IO`, `RotMud.Commands`, `RotMud.Scripting`,
  `RotMud.Server`, and `RotMud.Tests`.
- xUnit test project with an initial placeholder test.
- Roslyn packages (`Microsoft.CodeAnalysis.CSharp` and
  `Microsoft.CodeAnalysis.CSharp.Scripting` 5.9.0) referenced by
  `RotMud.Scripting`.
- `Directory.Build.props` with common build properties and version 0.1.0.
- MIT `LICENSE` (Copyright 2026 Justin Greisiger Frost).
- `README.md` with a project overview, document links, design principles, and
  build commands.
- `.gitignore` covering build output, IDE state, test results, SQLite files,
  and ROT runtime directories.
- `CONTRIBUTING.md` documenting the engineering invariants and Git conventions.
- `ROADMAP.md` implementation plan and living changelog tracker.
- Path-scoped Copilot instruction files under `.github/instructions/` for Core,
  IO, Commands, Scripting, Server, Tests, and docs.

### Changed

- Updated `.github/copilot-instructions.md` with a living-documentation
  maintenance directive for `ROADMAP.md` and `CHANGELOG.md`.
- Corrected the ROT 1.4 invariants in `.github/copilot-instructions.md` to
  match `ROT1_4Src/` (3 vitals plus a Stun counter, 3-tier currency, `SHD_*`
  shield bits, corrected ANSI tokens, and legacy `AFF_SANCTUARY` at `1 << 7`).
- Updated the `.github/copilot-instructions.md` title and introduction to
  reference .NET 10 instead of .NET 8/9.
- Added a Source Fidelity Contract to `.github/copilot-instructions.md` and
  corrected the prefix-match direction, `eval` level gate, dice notation, and
  C source path.
- Folded the remaining ROT 1.4 fidelity details into
  `.github/copilot-instructions.md` (area record details, vitals/currency/stun
  tick rules, prompt and ANSI extras).

### Notes

- This is an initial scaffold only. No engine subsystems are implemented yet.
