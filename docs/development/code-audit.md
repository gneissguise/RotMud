# Code audit, 2026-11-04

**Status:** Reference. Dated audit snapshot of the C# port: defects, concurrency hazards, coupling, and allocation findings, each checked by reading the cited line against the build of 2026-11-04.

This page is a snapshot, not a living contract. The fix work it justifies is planned in
`ROADMAP.md` under Phase 9. When a finding is closed, the milestone that owns it is ticked there and
the changelog records the change; this page stays as the dated evidence. The severity rubric and the
wave split are the plan's; the Location and Test columns are what a later reader checks before
trusting the row.

## Scope and method

Five passes, all read-only:

1. Baseline: build, full suite, formatter check, package vulnerability scan, benchmark smoke.
2. Mechanical sweep: grep inventory for async, blocking, catch-all, parsing, randomness, clock,
   console, static state, allocation, and null-forgiving patterns across `src/`.
3. Per-project reads, breadth first: Server, Core, IO, Commands, Scripting, Tests.
4. Confirmation: each candidate was re-read at the cited line, and where ROT 1.4 could explain
   the shape, checked against `rot14-src/`. Candidates that turned out safe moved to
   "Checked and safe" instead of the tables.
5. Triage: severity, fix shape, mechanical versus design, and existing test coverage.

Production code was not modified. `git status --porcelain src tests` was empty at the end of the
pass.

## Baseline

| Check | Result |
| --- | --- |
| `dotnet build RotMud.slnx --nologo` | Succeeded, 0 warnings, 0 errors |
| `dotnet test tests/RotMud.Tests/RotMud.Tests.csproj --no-build` | 4014 passed, 0 failed |
| `dotnet format RotMud.slnx --verify-no-changes --no-restore` | Failed on pre-existing whitespace: `src/RotMud.Server/Migrations/MigrateVerbs.cs` 114-122, `src/RotMud.Server/Repl/ReplServer.cs` 203, `tests/RotMud.Tests/CharacterSaveDataTests.cs` 487, `tests/RotMud.Tests/RoomEditorTests.cs` 901 |
| `dotnet list RotMud.slnx package --vulnerable --include-transitive` | No vulnerable packages in any project |
| `dotnet run -c Release --project benchmarks/RotMud.Benchmarks -- --job dry` | 26 benchmarks ran, dry job, 2m41s total |

The formatter failures and the four Markdownlint rule families already present across
`CHANGELOG.md`, `ROADMAP.md`, and the `docs/` tree are baseline defects. They are not part of this
audit and are not fixed by it.

## Severity rubric

| Band | Meaning |
| --- | --- |
| S1 | Memory or pool corruption, credential exposure, save loss or corruption, remote crash or denial of service, world halt reachable from ordinary play |
| S2 | Wrong persistent or gameplay state, nondeterminism, unbounded growth, stall reachable by one actor, duplicate or ghost state |
| S3 | Hot-path allocation, duplicated rule at risk of drift, unsafe cast or index not reachable today, missing cancellation, untrusted-input overflow |
| S4 | Dead state, magic number, long method, missing test seam, stale remark |

Fix shape is `mechanical` when the change is local and covered or coverable by one test, and
`design` when it needs a decision recorded in the changelog first.

## Server findings

| ID | Sev | Location | Class | Symptom | Fix shape | Test |
| --- | --- | --- | --- | --- | --- | --- |
| SRV-01 | S1 | `src/RotMud.Server/Net/LoginFlow.Creation.cs:88-106` and `:138-160` | bug, pool | `catch (OperationCanceledException)` calls `ClearAndReturn(buffer, length)` and the `finally` block calls it again, so one rented `char[]` is returned to `ArrayPool<char>.Shared` twice. A second renter can receive the same array while the first path still believes it owns it. Both `HashNewPasswordAsync` and `VerifyNewPasswordAsync` have the shape. | mechanical: drop the `return` inside the catch and keep the `finally`, which is the pattern `LoginFlow.HandleName` already uses | none |
| SRV-02 | S2 | `src/RotMud.Server/Loop/GameLoop.cs:113-160`, `src/RotMud.Core/Domain/MudWorld.cs:629-641`, `src/RotMud.Commands/MobProg/Triggers.cs:352-374` | async, crash | `DrainActions` runs each queued delegate bare, `Step` runs each pulse handler bare, and `Triggers.Run` calls the compiled MobProg delegate bare. Dispatch and flush are wrapped and reported; these three are not. One throw from a MobProg, a queued login continuation, or a teardown action escapes `Step`, is not `OperationCanceledException`, and faults the hosted service, which stops the host. | mechanical: wrap each of the three with the `_reportError` pattern already used in `Step` | `GameLoopTests.Step_ContinuesAfterADispatchThrows` covers dispatch only |
| SRV-03 | S2 | `src/RotMud.Server/Net/LoginFlow.Play.cs:150-170` | bug, data loss | `TakeOver` removes the displaced character with `LeaveRoom` and `RemoveCharacter` only. It never calls `CharacterSaver.Save`, and it clears `existing.Character`, so the displaced session's own teardown cannot save either. Everything since the last autosave is lost. It also never calls `ReleaseCarried`, so every carried `GameObject` stays in `MudWorld.GameObjects`, once per reconnect. | mechanical: call `saver.Save` and the endpoint's release helper before clearing the reference; move the helper somewhere both paths can call | `LoginTakeoverTests` asserts the character leaves the world, not the save or the object list |
| SRV-04 | S2 | `src/RotMud.Server/Net/RotMudWebSocketEndpoint.cs:136-166`, `src/RotMud.Server/Net/OutboundBuffer.cs:59-66`, `:143-156` | race, lifecycle | The teardown action, which calls `session.Dispose`, is enqueued before `DrainSendAsync` awaits the send loop. `OutboundBuffer` is a `SingleReader = true` channel and `Dispose` drains it with `Reader.TryRead`, so the pulse thread can read the same channel the send loop is reading, and chunks can be returned to `ArrayPool` while still in flight. | design: either await the send loop before enqueueing teardown, or make the buffer's completion drain single-owner | `OutboundBufferTests` is single-threaded |
| SRV-05 | S2 | `src/RotMud.Server/Net/LoginFlow.Creation.cs:454-465`, `src/RotMud.Server/Net/CharacterRegistrar.cs:63-83`, `src/RotMud.Server/Persistence/CharacterRepository.cs:106-136` | async, stall | `FinishCreation` runs on the pulse thread and calls `RegisterAsync`. The async method runs synchronously to the first incomplete await, and `Microsoft.Data.Sqlite` completes its async API synchronously, which `PasswordFlow.cs:191-193` states as the reason it wraps its own calls in `Task.Run`. Registration does not, so the connection open, the INSERT, and the WAL commit can run inside the pulse step. | mechanical: wrap the registrar call in `Task.Run`, matching the password paths | none |
| SRV-06 | S3 | `src/RotMud.Server/Net/SessionDirectory.cs:107`, `src/RotMud.Server/Net/SessionRegistry.cs:104-112` | leak | `victim.SnoopBy = reader` is cleared only by the `snoop` verb's `ClearSnoops`. Teardown calls `UnbindCharacter`, which drops the character index and nothing else, so every former victim holds a disposed `DescriptorData` and its character graph for the life of the process. | mechanical: clear back-pointers in teardown, as `close_socket` does | none |
| SRV-07 | S3 | `src/RotMud.Server/Security/Argon2idPasswordHasher.cs:94`, `:205-228`, `src/RotMud.Server/Net/LoginFlow.Creation.cs:89`, `:145` | DoS | `Verify` reads memory, iteration, and parallelism from the stored PHC string and validates only `> 0`, so a corrupt or edited row can ask for gigabytes. Separately, every login and password attempt spawns an ungated `Task.Run` at 64 MiB, and the new-password state has no busy guard, so N connections mean N x 64 MiB. | design: clamp parsed parameters to the documented floor and a ceiling; add a shared `SemaphoreSlim` around hashing | none |
| SRV-08 | S3 | `src/RotMud.Server/Repl/DevelopmentAdmin.cs:71-97` | bug, state leak | The single dev-session flag is cleared only when `OpenAsync` returns null. A cancellation at the login prompt or at shutdown throws out of `await completion.Task`, so `_open` stays 1 and `admin` answers refused until restart. | mechanical: `try`/`finally` around the wait, clearing the flag unless a character was returned | `ReplLoginTests` covers refusal and release, not cancellation |
| SRV-09 | S3 | `src/RotMud.Server/Net/CharacterArchive.cs:45-59` | async | `_ = Task.Run` has no stored task and catches only `SqliteException`. A `JsonException`, `OperationCanceledException`, or `ObjectDisposedException` leaves the task faulted and unobserved, `reply` never runs, and the verb that asked never finishes. The reply is also enqueued even after the requesting session closed. | mechanical: catch `Exception`, log, always enqueue the reply, and honor the session's closed state | none |
| SRV-10 | S3 | `src/RotMud.Server/Repl/ReplServer.cs:124-170`, `:196-203`, `:218` | race, lifecycle | `AcceptAsync` can register a session after the shutdown snapshot, so it is never awaited. `Ignore` gives up after five seconds, then `DisposeAsync` disposes `_stopping` while `AcceptTcpClientAsync` and session token sources still hold it, so a background task can throw `ObjectDisposedException` into a continuation that neither observes nor logs it. `_sessions.Count > MaxSessions` is check-then-act. | design: close the listener before snapshotting, keep the CTS alive until tasks complete, and count sessions inside the accept loop | `StoppingTheServerClosesAnOpenSession` covers the happy path only |
| SRV-11 | S3 | `src/RotMud.Server/Repl/ReplLogin.cs:200`, `:233`, `src/RotMud.Server/Net/SessionRegistry.cs:134-150`, `src/RotMud.Server/Program.cs:249-261` | race, read | REPL threads read `DescriptorData.Character`, `Character.InRoom`, and `TrustResolver` while the pulse thread mutates them, and `/healthz` reads `MudWorld.Areas.Count`, `Rooms.Count`, and `Characters.Count` from a request thread. Reference reads cannot tear, but a stale character, a rank from a half-applied `set`, or an admission for a body that just left are reachable, and any future enumeration there would throw. | design: snapshot the three counts on the pulse loop; route REPL admission through a queued action | none |
| SRV-12 | S3 | `src/RotMud.Server/Loop/GameLoop.cs:168-207`, `src/RotMud.Server/Program.cs:152`, `:197` | race, lifecycle | The shutdown drain is one shot, and session teardown is posted from transport threads that may enqueue after it. `SessionShutdownService` is registered before `PulseLoopService`, so hosted services stop in reverse order and the loop drains and exits before sockets are asked to close. A socket that closes in the last few milliseconds is never torn down: no farewell save, character still in the world, `session.Dispose` never called. | design: stop the transport before the loop, or have the drain wait for a bounded quiescence | none |
| SRV-13 | S4 | `src/RotMud.Server/Logging/FileLogWriter.cs:80`, `src/RotMud.Server/Net/RotMudWebSocketEndpoint.cs:236-250` | async | `Dispose` blocks up to five seconds on its own loop during host shutdown. After the two second send drain times out, the code awaits the send task with no bound and closes with `CancellationToken.None`, so a peer that stops reading can pin graceful shutdown to the host timeout. | mechanical: bound the second wait and pass a shutdown token to the close | drains tested, timeout paths not |
| SRV-14 | S4 | `src/RotMud.Server/Persistence/BanStore.cs:86-102` | race | `With` then `_current = next` then enqueue is a non-atomic read-modify-write. Safe only because every caller is currently on the pulse thread; nothing enforces that. | mechanical: document the thread rule, or use a CAS loop | `BanTests` is sequential |
| SRV-15 | S4 | `src/RotMud.Server/Net/SessionHeartbeatHandler.cs:70-76` | smell | `WriteControl` commits staged text first, so a 30 second ping can split one pulse's game text from its prompt into two frames. Ordering is preserved, so the effect is cosmetic. `DescriptorData.Client` is written by the transport and read by nobody. | mechanical: commit after the control frame, or drop the commit; delete or document `Client` | none |

## Core findings

| ID | Sev | Location | Class | Symptom | Fix shape | Test |
| --- | --- | --- | --- | --- | --- | --- |
| CORE-01 | S2 | `src/RotMud.Core/Serialization/CharacterSaveData.cs:519-521` | race, data | `Learned`, `KnownGroups`, and `NoteReadStamps` are assigned into the DTO by reference. `CharacterSaver` serialises that document on a worker thread while the pulse thread keeps mutating the same arrays through `SetLearned`, `GainKnownGroup`, and `MarkNoteRead`. A save can capture a half-applied skill gain. | mechanical: copy the arrays with `[.. value]`, as `Conditions` already does on the line above | `CharacterSaveDataTests` covers shape, not concurrency |
| CORE-02 | S3 | `src/RotMud.Core/Progression/Experience.cs:95-104` | overflow, hang | `CostAt` loops `while (points > 9)` doubling `increment`. `points` comes from the persisted creation points with no bound, so a corrupt or edited value means tens of millions of iterations and an `increment` that has already wrapped negative. | mechanical: bound `points` to the documented maximum at the load boundary and use `checked` or `long` | `ExperienceTests` covers normal ladders only |
| CORE-03 | S3 | `src/RotMud.Core/Domain/GameObject.cs:276-320`, `:363-390` | recursion | `AddContent` has no ancestor test, and `TotalWeight`, `TrueWeight`, `TotalNumber`, and the extractor recurse through `Contains` with no visited set. A container inside its own descendant makes the recursion unbounded, which in .NET is a process-killing `StackOverflowException`. `PutCommand` refuses only the same object, which is the same guard the C source has, so a cycle needs a builder reset or a script to exist. | mechanical: refuse an ancestor in `AddContent`, which is cheaper than guarding four readers | `EntityGraphTests` covers containers, not cycles |
| CORE-04 | S3 | `src/RotMud.Core/Resets/AreaReset.cs:390-400` | perf | `FindObjectOfType` scans every live `GameObject` in the world for each `P` reset, on the tick path. The cost is resets times live objects per repopulating area. | mechanical: index live objects by vnum in `MudWorld`, or walk the room and its contents only | `AreaResetTests` covers behaviour, not cost |
| CORE-05 | S3 | `src/RotMud.Core/Resets/AreaReset.cs:47`, `src/RotMud.IO/Area/LegacyObjectConverter.cs:103`, `:145` | perf, hang | Reset and conversion walk `MinVnum` to `MaxVnum` from the file header, probing a dictionary per number. A corrupt or hostile header (`VNUMs 0 2000000000`) turns boot into a billion-iteration loop. | mechanical: iterate the area's own rooms and objects; also validate the declared range at load | full-corpus tests cover the shipped files only |
| CORE-06 | S4 | `src/RotMud.Core/Domain/Character.cs:322-350` | perf | `GetCurrentStat` recomputes the ceiling on every call: race lookup, a human name comparison, and the class prime table. It is reached several times per swing through `HitRoll`, `DamRoll`, and `ArmorRating`. | design: cache the ceiling per character and invalidate on race, class, or level change | `CharacterStatsTests` covers values |
| CORE-07 | S4 | `src/RotMud.Core/Affects/AffectEngine.cs:49`, `:97` | perf | `Insert(0, ...)` on add and `List.Remove` (reference scan) on remove, so a heavily buffed character's tick expiry is quadratic in affect count. The source prepends too, so only the removal cost is the port's own. | design: keep the prepend for output order, remove by index found during the aging walk | `AffectPulseTests` covers behaviour |
| CORE-08 | S4 | `src/RotMud.Core/Ansi/AnsiChannelPalette.cs:75` | smell | `Count = 22` is hand-maintained against the `AnsiChannel` enum. Adding a channel silently makes the fixed array one short, which fails at runtime rather than at compile time. | mechanical: derive the count from `Enum.GetValues<AnsiChannel>().Length` once in a static field | `ColourCommandTests` covers current channels |
| CORE-09 | S4 | `src/RotMud.Core/Domain/BanList.cs:139`, `:162` | perf, rule | `Find` uses LINQ `FirstOrDefault` with a closure, and `Matches` allocates a lowercased copy of the host per connection. Both are on the login path and both break the no-LINQ and no-per-connection-allocation rule. | mechanical: a `for` loop and a stack-based `SearchValues` check | `BanTests` |

## IO findings

| ID | Sev | Location | Class | Symptom | Fix shape | Test |
| --- | --- | --- | --- | --- | --- | --- |
| IO-01 | S3 | `src/RotMud.IO/Area/AreaWriter.cs:315` | bug, data | A weapon's `value[4]` is written as `Flags((ulong)(uint)value[4])`. A slot holding -1, which the method remark says round-trips as `-1`, widens to `0xFFFFFFFF` and is written as 32 flag letters, corrupting the object line on save. | mechanical: write the signed number through `AppendNumber` when it is negative | `AreaWriterTests` round-trips the shipped corpus only |
| IO-02 | S3 | `src/RotMud.IO/Area/AreaLoader.cs:604-615` | overflow, throw | `level * level * 27 / 40` and `level * (8 + level) * 9 / 10` overflow for a large level, and `new DiceRoll(number, type, bonus)` throws `ArgumentOutOfRangeException` rather than `AreaFormatException`, so a malformed file surfaces as an unhandled exception at boot. | mechanical: bound the level with the other header validation and translate the throw | corpus tests only |
| IO-03 | S4 | `src/RotMud.IO/Lexing/AreaSpanLexer.cs:276-292` | bug, latent | `ReadWordSpan` computes `start = _pos - 1`, assuming the first character came from the source. When it came from the pushback cell, `NextChar` did not advance `_pos`, so the span starts one character early and includes the whitespace terminator. No shipped call site reaches the state, which is why the corpus tests pass. | mechanical: have `NextChar` report whether it used pushback, or read the first character explicitly | full-corpus tests confirm the shipped files are unaffected |
| IO-04 | S4 | `src/RotMud.IO/Area/AreaLoader.cs:615` | determinism | The fallback attack type for an old-format mobile is chosen with `Random.Shared` during load, so boot is not reproducible and a test cannot pin the value without owning the process. Every other dice roll at load already takes a seeded generator or a prototype value. | mechanical: thread a generator into the loader, or derive the type from the record | none |
| IO-05 | S4 | `src/RotMud.IO/Area/AreaLoader.cs:73-86` | coupling | Private copies of the item-type and position codes duplicate `AreaLookups` and `Positions`, one file apart, and the two copies disagree on which constants they include. | mechanical: delete the private copies and use the shared tables | compiler catches the change |

`IO-03` does not reproduce. `ReadWordSpan` assumes its first character sits at `_pos - 1`, and that
holds on the pushback path too: every `PushBack` call site passes a character `NextChar` has just
returned, and a return from the source has already advanced `_pos` past it. The pushback cell
changes nothing about the cursor, so the span cannot start early. `ReadWordSpan_ResumesAtThe
CharacterItPushedBack` in `AreaSpanLexerTests` pins it with a number followed by a `#` terminator
that the number reader pushes back.

## Command findings

| ID | Sev | Location | Class | Symptom | Fix shape | Test |
| --- | --- | --- | --- | --- | --- | --- |
| CMD-01 | S3 | `src/RotMud.Commands/Verbs/GetCommand.cs:271` | coupling, bug | A `forced` piece is equipped by passing `item.Keywords` back through `WearCommand.Execute`, which re-parses a keyword list as a command line. The direct entry point `WearCommand.Wear(context, item)` exists and is what MobProgs and casting already call. A forced piece whose first keyword is not its own name can fail to equip. | mechanical: call `WearCommand.Wear(context, item)` | `Get_OfAForcedWeapon_WieldsIt` covers the happy name |
| CMD-02 | S3 | `src/RotMud.Commands/Lookup/ArgumentReader.cs:118-126`, `src/RotMud.Commands/Commerce/ShopCommands.cs:203-209` | overflow | `ParseLeadingNumber` accumulates unchecked, and `Buy` multiplies that count by `TotalNumber` and `TotalWeight` in `int`. .NET wraps instead of returning undefined, so a wrapped negative count passes the capacity gate and the purchase loop. | mechanical: accumulate in `long`, clamp, and use `checked` in the two multiplications | none |
| CMD-03 | S3 | `src/RotMud.Commands/MobCmds/MobProgRuntime.cs:583`, `src/RotMud.Commands/Verbs/StealthCommands.cs:279-280` | overflow | Both narrow `long` currency to `int`. A character or victim above roughly 21.4 million silver wraps negative, which flips a `money` test and can make `steal` refund the thief. The ROT money formula itself is faithful; the narrowing is not. | mechanical: compare and compute in `long`, clamp before casting | none |
| CMD-04 | S4 | `src/RotMud.Commands/Verbs/AdvanceCommand.cs:92`, `:127` | determinism | `LevelUp.Apply` is called with `Random.Shared` while every other path threads `context.Generator`, so a seeded context cannot make advancement deterministic in a test. | mechanical: pass `context.Generator` | `LevelUpsTests` covers values |
| CMD-05 | S4 | `src/RotMud.Commands/MobCmds/MobTriggerGuard.cs:26` | test flake, design | The `MOBtrigger` switch is a process-wide static, faithful to the C global, but the two test classes that set it run in parallel by default, and two `MudWorld` instances in one process would share it. | design: `[ThreadStatic]` or a world-scoped value, with the fidelity note updated | `MobProgTriggerTests`, `MobStatementTests` |
| CMD-06 | S4 | `src/RotMud.Commands/MobCmds/MobStatements.cs` 28 sites | coupling | Twenty-eight statements open with `_ = runtime;`, so the parameter is dead there and the signature carries a dependency the file mostly does not use. | mechanical: split the statements that need the runtime from those that do not, or drop the parameter | compiler catches |
| CMD-07 | S4 | `src/RotMud.Commands/Interp/Interpreter.cs:186` | dead branch | The `Handler is null` branch answers "That command is not available yet.", but `CommandTable` has no null handler, so the branch cannot run and the remark and roadmap text still describe unbound rows. | mechanical: delete the branch and correct the remark, or add a test that asserts no null rows | `CommandTableOrderingTests` |
| CMD-08 | S4 | `GetCommand.cs:219-225`, `GiveCommand.cs:242-248`, `CastCommand.cs:412-418`, `ShopCommands.cs:203-209`, `StealthCommands.cs:345-351`, `Fight.Skills.cs:1390-1391` | coupling | The carry-capacity ladder is copied six times, each copy slightly different, while `Character` exposes the two capacity numbers and no shared test. A rule change is six edits. | design: one `CanCarry` helper on `Character` with the count and weight tests | per-verb tests only |
| CMD-09 | S4 | `src/RotMud.Commands/MobProg/Triggers.cs:352-374` | perf | Every trigger fire allocates a `MobProgRuntime`. Triggers run per pulse on mobiles, so this is steady-state garbage. | mechanical: reuse one runtime per `ProgContext`, or make it a struct | `MobProgRuntimeTests` |

`CMD-09` is closed as won't fix. The object is small and short lived, a shared instance would
corrupt nested triggers, and a struct would ripple through every `MobStatements` method, so the
change buys nothing measurable and costs a wide refactor.

## Scripting findings

These were recorded against `src/RotMud.Scripting`, which the Native AOT boundary later deleted
([aot.md](aot.md)). The paths and line numbers are the ones the sweep read, kept as the record of
what was found; both findings closed when the project went, because MobProgs are interpreted now and
nothing compiles at runtime.

| ID | Sev | Location | Class | Symptom | Fix shape | Test |
| --- | --- | --- | --- | --- | --- | --- |
| SCR-01 | S3 | `src/RotMud.Scripting/Repl/ScriptHost.cs:262-306` | leak | Every accepted submission compiles a new assembly into the default, non-collectible load context. `Reset` nulls the state only, and `_submissions` has no cap, so a long-lived staff session leaks one assembly per line. | design: cap submissions per session, or compile submissions into a collectible context | `ScriptHostTests` covers behaviour only |
| SCR-02 | S4 | `src/RotMud.Scripting/MobProg/MobProgSet.cs:80-93` | perf | One Roslyn compilation and one collectible context per MobProg record, so hundreds of programs mean hundreds of compilations at boot. The code documents this as the price of per-program failure isolation. | design: batch by area with per-program error attribution, or keep and record the trade | `MobProgSetTests` |

`SCR-02` keeps the trade rather than removing it. A failed program has to be reported on its own
record, which is what a per-program compilation buys, and batching by area would either lose that
attribution or reintroduce a shared failure. Boot cost is paid once against a corpus that is loaded
from local files, so the trade stays and is recorded here instead of being re-argued later.

The scripting lane otherwise came up clean, which is worth recording because it is the lane most
likely to hide a lifetime bug. `MobProgAssemblyLoadContext` clears the delegate cache before
`Unload`, the metadata reference set is an immutable `Lazy`, the emitted `MemoryStream` is
disposed, the transpiler builds every expression through `SyntaxFactory` so no hostile MobProg
text reaches the compiler as code, and recursion is bounded at five call levels.

## Checked and safe

These were reported or suspected during the sweep and are correct as written. They are listed so
nobody spends a second pass on them.

- `GameObject.TrueWeight` adding `item.TotalWeight` per child matches `get_true_weight` at
  `rot14-src/src/handler.c:2668`, which calls `get_obj_weight` on each child. The child's own
  multiplier applying is source behaviour, not a port bug.
- `pending.Result` at `src/RotMud.Server/Net/LoginFlow.cs:334` is guarded by
  `IsCompletedSuccessfully` and the `ValueTask` is not read again on that path.
- The `Task.Run` wrappers in `PasswordFlow.cs:193`, `:222` and `PersistentAuthenticator.cs:71` are
  the intended mechanism for keeping blocking SQLite off the pulse loop. SRV-05 is the missing
  wrapper in the registration path, not a complaint about these.
- The pulse timer cannot reenter: `GameLoop.RunAsync` awaits `IPulseTimer.WaitForNextTickAsync`
  before calling `Step`, and the production timer keeps a one-slot channel with drop-oldest.
- `ConnectionChannel` and `CharacterSaver` really are single-writer today; every caller is on the
  pulse thread. Worth a comment, not a fix.
- `SemaphoreSlim _writeLock` never being disposed is not a leak, because no wait handle is ever
  requested.
- `BanStore.Current` is a volatile reference to an immutable list, so the login-path reads from
  transport threads are safe. SRV-14 is about the write side.
- `DescriptorData` uses `Interlocked` and `Volatile` correctly for its close flag, code, and
  activity stamp, including the disposal guards.
- `Room.RemoveCharacter` clears state when the character is not on the list, exactly as
  `char_from_room` does after its `bug` call. Not a defect.
- `Effects.Snapshot`, `Fight` occupant arrays, and the `MudProgRuntime` allocation are all
  per-event rather than per-pulse, so they are recorded as PERF candidates only where a wave can
  measure them (CMD-09). No LINQ, `Split`, `Substring`, `Replace`, or `Regex` appears in
  `src/RotMud.Core` or `src/RotMud.IO`.
- `src/` contains no `int.Parse`, no `Convert.ToInt32` on player input, no `new Random()`, no
  `DateTime.Now`, and no `Console` outside the host wiring and the file log's last-resort stderr
  line. Every gameplay generator is threaded or explicitly `Random.Shared`.

## Not inspected

- `content/wwwroot/terminal.js` and the rest of the browser client, beyond reading it
  once for the shutdown and heartbeat findings.
- `tools/*.py` and `rot14-src/` (ground truth only).
- The OLC editors beyond the call sites named above, and the SQL text of the migrations.
- The benchmark harness beyond the dry smoke run.
- Test code style; only the missing coverage listed in the Test column was examined.

## Remediation waves

The plan in `ROADMAP.md` splits these into five milestones. The first is deliberately small.

1. Wave 1, process or save: SRV-01, SRV-02, SRV-03, CORE-01. Each is a few lines and each is a
   crash, pool, or data-loss class.
2. Wave 2, correctness: CORE-02, CORE-03, CORE-05, IO-01, IO-02, CMD-01, CMD-02, CMD-03.
3. Wave 3, lifecycle and concurrency: SRV-04, SRV-05, SRV-06, SRV-07, SRV-08, SRV-09, SRV-10,
   SRV-11, SRV-12.
4. Wave 4, performance and determinism: CORE-04, CORE-06, CORE-07, IO-04, SRV-13. CMD-09 is
   closed as won't fix; see the note under the findings.
5. Wave 5, tidiness: SRV-14, SRV-15, CORE-08, CORE-09, IO-05, CMD-04, CMD-05, CMD-06, CMD-07,
   CMD-08, SCR-01. IO-03 does not reproduce and SCR-02 is a recorded trade; see the notes under
   the findings.
