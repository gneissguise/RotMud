# Testing and Benchmarking

**Status:** Reference. The suite covers ingestion, the engine, commands,
persistence, transport, and the static site, and it is deterministic and
wall-clock free. The five verification projects, the eight classifications, and
every tool the loop and the release gates use exist; section 9 is the map of
which classification owns what, and section 20 has the two terminal journeys.

## 1. Projects and packages

| Item | Value |
| --- | --- |
| Test framework | xUnit v3 4.0.3 (`xunit.v3`) |
| Test platform | Microsoft.Testing.Platform v2, hosted by `xunit.v3`; there is no VSTest host or runner shim |
| Coverage | `Microsoft.Testing.Extensions.CodeCoverage` 18.12.0, opt-in per run |
| Coverage report | `dotnet-reportgenerator-globaltool` 5.6.1 from `.config/dotnet-tools.json` |
| Coverage floors | `tools/coverage-floors.json`, enforced by `tools/coverage.sh` |
| Mutation testing | `dotnet-stryker` 5.1.0 from `.config/dotnet-tools.json`, driven by `tools/mutation.sh` |
| Mutation floors | `tools/mutation-floors.json`, enforced for the baseline slice |
| Property tests | `FsCheck.Xunit` 3.6.0 in the Unit project, under `Properties/` |
| Fuzzing | `SharpFuzz` 2.3.0 and `SharpFuzz.CommandLine` 2.3.0 from `.config/dotnet-tools.json` |
| Test host | `Microsoft.AspNetCore.Mvc.Testing` 11.0.0 |
| Test projects | `tests/RotMud.Tests.Unit`, `.Integration`, `.E2E`, `.Security`, `.Performance` |
| Shared kit | `tests/RotMud.TestKit` |
| Harnesses | `tests/RotMud.Fuzz` for the SharpFuzz pass; `tests/k6` for the black-box load, which is JavaScript and has no assembly |
| Classification | `tests/classification.json`, one entry per C# file under `tests/` and one per project, enforced by `TestLayoutTests` |
| Runner config | `testconfig.json` in each project, copied to the output directory |
| Traits | `Suite` and `Speed` on every test class, enforced by `TestLayoutTests` |
| Collections | `Collections.cs` in Unit, Integration, E2E, and Security |
| Hang deadline | `--timeout 2m` plus `Microsoft.Testing.Extensions.HangDump` 2.5.3, from `Directory.Build.props` |
| Dead support | `.editorconfig` promotes `IDE0051` and `IDE0052` to errors under `tests/`, with `EnforceCodeStyleInBuild` on for the test projects and the kit |
| References | Core, IO, Commands, Scripting, Server |
| Benchmarks | `benchmarks/RotMud.Benchmarks`, BenchmarkDotNet 0.16.0-preview.2 |

## 2. Running tests

After a feature change, run the unit and integration suites and nothing else:

```bash
tools/test-unit.sh
tools/test-integration.sh
```

Those two are the automatic verification loop. Between them they cover the engine, the parsers, the
router stages, boot, migrations, persistence, and the frame-level protocol, which is what a feature
change can break by accident. The other classifications are **on demand**: run one when it is asked
for, or when a release or scheduled gate is being run deliberately. Running everything is
`tools/test-all.sh`, which is a decision rather than the default.

The rest of this section is the mechanics for when a suite has to be run by hand.

Run every suite in the solution:

```bash
dotnet test --solution RotMud.slnx
```

Filter by class or name:

```bash
dotnet test --solution RotMud.slnx --filter "FullyQualifiedName~AreaLoaderTests"
dotnet test --solution RotMud.slnx --filter "FullyQualifiedName~FlagParserTests"
```

Filter by classification or speed:

```bash
dotnet test --solution RotMud.slnx --filter "Suite=Unit"
dotnet test --solution RotMud.slnx --filter "Speed=Slow"
dotnet test --solution RotMud.slnx --filter "Suite=Unit&Speed=Fast"
```

Run one classification by naming its project:

```bash
dotnet test --project tests/RotMud.Tests.Unit/RotMud.Tests.Unit.csproj
dotnet test --project tests/RotMud.Tests.Integration/RotMud.Tests.Integration.csproj
dotnet test --project tests/RotMud.Tests.E2E/RotMud.Tests.E2E.csproj
dotnet test --project tests/RotMud.Tests.Security/RotMud.Tests.Security.csproj
dotnet test --project tests/RotMud.Tests.Performance/RotMud.Tests.Performance.csproj
```

Build first, then test without rebuilding:

```bash
dotnet build RotMud.slnx
dotnet test --solution RotMud.slnx --no-build
```

Run one suite through its script instead of naming the project:

```bash
tools/test-unit.sh
tools/test-integration.sh
tools/test-e2e.sh
tools/test-security.sh
tools/test-perf.sh
tools/test-all.sh
```

The classifications that are not a dotnet suite have a script of their own, each of which prints what
it found and exits nonzero on a failure rather than a number to interpret:

```bash
tools/smoke.sh                 # a built server boots, logs in, plays, and stops
tools/ws-journey.sh            # the WebSocket protocol as a readable terminal session
tools/repl-journey.sh          # the C# session as a readable terminal session, over a pty
tools/k6.sh performance        # latency and throughput over the wire
tools/security-check.sh        # vulnerable packages, formatting, secrets, and a hung test
tools/fuzz.sh                  # the fuzz corpus, and an AFL pass when it is installed
tools/coverage.sh              # line and branch coverage against the floors
tools/mutation.sh              # mutation score against the floors
tools/test-perf.sh             # the allocation budgets and the benchmark baseline
```

Each script resolves the repository root from its own location, forwards every
extra argument to `dotnet test` (`tools/test-unit.sh --filter "Speed=Slow"`), and
exits with the test run's status. `test-all.sh` is the on-demand full sweep: it
builds once and then runs the five in the documented order, Unit, Integration,
E2E, Security, Performance, stopping at the first failing suite. It is not part
of the feature loop.

The VS Code tasks `rotmud: test` and `rotmud: verify` wrap the solution
commands, and `rotmud: test unit` and its siblings run the scripts.

## 3. Test layers

| Layer | Scope | Examples |
| --- | --- | --- |
| Unit | Pure functions and structs | Dice parsing, flag parsing, currency, `is_name`, ANSI transform |
| Parser | Area grammar per section | `#MOBILES`, `#OBJECTS`, `#ROOMS`, resets, doors, lookup tables |
| Corpus | Every shipped `.are` file | Full `area.lst` load with counts and no exceptions |
| Fixture | The checked-in `tests/fixtures` corpus | Known counts for rooms, mobiles, objects, resets, shops, specials, helps, and notes |
| Domain | Cyclic graph, vitals, stun, world indexes | Safe traversal, GC of cycles, cap clamping, action queue bounds |
| Integration | Loop, channels, boot assembly | `GameLoop.Step()`, `ConnectionChannel`, full corpus `WorldAssembler.Run` |
| Probe | Live server behavior | `WebApplicationFactory<Program>` plus `WebSocketClient` over the real pipeline |
| Golden | A whole committed document, compared exactly | Save JSON, area text, prompt bytes, ANSI rows, the command table, the help index |

What each class pins, layer by layer, is in [the test inventory](test-inventory.md).
Search that page for a class name before writing a case, because most surfaces
already have one and the row says which behaviours are already pinned.

**Test the size the collection reaches, not the size that fits on a line.** A list of two proves a
loop runs once. A list of a thousand proves it reaches the end, that collecting before mutating is what
keeps a rewrite safe, and that the ceiling a limit imposes is the ceiling the message claims.
`BulkEntityTests` and `PlayerScaleTests` are the two shapes: entities in one room, and sessions in one
world. When a plan names a limit, check the source has it first, because two limits that read like
facts on the page turned out not to exist in ROT 1.4.

**Test the crowd, not the pair.** Two characters say nothing about a collection: a loop that walks a
room of two hundred is where an off-by-one lives, and it lives harmlessly at two. Every surface whose
cost or correctness depends on how many recipients it has gets a case at the size a busy evening
reaches, with a wall-clock ceiling beside the count so a walk that became quadratic fails with a
number rather than a timeout. `SessionFleet` registers the sessions the way the loop's attach path
does and leaves the wire to `ConcurrentPlayerTests`, which is the same claim over fifty real sockets.

**Test the real collaborator, not only the fake.** A command case that hands its verb a private fake
proves the command. It says nothing about the class the fake stands in for, and that is how
`SessionDirectory` reached five per cent coverage while four staff verbs were "covered": the policy
half of `do_snoop` and `do_switch` lives in the commands and the session half lives in the directory,
so both need cases and neither can stand in for the other. The split is worth writing down when a
fake is introduced, because the fake is what makes the gap invisible.

**Sweep a table rather than a sample.** Where the source holds a table (the command table, the
`SkillTable` rows, the spell slots, the spec procedures, the MobProg statement words, the `$` tokens,
an editor's command words), a theory enumerates it, so a new row cannot arrive without a case and a
broken row cannot hide behind the rows around it. `CommandSweepTests` is the pattern: every
`CommandDef` row typed into a booted corpus world as an immortal, a mortal, a resting character, and
an immortal with a documented argument. Two rules come with it. A row that answers with nothing is
listed with the C function that returns silently, and a row that prints anything is refused a place
in that list, so a sweep cannot pass by asserting nothing. And a sweep is only proved by breaking the
handler the row actually binds to: a probe planted in a helper the row never reaches passes. A row
also declares what it owes, because "reads a message rather than an exception" is satisfied by any
message: `SkillSweepTests` gives each verb the effect it must leave behind, so the bash row wants a
dazed victim and the disarm row a weapon on the floor. And a row with no verb needs a written reason
rather than silence, which is what keeps the passive half of a table from becoming the place an
untyped new row hides.

**Read every slot, not the slot one verb happens to walk.** `MovementCommandTests` walked north for
twenty cases, which pins everything a move does once the direction is decided and nothing about the
mapping itself: an `up` row wired to `down` is invisible when every case goes north, and the exit
array is twelve wide. `MovementMatrixTests` gives each direction a room whose only exit is the slot it
should read, and fills every other slot where the case needs a bare room, so the assertion is about
the slot rather than about the room. The same shape covers a table whose rows are reachable only
through a second condition: the reserved six slots are entered through `alignment < 0`, so the matrix
states that twice, once with both copies present and once with only the underground one.

**No filler cases.** A case must exercise production logic and fail when that
logic breaks. Do not add a tautology (`Assert.True(true)`, or an assertion whose
two sides are the same expression), a trivial getter/setter round-trip, or a case
that only asserts a test double was configured. A contract that can only be read
back is not a case: drive the loader, the command, or the service that consumes
it, and prefer one lifecycle case over four one-line wrapper cases. Edge,
boundary, state, and error cases come before happy-path padding.

## 4. Determinism rules

- Never read wall-clock time in a test or in code under test. Inject a clock or
  drive the loop with a fake timer.
- Never use `Random.Shared` in tests that assert exact outcomes. Inject a
  seeded `Random` or a small deterministic source.
- A command test either passes its generator as `CommandFixtures.Run`'s fourth
  argument or seeds the world before it runs: leave the argument out and the
  context rolls from `MudWorld.Generator`, which belongs to that world and
  defaults to the shared gameplay generator. Seeding (`world.Generator = new
  ScriptedRandom(0)`) is what lets a case be explicit without threading the
  argument through every call it makes. The generator is world-scoped for the
  same reason `MobTriggerEnabled` is, so two worlds in one process never share
  dice and a process-wide fallback would leave both worlds' dice untouched.
- The percentage triggers are the case that catches people. `Roll.Percent`
  answers 1 to 100 and `Triggers.Percent` fires only when the roll is below the
  binding's phrase, so a phrase of 100 fires 99 times in 100 in the source too.
  `MobProgTriggerTests` scripts its generator to a roll of 1 for exactly that
  reason and pins the edge separately in
  `APhraseOfOneHundredStillMissesOnARollOfOneHundred`.
- A determinism digest has to be compared across variants, not only with
  itself. Two runs of the same seed proving they match says the run is
  reproducible and nothing about whether the line reads the numbers: a damage
  formula can change and every digest moves together. `MultiCombatantTests`
  fights the same seed three ways, same seed, other seed, and same seed without
  weapons, and requires the last two to differ, and it also reports how many
  fighters were still engaged, because a battle that collapsed into four
  resting characters replays just as exactly and pins nothing.
- Never depend on hash-set or dictionary enumeration order for assertions.
- Never wait for an outcome by sleeping. Await the signal the work itself produces:
  `MudWorld.WaitForActionAsync` for work queued onto the pulse,
  `CharacterSaver.WaitForWriteAsync` for a stored row, or a `TaskCompletionSource`
  the fake fills. A `Task.Delay` is only legitimate when the delay *is* the
  behaviour, such as `SilentReader` holding a login prompt open, and then the
  remark says so. Polling for 200 ms two hundred times hides a race for the length
  of the loop and slows every green run by that much.
- Use `[Theory]` with `InlineData` for the letter and number tables rather than
  looping inside one test.
- Assert exact bytes for ANSI output, not normalized strings.

The production hot path must stay allocation-free. Add a test that measures
allocations with `GC.GetAllocatedBytesForCurrentThread` where the contract
matters, and pair it with a benchmark for statistical confidence.

## 5. Corpus test

Milestone 1.7 is implemented by `ShippedCorpusTests`:

1. Read `rot14-src/area/area.lst` and stop at the `$` terminator.
2. Load every listed file in order (62 files in the shipped list).
3. Assert no exceptions, ROT flavor, nonempty header file and area names.
4. Assert the five helper files have no area records and every area file has
   at least one room.
5. Assert aggregate counts are nonzero for mobiles, objects, rooms, resets,
   shops, and specials.
6. Write per-file counts to test output so a parsing regression is visible.

Exit target resolution and the `ROOM_NO_MOB` fixup are covered by
`WorldAssemblerTests`, which assembles the same corpus through
`AreaCorpusLoader` and `WorldAssembler`. MobProg delegate binding is covered by
`MobProgTriggerTests` and `MobProgRuntimeTests`.

Run it with:

```bash
dotnet test --solution RotMud.slnx \
  --filter "FullyQualifiedName~ShippedCorpusTests"
```

Run it in CI too. It is the cheapest guard against a loader regression.

## 6. Security tests

`tests/RotMud.Tests.Security` is filed by the boundary it guards, one folder per subject, and
`tools/test-security.sh` runs it. Nothing here needs a browser, a listener, or a network: the cases
drive the classes a request passes through, and the classes that do need a file get the kit's
throwaway SQLite database.

| Folder | Files | What it pins |
| --- | --- | --- |
| `Password` | `PolicyTests`, `PhcParsingTests`, `TokenComparerTests` | The floor (64 MiB, 3 iterations, 2 lanes, 16-byte salt), the refusal of a cheaper profile, the three ceilings a stored PHC string may not exceed, the grammar of that string, and constant-time comparison |
| `Authorization` | `StaffMatrixTests`, `TrustResolverTests`, `BanTests` | Which command-table rows four rank bands reach, the trust a character carries, and the ban table including the trust ladder for setting and lifting one |
| `Transport` | `OriginPolicyTests`, `LimitsTests` | The origin table, the 8 KiB control frame, the 64-line text frame, empty and truncated payloads, and the NUL a session closes 1007 on |
| `Input` | `NameRulesTests`, `InjectionTests`, `PathTraversalTests` | The name a player types, statement characters that have to read as data, and the two names that decide where something is written |
| `Logging` | `SecretLeakTests` | The boot warning, the login refusal, the `.env` reader, and the stored document, captured through a real logger |
| `SupplyChain` | `PackageAuditTests` | The vulnerable-package gate's three exit codes, and that every `PackageReference` names an exact version |
| `Fuzz` | `CorpusTests` | Every seed in the committed corpus, including every input that once crashed |
| `Account` | `PersistentAuthenticatorTests`, `LoginPersistenceTests`, `LoginTakeoverTests`, `PasswordChangeStoreTests` | The credential check, creation through every prompt, the second session that has to ask before it takes a character over, and what a `password` change leaves in the row |

Salt generation uses `RandomNumberGenerator`, never `System.Random`; `ArchitectureTests` in the unit
suite is what enforces that, because the scan is about every call site rather than about this
suite's subject.

Three of the newer cases are worth reading before adding one:

- `TheDocumentRefusalNamesTheCharacterAndNotTheCredential` captures a real `ILogger` and asserts the
  plaintext and the hash are absent from every line. A case that greps the source for
  `LogInformation` would pass whatever the call prints; this one fails the day somebody adds the
  value.
- `AnAdvisoryFailsTheGate` and its siblings run `tools/package_audit.py` on committed JSON. The gate
  moved out of `tools/security-check.sh` for exactly this: three exit codes are a decision, and a
  decision nobody can hand a fixture to is a decision nobody has tested.
- `ASnapshotNameMustBeASafeIdentifier` creates the database file first, so the only thing that can
  refuse the name is the name. Without that, a missing database refuses everything and the case
  passes for the wrong reason.
- `AChangeStoresAProductionVerifierAndNeverThePlaintext` drives the real `PasswordFlow` over a real
  row with the real `Argon2idPasswordHasher`, so the assertions are about the stored string rather
  than about the flow's own answer: the production PHC header, a salt that does not repeat, and
  neither plaintext present. Its sibling, `AWrongPasswordAndAMissingRowAnswerTheSame`, is the
  enumeration property the flow would lose if a refusal ever named which half failed.

## 7. Benchmarks and allocation budgets

Two in-process layers guard the hot paths. They complement the k6 suites in
[section 10](#10-k6-performance-load-stress-and-smoke), which measure a running server over
WebSocket: these measure a single method with no networking, scheduler, or client noise.

### Allocation budgets

`tests/RotMud.Tests.Performance/AllocationBudgetTests.cs` asserts that the hot paths below
allocate zero managed bytes once they are warm:

| Test | Path |
| --- | --- |
| `DispatchStaysWithinItsBudget` | `Interpreter` resolving and running `look` |
| `LexingStaysWithinItsBudget` | `AreaSpanLexer` scanning ten tokens |
| `PromptWritingStaysWithinItsBudget` | `PromptWriter.WriteText` into a descriptor staging buffer |
| `AnsiTransformStaysWithinItsBudget` | `AnsiColour.Write` into an `ArrayBufferWriter<byte>` |
| `CommandCanonicalizationStaysWithinItsBudget` | `CommandInput.Canonicalize` over fifty lines |

The measurement reads `GC.GetAllocatedBytesForCurrentThread()` before and after the work, warms up
three iterations, and divides the delta by the iteration count, so a one-time JIT or array-pool
cost does not count while a `string` or `byte[]` on the steady path does. The budget is zero and
`ITestOutputHelper` prints the measured byte count, so a failure states how much was allocated.
Phase 16.9 keeps `CommandInput`'s previous command in a fixed buffer; `LastCommand` materialises a
string only for the spam report and tests. Phase 16.10 buckets skill names by first letter, and
`FlagNames` appends into a `StringBuilder` with a measured capacity instead of building a
`List<string>` first. Phase 16.11 makes `ProgContext` a `readonly record struct` and passes it by
`in`, so a compiled MobProg no longer allocates its invocation context. Phase 16.12 adds the
`RotMudTelemetry` guard: every metric checks `Instrument.Enabled`, every span checks
`ActivitySource.HasListeners()`, and the no-listener path stays at zero bytes. Phase 16.19 ratchets
the construction ceilings to the measured floor: 296 bytes for `GameObject` and 160 bytes for
`Room`, with no slack for a cloned value or exit array.

Phase 16.1 added six cases that recorded the port-era debt, and Phase 16.4 pooled the snapshots.
The entity and lookup ceilings are now zero; Phase 16.6 adds the two construction ceilings:

| Test | Path | Ceiling |
| --- | --- | --- |
| `ViolenceUpdateStaysWithinItsBudget` | `Fight.ViolenceUpdate` with 1,000 characters | 0 |
| `AggressionUpdateStaysWithinItsBudget` | `Fight.AggressionUpdate` with 1,000 players in one room | 0 |
| `ObjectUpdateStaysWithinItsBudget` | `ObjUpdate.Tick` with 1,000 objects | 0 |
| `PulseStaysWithinItsBudget` | `ViolenceUpdate`, `AggressionUpdate`, and `ObjUpdate` with 1,000 characters and 1,000 objects | 0 |
| `CarryListUnlinkStaysAllocationFree` | Tail removal from a 1,000-item carry list | 0 |
| `RoomOccupantWalkStaysAllocationFree` | Walk of 1,000 room occupants | 0 |
| `SkillLookupStaysAllocationFree` | `SkillTable.Lookup` and `FindSpell` | 0 |
| `MobProgInvocationStaysWithinItsBudget` | One compiled conditional program invoked through `MobProgSet` | 0 |
| `TelemetryWithoutListenersStaysWithinItsBudget` | One pulse and one command through `RotMudTelemetry` with no listeners | 0 |
| `FixedArrayConstructionStaysWithinItsBudget` | `new GameObject` from a prototype and `new Room` | 296 B and 160 B |

The 16.1 run measured 8,024 bytes for the violence snapshot, 8,088,056 bytes for the aggression
pass, and 8,024 bytes for the object snapshot. Phase 16.4 replaced those arrays with
`EntitySnapshot<T>`, a `ref struct` over an `ArrayPool<T>` rental, and reuses the aggression
occupant and candidate buffers across the pass. The first pulse that needs a size still rents it;
warmup covers that one-time cost, and every later pulse is allocation free. Phase 16.6 stores the
five object values and twelve room exits inline, so construction allocates only the managed object
and its two eager lists, not the old value or exit arrays. Phase 16.8 adds the three live-list links
to `GameObject`; Phase 16.19 removes the remaining eight bytes of slack and pins the two measured
sizes, 296 and 160 bytes.

### Benchmark baselines

The harness in `benchmarks/RotMud.Benchmarks` covers dispatch, command lookup, area loading, area
lexing, ANSI transformation, prompt writing, dice, world lookups, combat pulses, entity-list unlink,
occupant walks, equipment lookup, skill lookup, and flag lookup. The gate runs the short job and compares the
result with the committed baseline:

```bash
tools/test-perf.sh             # budgets, then every benchmark, then the comparer
tools/test-perf.sh --no-bench  # budgets only, for a quick loop
```

`tools/test-perf.sh` runs the Performance suite, then:

```bash
dotnet run -c Release --project benchmarks/RotMud.Benchmarks --     --filter '*' --job short --exporters json --artifacts artifacts/bench
python3 tools/bench_compare.py benchmarks/baselines/benchmarks.json     artifacts/bench/results/*-report-full-compressed.json
```

`benchmarks/baselines/benchmarks.json` stores `mean_ns` and `allocated` for every benchmark, with
the job and tolerance beside them. The comparer fails when a mean is more than 30 % slower than
baseline, when a path that allocated a known amount allocates more than 20 % beyond it, when a
baseline allocated zero and the fresh run allocates anything, or when a benchmark in the baseline
is missing from the run. The other direction fails too: a benchmark the baseline has never seen is
reported as `has no baseline`, because a hot path measured by a number nothing fails on is the same
as a hot path nobody measures. A renamed, added, or removed benchmark therefore needs a deliberate
baseline refresh, which is the reviewable edit:

```bash
python3 tools/bench_compare.py --save benchmarks/baselines/benchmarks.json     artifacts/bench/results/*-report-full-compressed.json
```

Phase 16.10 measured the skill bucket at 33.8 ns for an exact name, 105.6 ns for a unique prefix,
and 92.3 ns for `FindSpell`, against the recorded 188.9 ns, 493.2 ns, and 404.7 ns scans. The flag
tables are only 30 to 70 rows, so a `FrozenDictionary` span lookup measured 31.6 ns against 10.4 ns
for the source-order span scan; that freeze was rejected and the flag scan stayed linear.

Benchmark rules:

- Always Release. Debug numbers are meaningless for this code.
- Close other work on the machine. The harness reports environment details in every run, and the
  short job has only three iterations, so a busy machine widens the noise the tolerance must absorb.
- Compare allocations, not just mean time. A zero-allocation lower-Big-O path is the target.
- Keep individual benchmarks small and single-purpose. Do not benchmark a whole command dispatcher
  in one method.
- Use `[MemoryDiagnoser]` and a baseline method.

Use `--job dry` for a quick harness smoke that skips measurement:

```bash
dotnet run -c Release --project benchmarks/RotMud.Benchmarks -- --filter "*" --job dry
```

The harness uses `BenchmarkSwitcher` so `--filter` and `--job` are forwarded. When no arguments are
passed it injects `--filter *`, because the switcher otherwise prompts.

`WordScanBenchmarks` compares a span word scan with `string.Split` and must report 0 B allocated on
the span path, which is why `StringSplit` stays in the baseline with its 648 B: the pair documents
the gap the span path closes.

Phase 16.1 moved the harness to BenchmarkDotNet 0.16.0-preview.2. The 0.15.8 toolchain cannot map
the `net11.0` target to a runtime moniker and fails during validation, so the gate could not run its
own measurements on .NET 11. The preview release is a test-only dependency and the newest version
that recognizes this target.

### Source guardrails

`ArchitectureTests` enforces three Phase 16 boundaries against the source rather than a document:

- `EngineLayersContainNoRuntimeReflection` refuses `Activator.CreateInstance`, `Type.GetType`,
  `Expression.Compile`, `MethodInfo`, `GetMethod`, `GetProperties`, `GetCustomAttribute`,
  `Assembly.Load`, and the generic `Make*` calls under Core, IO, and Commands.
- `WearLocIsAssignedOnlyInTheDomain` matches property writes such as `item.WearLoc = slot` and
  allows only `Character.Equipment.cs` and `GameObject.cs`. The save DTO's `WearLoc = item.WearLoc`
  initializer reads the property, so it is not a write and not a false positive.
- `EntityLinksAreAssignedOnlyInTheDomain` allows `NextInRoom`, `PrevInRoom`, `NextContent`,
  `PrevContent`, `NextLive`, and `PrevLive` writes only in `Room`, `Character.Equipment`,
  `GameObject`, and `LiveObjectList`.

The scans read the same `ScanSource` helper as the existing `Random.Shared`, wall-clock, and LINQ
guards, so a rule that drifts fails the unit suite.

## 8. Continuous integration

Milestone 0.9 is still open, so CI is a documented intent rather than a running
workflow. The workflow to add on push and pull request:

1. `dotnet restore`
2. `dotnet build RotMud.slnx -c Release`
3. `dotnet test --solution RotMud.slnx -c Release`
4. Corpus test as part of the suite
5. Publish test results and coverage

Do not run the benchmark gate in CI either. The short job has three iterations, so runner variance makes it noise; run `tools/test-perf.sh` on a quiet machine and keep the allocations
and budgets in the regular suite, where they are deterministic.

## 9. Phase 12: test architecture

`ROADMAP.md` Phase 12 reshapes the suite around eight verification
classifications. Milestone 12.17 split the single test project into five, and
`tests/classification.json` records which project every file belongs to. Place a
new test by its fixture and runtime, not by the noun in its name:

- **Unit** needs no database, no host, and no network. It builds a world in
  memory with `RotMud.TestKit`, and it owns the parsers, the domain types, the
  commands, the editors, the scripting host, and the source, layout,
  documentation, and licence scans.
- **Integration** reads or writes a real file or SQLite database, or runs an
  assembled boot, or drives a seam that needs neither a listener nor a player. It
  is filed by subject rather than flat: `Boot/` for the corpus, the world boot,
  and the in-memory area source, `Persistence/` for the repositories, the
  migrations, the writer, and the faulting database, `Protocol/` for the
  connection loop, the close handshake, the heartbeat, and the login flows,
  `Olc/` for the editor round trip, `Hosting/` for the settings, the clock and log
  seams, and the health payload, and `Site/` for the served shell.
- **E2E** drives the real pipeline end to end: a WebSocket client over the
  in-memory Kestrel host, the loopback REPL listener, and the browser at
  `wwwroot`. A case belongs here only when a scripted socket or a source scan
  cannot answer it.
- **Security** owns authentication, authorization, password hashing, transport
  input limits, ban enforcement, and origin policy.
- **Performance** keeps the in-process allocation and microbenchmark gates, which
  land in milestone 12.24. The black-box side is `tests/k6`, which measures
  latency, throughput, error rate, and connection health over the wire and is
  described in section 10.

`TestLayoutTests` reads the manifest and fails when a file is missing from its
named project or sits in a project the manifest does not name, so a move is a
deliberate edit to `tests/classification.json` rather than a `git mv` that
nobody notices. The manifest covers every C# file under `tests/`, the kit and the
fuzz harness included, and every project directory there, so a new support file
or a new project fails until it is named on purpose. A helper that nothing calls
is the other kind of stale inventory, and the compiler does not report one, so
`tests/` builds with the code-style analyzers on and `.editorconfig` promotes
`IDE0051` (a private member nothing calls) and `IDE0052` (a private field nothing
reads) to errors. Both are dead support by definition rather than a matter of
taste, which is why they are the only two promoted. Each inventory the layout
tests keep is checked from both ends: a namespace prefix and an
`InternalsVisibleTo` allowance have to resolve to a project that exists, and the
write audit names its scanned roots so a project placed outside them fails rather
than escaping unread.

| Classification | Owner project | What it proves | Primary tool |
| --- | --- | --- | --- |
| Unit | `tests/RotMud.Tests.Unit` | Pure functions, composition, routing stages, world collaborators, fake-timer scheduling | xUnit, FsCheck |
| Integration | `tests/RotMud.Tests.Integration` | Boot, migrations, repositories, fault injection, frame-level protocol, static site, OLC, health | xUnit, SQLite |
| QA | `tests/RotMud.Tests.E2E` plus [the QA checklist](qa-checklist.md) | The browser at `wwwroot` behaves for a person, and what automation cannot judge is written down | Playwright |
| Performance | `tests/RotMud.Tests.Performance` for allocation budgets, `tests/k6` for black-box runs | Mean time and allocations in process, plus latency, throughput, error rate, and memory under load | BenchmarkDotNet, k6 |
| End to end | `tests/RotMud.Tests.E2E` | Real server journeys over WebSocket, REPL, and the browser | xUnit, Playwright |
| Regression | `tests/RotMud.Tests.Unit` golden cases | Stored bytes and game data do not drift | Golden files |
| Smoke | `tests/k6/smoke.js` behind `tools/smoke.sh` | A built server boots, logs in, plays, and stops | k6, shell |
| Security | `tests/RotMud.Tests.Security` | Password policy and the PHC ceilings, the four staff rank bands, transport limits, injection and traversal, log leaks, the package audit, and every fuzz regression | xUnit, SharpFuzz |

Shared builders, fakes, and temporary resources move into `tests/RotMud.TestKit`.
A test project references the kit and the production projects it needs, never
another test project.

The seams Phase 12 adds, and the classification each one serves:

- `GameplayRandom`, an injected `TimeProvider`, and the `GameLoop` timer seam
  make unit and performance tests deterministic.
- `IDatabase` with a faulting decorator makes integration failure paths
  reachable without a damaged real file.
- `IClientSocket` and `SessionConnectionLoop` make the protocol testable
  without a socket, including the drain and close timeouts.
- `Argon2Options` and `OriginPolicy` make the security policy assertable at the
  floor and cheaply elsewhere.
- `IAreaFileSource` and the fixture corpus make boot, fuzz, and golden tests
  independent of `rot14-src/`.

Implemented in the first pass, with the tests that pin them:

| Seam | Test |
| --- | --- |
| Composition root, option binding, path resolution, `/healthz` handler | `CompositionTests`, `ConfigurationTests`, `ContentPathTests` in Unit; `HostWiringTests` for the shipped settings file and the endpoint |
| `GameplayRandom`, the world-scoped generator, and the no-`Random.Shared` boundary | `ArchitectureTests`, `MobProgTriggerTests` |
| Injected clocks in the area store, reports, file log, and boot stamp | `ClockInjectionTests` |
| World-scoped `MOBtrigger`, asserted through the programs it suppresses | `MobProgTriggerTests`, `MobStatementTests` |
| `OriginPolicy` | `OriginPolicyTests` |
| `Argon2Options` floor and cheap profile | `PolicyTests`, `PhcParsingTests` |
| Pulse timer factory, including the violence and tick periods a fake timer reaches | `FakeTimerTests` |
| `IAreaFileSource` and an in-memory boot | `AreaFileSourceTests` |
| `IDatabase` and the faulting decorator | `FaultTests` |
| Shared builders, fakes, and temporary resources | `tests/RotMud.TestKit` |
| Checked-in fixture corpus with known counts | `FixtureCorpusTests` |

The fixture corpus is the small boot fixture under `tests/fixtures`. It is read
from the repository rather than copied to the output directory, so the paths a
test uses are the paths an operator resolves. `AreaDirectory` holds a two-room
area with a door pair, two mobile prototypes, three objects, five stored resets,
one shop, one special, and a help entry, and `area.lst` lists it with the help
file. `licensing.are` supplies miniature `merc`, `rom`, and `rot` entries, which
keeps the licence lookup testable without reproducing the shipped text.
`boards/notes.not` is a legacy note file, and
`migrations/0001_initial_schema` is a one-table pair for migration tests.
`FixtureCorpus` in `RotMud.TestKit` exposes the paths, the boot options, a
`Boot` helper, and the expected counts; `TempDatabase` takes a
`MigrationCatalog` so the fixture pair can be applied and reverted. The two door
resets edit room exits and are never stored in `RoomData.Resets`, which is why
the stored reset count is five rather than seven.

`tests/RotMud.TestKit` holds the shared builders, fakes, and temporary resources;
the five projects reference it and the production projects, never one another.

The fakes are named for the shape they answer, not for the call site that first needed one.
`ScriptedRandom` answers a single value forever, which is what a combat test wants.
`ScriptedSequence` answers a run of values in order and then zero, which is what a test about the
order of the draws wants, such as a miss followed by a hit or a wander direction followed by a
scavenge roll. `FakeTimeProvider` answers one instant and pins the local zone to UTC, so a case
that formats a local time reads the same on every machine; a test about the zone passes one.
`RecordingSink` records what a command said, and the allocation budgets keep a no-op sink of their
own because the recorder allocates by design. `TempDirectory` and `TempDatabase` own the throwaway
files, `CapturingLogger`, `FaultingDatabase`, `FakeAuthenticator`, `FakeBanControl`,
`FakeClientSocket`, and `FakeServerControl` cover the remaining seams, and `ProbeServerFactory` and
its three subclasses host the pipeline in memory. A test file that defines one of these itself is a
duplicate: use the kit's, and add the fixture to the kit if the shape is genuinely new.
Wave A's production seams are in place, and `ArchitectureTests` plus `TestLayoutTests` guard the source
boundaries and the test tree; the layout rules are written to hold before and
after the split. `MudWorld` is already a 42-line
facade over `WorldRegistry`, `WorldIndexes`, `WorldState`, `WorldActions`, and
`WorldDiagnostics`, and `Character` is a facade over `Character.Vitals`,
`Character.Affects`, `Character.Equipment`, `Character.Progression`, and
`Character.Factory`. `Character.FromPrototype` now requires its generator, so a
test that forgets one fails to compile rather than rolling from `Random.Shared`.
`DescriptorRouter` is a chain of six stages (`IdleWake`, `Pager`, `Password`,
`Olc`, `Play`, `Login`) over a `CommandRoute` ref struct, and `IPager`,
`IPasswordGate`, and `ILoginGate` keep each stage testable without a socket. The
WebSocket transport is split the same way: `IClientSocket` and
`SessionConnectionLoop` carry frame assembly, the limits, both drain deadlines,
and the close handshake, so two classes drive them over the kit's
`SessionLoopHarness`: `SessionConnectionLoopTests` for what a frame does to the
command queue, and `CloseHandshakeTests` for who asks for the close and what
happens when the socket or the peer never answers.

Tooling, in place:

| Tool | Purpose |
| --- | --- |
| `Microsoft.Testing.Extensions.CodeCoverage` and `dotnet-reportgenerator-globaltool` | Line and branch coverage with per-assembly floors |
| `dotnet-stryker` | Mutation score for the `RotMud.Core` and `RotMud.Commands` baseline slice, with a floor per project |
| `FsCheck.Xunit` | Property tests where an invariant is stronger than a table |
| `SharpFuzz` | Area loader, lexer, flag parser, command input, and control JSON, with the corpus replayed by the Security suite |
| `BenchmarkDotNet` with committed baselines | In-process mean-time and allocation gates, because k6 cannot see them |
| `Grafana k6` v2.4.0 | Performance, load, stress, and smoke runs over the real WebSocket endpoint |
| `Microsoft.Playwright` | Browser QA for `terminal.js` |
| `dotnet list package --vulnerable` and `dotnet format --verify-no-changes` | Supply-chain and hygiene gate, read by `tools/package_audit.py` and driven by `tools/security-check.sh` |
| `websocat`, `socat` under `script`, and `python3` | The two terminal journeys, one socket or pty owned by a separate process |
| `curl` and `sqlite3` through `python3` | The health wait each wrapper makes, and the database copy the smoke release variant migrates |

Run each suite through its script: `tools/test-unit.sh`, `tools/test-integration.sh`,
`tools/test-e2e.sh`, `tools/test-security.sh`, `tools/test-perf.sh`, `tools/test-all.sh`, `tools/k6.sh`,
`tools/smoke.sh`, `tools/ws-journey.sh`, `tools/repl-journey.sh`, `tools/security-check.sh`,
`tools/fuzz.sh`, `tools/coverage.sh`, and `tools/mutation.sh`. Only the first two run after a feature
change; the rest are on demand, which section 2 states and the README repeats.

## 10. k6 performance, load, stress, and smoke

Grafana k6 is the black-box harness. It runs as an external binary (v2.4.0 on this machine) and
speaks the browser protocol to a real server, so it measures what a client sees: connection setup,
login, command round trip, throughput, connection errors, and close behaviour. It is not a
replacement for the in-process gates. k6 cannot observe server allocations, GC pauses, or
method-level time; `BenchmarkDotNet` and `AllocationBudgetTests` keep that job ([section 7](#7-benchmarks-and-allocation-budgets)).

| Scenario | File | Shape | Ceiling |
| --- | --- | --- | --- |
| Performance | `tests/k6/performance.js` | Two sessions at a time for 30 s, one pass of every command | p95 400 ms, p99 600 ms per command |
| Load | `tests/k6/load.js` | Ramped to 200 concurrent sessions over 2 m 45 s, ten commands a session | p95 500 ms, p99 900 ms, command and connection errors under 1 %, at least 200 sessions and 250 commands a second on the plateau |
| Stress | `tests/k6/stress.js` | Arrival-rate staircase from 2 to 320 sessions a second, one step at a time | Every ceiling above, per step; the highest rate that held is reported |
| Smoke | `tests/k6/smoke.js` | One session, one pass, through `tools/smoke.sh` | Every check passes and the run finishes under 60 seconds |

The scenarios share `tests/k6/lib/protocol.js`, which opens the WebSocket, sends the binary
`client.hello` control frame, answers `server.ping` with `client.pong`, reads the text frames,
completes the name and password exchange, matches the prompt that ends a command, and closes with
1000. They share `tests/k6/lib/metrics.js`, which owns the trends, the error rates, the ceilings,
and the summary, so a ceiling is changed in one place. The load scenario also imports
`tests/k6/lib/app-metrics.js`; its teardown scrapes the server's `/metrics` once and checks the
`rotmud_` family, including the session and pulse instruments, beside the black-box thresholds, so
the same run proves the exporter and the load. The integration probe covers the command counter.
The same teardown calls `POST /test/reset`; `tools/k6.sh` enables the gated test-control surface,
passes its loopback token, and the reset returns the throwaway world to its boot shape before the
wrapper stops the server. The wrapper also sets `RotMud:ReuseDevelopmentCharacters` and
`MUD_LOGIN_REUSE`, so the harness takes the existing-character login path instead of paying Argon2id
for a new character on every session. That setting is Development-only and has no effect without
`AllowAnyLogin`.

Every scenario asserts the same protocol facts through shared `check` calls, so a regression fails
the run instead of flattering a latency number: `server.hello` announces protocol 1 and the 254
character line limit, the banner appears, the login walks `get-name`, `get-old-password`, then
`playing`, password masking is enabled and then disabled, the prompt arrives with no trailing
newline, the login raises no `server.error` frame, and the session closes with 1000.

### The pulse floor

`GameLoop` runs four pulses a second, so an interpreter command that arrives just after a pulse
waits almost 250 ms before it runs at all. Measured round trips sit at 250 to 275 ms on an idle
server for exactly that reason. Every command ceiling is a multiple of that floor: 400 ms allows
one and a half pulses, 500 ms allows two. A round trip that sits at twice the floor is a queue
behind the pulse, not jitter, which is why the numbers look large next to an in-process benchmark.

### Running a scenario

```bash
tools/smoke.sh
tools/smoke.sh --release --database data/rotmud.db
tools/k6.sh performance
tools/k6.sh load
tools/k6.sh stress
tools/k6.sh --check
```

`tools/k6.sh` checks that `k6` is on `PATH`, prints the version it ran, and runs `k6 inspect` over
every script, which accepts a script without a running server. It then boots the host on an
ephemeral port with a temporary database, waits for `/healthz`, runs the scenario with its summary
exported, samples the process for a memory climb, stops the server with SIGTERM, and fails on a
non-clean exit. The server log and the summaries land in `artifacts/k6`.

Three of the checks are about the run rather than about its numbers, and they live in
`tools/k6_gates.py` so each one is a small program rather than a paragraph of shell:

| Gate | When it runs | Fails when |
| --- | --- | --- |
| `thresholds` | `--check`, and before any scenario | a script declares no checks threshold, no connection-error threshold, or, apart from the smoke pass, no p95 and p99 ceiling and no command-error threshold. A scenario nobody gated reports numbers nothing fails on |
| `world` | after `/healthz`, before the scenario | the server booted fewer than 62 areas or fewer than 1,000 live characters, which are the floors in `tests/k6/lib/metrics.js`. A run against half a corpus reports beautiful latency for a world nobody plays, and it prints `k6: world 62 areas, 2803 live characters` so a report says what it measured |
| `load` | after the load scenario | fewer than 200 sessions ran, or the plateau produced under 250 commands a second. A knee is latency inside its ceiling while throughput sags, which no latency threshold can see |

The thresholds gate exists because the ceilings are exported data: `k6 inspect` prints a script's
`options` without running it, so the check reads the same JSON the runner would. The smoke pass is
the one exemption from the latency ceilings, because a cold start can be slow without being wrong.

The host runs as Development with `RotMud:AllowAnyLogin`, the same transient login the probe hosts
use, so a session costs no Argon2id hash and no database write. That is what lets one run churn
thousands of sessions; the real credential path is covered by the integration and security suites.
Point the wrapper at a throwaway server only. The wrapper passes the ephemeral server's
`MUD_METRICS_URL`, while a direct run defaults to `http://127.0.0.1:5000/metrics`.

The harness names its sessions from the virtual-user and iteration numbers, spelled as letters under
a `q` prefix, so every name passes `check_parse_name` and no two live sessions collide.

### The store and the dashboard

The harness keeps each run's summary and prints a paragraph, which is the right shape for a gate and
the wrong shape for a question about two runs. `tools/k6-stack.sh` adds a store and a dashboard
beside it, with no change to any gate.

```bash
tools/k6-stack.sh --check                        # docker, the compose plugin, and the compose file
tools/k6-stack.sh up                             # start the pair, print the URLs
tools/k6-stack.sh run performance                # start them if needed, then push the run's metrics
tools/k6-stack.sh status                         # what is running, and whether both answer
tools/k6-stack.sh logs                           # follow both services
tools/k6-stack.sh down                           # stop it, keeping the samples
tools/k6-stack.sh down --purge                   # stop it and delete the samples
tools/k6.sh --prometheus http://127.0.0.1:9090/api/v1/write load
tools/k6.sh --web-dashboard load                 # k6's own live UI, no container needed
```

`tools/k6-stack/compose.yaml` runs two containers: Prometheus v3.9.1 with the remote-write receiver
that k6's `experimental-prometheus-rw` output talks to, and Grafana v12.4.9 with the dashboard
provisioned from `tools/k6-stack/grafana/provisioning/dashboards/k6.json`. Both published ports name
`127.0.0.1` explicitly, so the pair is unreachable from the network; Grafana's update check, usage
reporting, and news feed are off, anonymous access is view-only, and the only traffic is the two
containers plus whatever k6 writes. Samples are kept for seven days in two named volumes, so
`down` keeps the history and `down --purge` is the deliberate reset.

`tools/k6.sh --prometheus <url>` adds the remote-write output beside the summary. The summary, the
gates, the exit code, and the server boot are unchanged, which is what keeps the stack an addition
rather than a dependency: every scenario still passes or fails with no container running. It also
tags the run, because a dashboard has to filter history into a run. The tag is `suite`, not
`scenario`, because k6 reserves `scenario` for its executor's own name and a `--tag scenario=load`
arrives as `default`.

The dashboard has fifteen panels in three rows: throughput (sessions a second, commands a second by
command, virtual users against the users the executors were willing to start), latency (command round
trip p95, p99, and max, the same p95 per command, login, WebSocket connect and session duration, and
the whole iteration), and correctness (the lowest check pass rate, the two error rates, the three
counters that should never move, and a table of every check with its rate). A `suite` variable
filters the whole page.

Two properties of the output are worth knowing before reading a panel. k6 writes durations to
Prometheus in seconds, so the 267 ms round trip the summary prints is stored as `0.267`; the duration
panels therefore use the seconds unit and let Grafana scale the axis, because a millisecond label on
that value printed `0.267 ms` for a quarter of a second. And a counter nothing incremented has no
series at all, so the two panels for signals that should never occur add `or vector(0)` and read zero
rather than blank.

`tests/RotMud.Tests.Unit/Tooling/K6StackTests.cs` holds the five rules that are configuration rather
than code, each of which was a fault found by hand: both ports bound to loopback, every panel asking
the datasource the provisioning file declares, every duration panel in the unit the receiver stores,
every panel with its own id, and the world gate polled rather than read once.

### The smoke pass

`tools/smoke.sh` is the one command to run after a build. It drives `tests/k6/smoke.js` through
`tools/k6.sh --ephemeral smoke`: one session, the login exchange, `look`, `say`, and `score`, then a
clean close, with every shared check asserted, each command's frame ending in the prompt with no
trailing newline, and the `score` line naming the level. It is a liveness gate rather than a
measurement, so only the checks, the error rates, and the stalled-handshake counter gate it; a cold
start can make the first command slower than any performance ceiling without anything being wrong.

`--ephemeral` is what makes it repeatable: the server log and the k6 summary go to the temporary
directory, the database lives there too, and the trap removes all of it, so a smoke run leaves no
database, log, summary, or listener behind. It exits 99 when a check fails because `checks` is gated
at 100 %. `tools/smoke.sh --check` only verifies that k6 is installed and that every script
inspects.

The run has a wall-clock budget. `MUD_SMOKE_BUDGET` is 60 seconds by default, and the boot, the
scenario, and the teardown have to fit inside it, because a liveness check that takes a minute is
waiting on something rather than checking anything. The Release build runs first and is timed
separately (`smoke: built the host in 2s`) and is not part of the budget, since `dotnet build
RotMud.slnx` is the gate for that; a cold build would otherwise fail a release gate for the wrong
reason. A passing run ends with `smoke: passed in 9s of a 60s run budget`.

#### The release variant

`tools/smoke.sh --release` is the upgrade a deploy makes before it serves a player, and it is the
same pass against a database that went through it:

1. The database is copied with SQLite's own backup API rather than `cp`, because a live file's
   latest commits can still be in its write ahead log and the gate has to migrate the database
   rather than the tail of it. `--database P` seeds the copy from `P`; without it the copy starts
   empty and the whole shipped chain applies to it, which is what a fresh deployment does.
2. `--migrate up` applies whatever the shipped scripts add to the copy, printing what it applied.
3. `--migrate status` has to report `0 pending`, which is the same ledger-and-stamp pair the next
   boot checks. A copy that is not at the newest shipped version stops the run here.
4. The copy is counted against the source: a migration that dropped rows boots a fresh session
   happily, so `smoke: the copy holds 3 characters, 0 of them in the source` is asserted before the
   server is allowed to serve it.
5. `tools/k6.sh --database <copy> smoke` boots the server against the copy and runs the same
   scenario.

The source file is never handed to the server and never written, so pointing this at a production
backup is safe. What it does not prove is that every stored document hydrates, because the session
is transient: `AllowAnyLogin` is on so a run costs no Argon2id hash, and reading a stored character
back is what the operator's first real login does.

### The stress staircase

`stress.js` is one step: `constant-arrival-rate` at `MUD_RATE` for `MUD_DURATION`. The wrapper runs
the steps in `MUD_STRESS_STEPS` (2, 5, 10, 20, 40, 80, 160, 320 sessions a second by default) one
after another and stops at the first step that breaches a ceiling, which is what makes "the highest
rate that held" a measurement rather than an inference from a single ramp. A step that fails for a
reason other than a ceiling, a failed check or a `server.error` frame, fails the run: that is a
defect, not capacity. `k6: highest arrival rate that held the thresholds` names the result.

A step also has to have *launched* the rate it names. A `constant-arrival-rate` executor cannot start
more sessions than `MUD_MAX_VUS` (500 here) allows, and when it runs out it reports the latency of
the sessions it did start, which passes every ceiling while measuring the pool rather than the
server. So after a step inside its ceilings the wrapper reads `dropped_iterations` through
`tools/k6_gates.py stress` and stops the staircase when more than a tenth of the offered sessions
were dropped, with `k6: the harness ran out of room at <rate>/s, so the knee is at or below it`.
Ten per cent is the line because a step within the pool's reach drops a few while it scales up
(3 to 7 per cent at 80 and 320 a second here) and a step outside it drops most of what it asked for
(40 per cent at 640, 69 per cent at 1,280). Raise `MUD_MAX_VUS` to push the measurement further out;
the dropped count is printed for every step, so a report says what was actually served.

### The memory ceiling

A scenario that churns sessions must not leave the heap behind, and the first run of any shape
cannot answer that question: the managed heap grows to its working size the first time it serves a
crowd, and keeps that memory. On this machine the boot baseline is about 120 MiB, one load run
settles around 232 MiB, and an identical second run adds under a mebibyte. A gate on "settled minus
baseline" would therefore fail a healthy server for warming up.

So the gate compares two identical runs. The wrapper samples `VmRSS` every 250 ms, reports the
baseline, peak, and settled figures, and after the staircase repeats the highest rate that held for
one more step. The settled figure of that repeat must stay within `MUD_RSS_GROWTH_MB` (32 by
default) of the settled figure the first time the same rate ran with the same session count.
Anything the heap keeps on the second run is a climb; the repeat at 320 sessions a second settles
eight mebibytes below the first on this machine. The ceiling is deliberately coarse. It catches a
session object, a buffer, or a subscriber list retained per connection, while the allocation
budgets catch a small regression in a hot path.

### Environment names

The harness reads `MUD_BASE_URL`, `MUD_SCENARIO`, `MUD_SUMMARY_PATH`, `MUD_RATE`, `MUD_DURATION`,
`MUD_PREALLOCATED_VUS`, and `MUD_MAX_VUS`, and the wrapper reads `MUD_STRESS_STEPS`,
`MUD_STRESS_DURATION`, `MUD_RSS_GROWTH_MB`, and `MUD_SETTLE_SECONDS`. The `MUD_` prefix is not
cosmetic: k6 maps every environment variable named `K6_<option>` onto its options object, so a knob
called `K6_SCENARIO` or `K6_DURATION` silently replaces the scenario the script declares, and the
first version of this harness ran a single looping virtual user for exactly that reason.

k6 is AGPL-3.0-or-later as distributed by Grafana Labs. It is invoked as a separate process and
linked to nothing in this repository, and its licence is recorded in `THIRD-PARTY-NOTICES.md` with
the other test tooling. Summary and report files are build artifacts and stay out of git.
When a run fails or looks wrong, section 18 walks through the counters and the trace that answer
why.

## 11. Traits, collections, and timeouts

Every test class carries two traits. `TestLayoutTests` reads the source and fails
when either is missing, when the `Suite` value does not match the project that
holds the file, or when a file is missing from `tests/classification.json`.

| Trait | Values | Use |
| --- | --- | --- |
| `Suite` | `Unit`, `Integration`, `E2E`, `Security`, `Performance` | Run one classification without naming its project |
| `Speed` | `Fast`, `Slow` | Keep the fast loop out of the expensive classes |

`Speed` is measured rather than guessed. A class is `Slow` when its total
execution time on 2026-11-22 was at least two seconds, which today means the
Argon2 cases in Security, the probe journeys in E2E, the Roslyn compilation and
source-scan classes in Unit, and the migration runner in Integration.
`ShippedCorpusTests` is also `Slow` even though the load itself is fast,
because milestone 12.32 requires the full-corpus case to stay out of the fast
loop. A class that crosses the line is re-tagged in the same change that makes
it slow, and the layout rule keeps the tags from drifting.

Shared resources are owned by a collection, and a collection that owns a
process-wide resource is declared with `DisableParallelization = true`, so its
classes run one at a time and never beside the rest of the project.

| Project | Collection | Resource |
| --- | --- | --- |
| Unit | `LicenceScan` | The shipped licence corpus and the generated manual |
| Integration | `Sqlite` | SQLite files, the provider connection pool, temporary directories, and probe hosts |
| Integration | `LicenceScan` | The shipped help and the generated manual |
| E2E | `Kestrel` | The in-memory Kestrel host, its environment, and its database file |
| E2E | `ReplPort` | The loopback REPL listener and its port |
| Security | `Sqlite` | The database files the authentication cases seed |

`testconfig.json` in each project sets collection parallelization and the
`longRunningTestSeconds` warning; the Microsoft.Testing.Platform mode reads it in
place of the v2 `xunit.runner.json`. The deadline comes from
`Directory.Build.props`: every `RotMud.Tests.*` project passes `--timeout 2m`
through `TestingPlatformCommandLineArguments`, and the hang-dump extension writes
a managed dump of the still-running process before the run ends. A test that
hangs therefore fails the run with a summary that names it, rather than holding
the job open. Leave it on for a script or a CI run.

## 12. Coverage

`Microsoft.Testing.Extensions.CodeCoverage` is attached to every test project,
but coverage is opt-in: the extension measures only when `--coverage` is passed,
so the normal suites do not pay for instrumentation.

```bash
dotnet tool restore
tools/coverage.sh
```

The script runs the five suites with `--coverage --coverage-output-format
cobertura` into `artifacts/coverage/raw`, merges the Cobertura files with ReportGenerator, keeps
the five production assemblies, drops generated files under `obj`, and writes
`artifacts/coverage/report/Cobertura.xml` plus `index.html`. It then compares
each assembly's line and branch rate with `tools/coverage-floors.json` and exits
1 when one is below its floor or missing from the merged report.

| Assembly | Line measured | Line floor | Branch measured | Branch floor |
| --- | --- | --- | --- | --- |
| RotMud.Commands | 81.7% | 79% | 74.6% | 72% |
| RotMud.Core | 93.7% | 91% | 81.9% | 79% |
| RotMud.IO | 90.5% | 89% | 81.9% | 79% |
| RotMud.Scripting | 90.4% | 88% | 85.9% | 83% |
| RotMud.Server | 88.9% | 86% | 81.3% | 79% |

The floors sit two points below the merged coverage measured on 2026-12-01, when
the capability coverage pass closed, and every one of them is above where that
pass started. Raise a floor when coverage improves; never lower one to make a
change pass. The branch floors were re-baselined on the same date because the
instrument changed from coverlet to Microsoft Code Coverage with the move to
Microsoft.Testing.Platform; the new instrument counts each `&&` and `||` operand
and each switch arm as its own branch point, so the branch rates are lower than
coverlet reported for the same code while the line rates measured essentially
unchanged. The Performance suite contributes nothing until 12.24, which is why
the script still runs it. `artifacts/` is gitignored.

## 13. Mutation testing

Stryker.NET runs on demand or on a schedule. It is deliberately outside the
fast loop: `tools/test-all.sh` never calls it, and a full project run takes
hours because Stryker builds and tests every mutant.

```bash
dotnet tool restore
tools/mutation.sh
```

The default run mutates a curated baseline slice rather than the whole project,
so the gate finishes in about nine minutes on this machine:

| Project | Slice | Measured score | Floor |
| --- | --- | --- | --- |
| RotMud.Core | `Dice/**`, `Combat/CombatMath.cs`, `Domain/CarryLimit.cs` | 58.77% (181 killed, 71 survived, 56 no coverage) | 55% |
| RotMud.Commands | `Interp/Interpreter.cs`, `Lookup/ArgumentReader.cs`, `Lookup/KeywordResolver.cs` | 80.00% (64 killed, 14 survived, 2 no coverage) | 77% |

`tools/mutation.sh` writes `mutation-report.html` and `mutation-report.json`
under `artifacts/mutation/<project>/reports`, computes the score from the JSON,
and exits 1 when a project is below its floor in `tools/mutation-floors.json`.
The score is Stryker's: killed and timed-out mutants over killed, timed out,
survived, and no-coverage mutants, with ignored and compile-error mutants
excluded.

`tools/mutation.sh --full` mutates every file. It reports the score without
gating, because the committed floors describe the slice and a full score is not
comparable. Run it from a schedule, not from a pre-commit loop. Raise a floor
when the slice score improves; never lower one to make a change pass.

A mutation run rewrites production sources in place while it works, one mutant
at a time, and restores each afterwards. Nothing else may build during it: a
smoke, k6, or journey run started beside a mutation run compiles whatever mutant
happens to be in the tree and reports the result as a failure of the gate rather
than of the timing. Run the build-dependent gates before or after a mutation run,
never beside one.

## 14. Property-based tests

The Unit project references `FsCheck.Xunit` 3.6.0. Six property classes live under
`tests/RotMud.Tests.Unit/Properties`, one per surface: flags, dice, currency,
keywords, ANSI, and the area lexer. They carry the usual `Suite=Unit` and
`Speed=Fast` traits, so they run with the Unit suite and with the fast filter.

```bash
tools/test-unit.sh --filter "FullyQualifiedName~RotMud.Tests.Unit.Properties"
```

Every generator is bounded so a counterexample stays readable and shrinking is
cheap. `Bounded.Word` produces 1 to 8 lowercase letters, `Bounded.Text` draws at
most 24 characters from a small alphabet, and the numeric properties use ranges
such as 0 to 1,000,000 that cannot overflow the arithmetic under test. FsCheck
shrinks a failing case by default and prints the replay coordinates, for example
`Replay directly at failing step with (14758395079959569458,815831723725862729,3)`.
Paste those into `[Property(Replay = "...")]` to reproduce one case.

A counterexample becomes a regression case. The first run of these properties
found that an empty flag expression is rejected rather than parsed as zero; that
behaviour was already pinned by `FlagParserTests.TryParse_RejectsMalformedExpressions`,
and the generator was bounded to a non-empty set so the property states the real
contract. A counterexample that exposes an engine fault is fixed in the engine and
pinned with a `[Fact]` in the owning class.

## 15. Fuzzing

`SharpFuzz` 2.3.0 drives the targets and `SharpFuzz.CommandLine` 2.3.0 instruments an assembly for
AFL; both are in `.config/dotnet-tools.json`. The command-line tool ships net8.0, net9.0, and
net10.0 assets, so the manifest sets `rollForward: true` and it runs on the .NET 11 runtime
without a fallback harness. The console project at `tests/RotMud.Fuzz` calls
`Fuzzer.LibFuzzer.Run`, which falls back to single-input mode when its first argument is a file.

The targets live in `RotMud.TestKit.Fuzzing.FuzzTargets`, so the harness and the Security suite
drive exactly the same code:

| Target | Entry point | Malformed input |
| --- | --- | --- |
| `AreaLoader` | `AreaLoader.Load(text, "fuzz.are")` | `AreaFormatException` is expected |
| `AreaSpanLexer` | a token scan over the lexer methods | `AreaFormatException` is expected |
| `FlagParser` | `FlagParser.TryParse` | returns false |
| `CommandInput` | `Canonicalize` into a 254-character buffer | returns a result |
| `ControlMessage` | `ControlMessageReader.TryRead` | returns `Malformed` or `TooLarge` |

```bash
tools/fuzz.sh
FUZZ_ITERATIONS=10000 FUZZ_SEED=2 tools/fuzz.sh
FUZZ_AFL_SECONDS=60 tools/fuzz.sh
```

The default seeded pass needs no AFL: it replays and mutates every committed corpus file, feeds
2,000 random inputs of up to 8 KiB to every target, and checks that an 8 KiB input allocates less
than 2 MiB. `FUZZ_ITERATIONS` and `FUZZ_SEED` make the pass reproducible. `FUZZ_AFL_SECONDS` adds
an AFL run when `afl-fuzz` is installed; without it the script says so and exits nonzero, because a
requested fuzzing run that did not happen is not a pass. Crash files are written to
`artifacts/fuzz/crashes`.

The corpus at `tests/RotMud.Tests.Security/Fuzz/Corpus` is the regression set. `CorpusTests`
replays every file through every target and asserts the allocation bound, so a crash becomes a
permanent case as soon as its bytes are copied in. Never delete a corpus file.

The first seeded run found a real crash: a control frame whose `client` string ended in a
truncated UTF-8 sequence made `Utf8JsonReader.GetString` throw `InvalidOperationException`, which
the reader did not catch. `ControlMessageReader` now rejects invalid UTF-8 with `Utf8.IsValid`
before parsing, `LimitsTests.RejectsATruncatedUtf8String` pins it, and the exact
bytes are `Fuzz/Corpus/control-invalid-utf8.json`.

## 16. Browser journeys

The client in `src/RotMud.Server/wwwroot` is the only code the other classifications do not
execute, so it has its own end-to-end classes, all under `tests/RotMud.Tests.E2E/Journeys`. They load
the served page in Chromium through Playwright and assert on xterm's buffer, which is the same text
and colour a player sees rather than a screenshot of it. `BrowserJourney` is the shared fixture: it
opens the page, waits for a state or a line, logs in, submits a command, and reads the buffer, so a
journey is only its own steps.

Playwright ships the driver in the NuGet package and the browser separately:

```bash
tools/playwright-install.sh          # chromium and its headless shell, once per machine
tools/playwright-install.sh --check  # non-zero when the browser is missing
```

`Microsoft.Playwright` and `Microsoft.Playwright.Xunit` are pinned in the E2E project. The install
script builds that project, then runs the bundled driver with the Node binary beside it, so
`pwsh` is not required. The browser lands in the usual cache (`~/.cache/ms-playwright` on Linux,
`PLAYWRIGHT_BROWSERS_PATH` if it is set).

`BrowserFactAttribute` decides at discovery whether a browser is installed and, when it is not,
marks the journeys skipped with the command that fixes it. A checkout without the browser keeps
`dotnet test` green and says what to run; it does not pass an untested client.

`BrowserFixtureBase` boots the real application through `ServerComposition` on Kestrel at
`http://127.0.0.1:0`, serving `wwwroot` and `/ws` with the shipped areas, and launches one headless
Chromium for the class. Two hosts come out of it: `BrowserFixture` keeps the transient development
login, so a journey names a character and plays without touching the store, and
`StoredLoginBrowserFixture` keeps the stored authenticator, which is what a journey that walks the
creation states or reads a row back after a relog needs. The `Browser` collection is serialized,
because a browser and a listening socket competing for the same cores make a latency-shaped failure
point at whichever case drew the short straw.

The REPL has a journey of its own, `Journeys/ReplJourneyTests`, over the kit's
`ReplSessionHarness`: one operator session that signs in, evaluates, carries a variable, reads the
world, survives a fault, and leaves. `ReplServerTests` covers one behaviour per connection, which is
what a behavioural test should do; the journey exists because the state carried between two
submissions is the part that breaks.

| Journey | What it pins |
| --- | --- |
| `ShellLoadsConnectsAndShowsTheBanner` | Every resource is 200, the socket reaches `online`, the licence banner arrives, and the login prompt ends the active line |
| `PasswordIsMaskedAndThePromptEndsTheActiveLine` | The typed password never enters the buffer, and the cursor sits one cell past the prompt |
| `AnsiColourReachesTheScreen` | At least three foreground colours survive the SGR transform into the cells |
| `PagerAdvancesOnABlankLineAndQuitsOnAWord` | Enter on a blank line asks for the next page, and a word cancels the rest so the next command reaches the interpreter |
| `ResizeRefitsTheTerminal` | A narrower window shrinks the grid and the terminal stays inside the viewport |
| `ReconnectRestoresTheLoginPrompt` | `disconnect` and `reconnect` swap the controls, and the new session's prompt arrives at the cursor |
| `MobileViewportKeepsTheTerminalUsable` | A 390x844 touch viewport does not scroll sideways, keeps a usable grid, and can log in |
| `CharacterCreationTests` | Every creation state answers a prompt in the client, the sheet reads back the class and sex chosen, and the character returns after `quit` |
| `PlayAndSaveTests` | A title set in the client, saved and relogged, is read back by the next session, and a refused command leaves the session playing |
| `ReplJourneyTests` | One operator session signs in on an ephemeral port, keeps a variable, reads the world, survives a fault, and leaves; a refusal costs the attempt, not the listener |

The pager journey is also the regression test for a client defect it found: `submit()` used to drop
a completed blank line, so Enter did nothing at the pager and the only way forward was to type a
space. The client now sends the blank line when the socket is open, and never queues one for a
socket that is still opening, because an empty name closes the new session.

Two things a journey has learned the hard way, both recorded because the next one will meet them:

- A prompt is a player preference, and a fresh `Character` sits at `POS_DEAD`. A seeded row without
  `CommFlags.Prompt` never draws the line a journey waits on, and one built from a default
  `Character` logs in dead, where `quit` answers "You're not DEAD yet.".
- `quit` normally arrives as the farewell line and a normal close, and on a loaded machine the
  client can instead see the socket go without one and start its reconnect. A journey that only
  needs the session to have ended waits for either (`WaitForSessionEndAsync`), and one that means to
  pin the polite path belongs in `CloseHandshakeTests` instead.

The browser cache, the driver, and `playwright.ps1` are build output and stay out of git.

## 17. Security and hygiene gates

`tools/security-check.sh` is the local gate that is not a test suite: four checks that have each
failed somewhere in this project's history, run in order with a summary at the end, so one run
reports all of them.

| Check | Command | Fails when |
| --- | --- | --- |
| Vulnerable packages | `dotnet list RotMud.slnx package --vulnerable --include-transitive --format json` | a direct or transitive dependency carries an advisory, the audit source cannot be read, or the audit runs with no source at all |
| Formatting | `dotnet format RotMud.slnx --verify-no-changes --no-restore` | the formatter would change a file |
| Secrets | `gitleaks detect --no-banner --redact --exit-code 1 --source .` | gitleaks is installed and reports a finding; the check is skipped, and says so, when it is not |
| Tests | `dotnet test --solution RotMud.slnx` | the suite fails, or a test stops responding long enough for the hang-dump extension to end the run |

The audit is parsed rather than trusted to the exit code, because `dotnet list package` exits 0 even
when it found something. One advisory is enough, and the line names the project, package, version,
severity, and advisory URL. A production project treats warnings as errors, so NuGet's own audit
turns an advisory into a restore error before `dotnet list` runs; the check recognises `NU1901` to
`NU1904` in the restore log and fails with that instead of a bare restore failure.

The parsing itself is `tools/package_audit.py`, which exits 0 for a clean audit, 1 for an advisory,
and 2 for an audit that could not answer, and the script reads those three codes. It is a program of
its own so the gate has cases: `PackageAuditTests` feeds it committed JSON for each code, including
the "no advisory source" case a booted check has to treat as a failure rather than a pass. That
suite also asserts the script is the one the check calls, so a second copy of the parsing cannot
creep back into the shell, and that every `PackageReference` in the tree names an exact version.

The test check is what makes the hang deadline written in `Directory.Build.props` a gate. The
hang-dump extension reports `Hang dump timeout` when it ends a run, and the script names that case
rather than reporting an ordinary failure, because a hang is the failure mode a wall-clock timeout
on the job would otherwise hide.

```bash
tools/security-check.sh                 # all four checks
tools/security-check.sh --fast          # skip the suite, for the local loop
tools/security-check.sh --no-secrets    # skip gitleaks, which scans the whole tree
tools/security-check.sh -- --timeout 10s --filter "FullyQualifiedName~SomeTests"
```

Everything after `--` goes to `dotnet test`, which is how a filtered run or a shorter deadline is
driven while iterating. Reports land in `artifacts/security`: the audit JSON, the formatter output,
the gitleaks output, and the test log.

The four checks also run as the `rotmud: security check` editor task. They are not part of
`tools/test-all.sh`, because the package audit needs the advisory source and the whole run takes
about three and a half minutes.

## 18. Diagnosing a failed load or stress run

The k6 scenarios in section 10 say *that* a run went wrong. They cannot say whether the server was
busy, waiting, collecting, or blocked, because k6 only sees the far end of the socket. Operator
tools answer that from inside the process: `dotnet-counters` for the numbers over time,
`dotnet-trace` for where the time went, and `dotnet-gcdump` for what the heap is holding. They
attach to a live process, so they are installed by the operator rather than vendored with the
repository.

```bash
dotnet tool install --global dotnet-counters   # 10.0.750501 or later
dotnet tool install --global dotnet-trace      # same version family
```

The rest of this section is one worked diagnosis from a real run, in the order the questions come.

### Step 1: read the k6 summary before attaching anything

| Field | What it says | Where to go next |
| --- | --- | --- |
| `command round trip p95` and `p99` | The pulse floor plus the queue behind it. On an idle server this sits at 250 to 275 ms, because a command waits for the next pulse before it runs at all | Near the floor with a low error rate means the server was not the problem. Twice the floor or more means it was |
| `login p95` | One pulse wait plus the login path. With the transient development login there is no hash, so this is the same floor | A login far above the command p95 points at the login states, the database, or a stalled listener |
| `connection errors` | The socket never opened, or the close never completed | `kestrel.queued_connections` and the server log |
| `command errors` | A command never produced a prompt within 20 s | `login_timeouts`, then the trace: the pulse loop may be blocked |
| `checks` | The protocol facts: hello, state walk, masking, prompt, close | A drop below 100 % names the fact that broke, and the latency numbers are not worth reading until it is fixed |
| `baseline`, `peak`, and `settled` RSS | The wrapper samples `VmRSS`; the stress repeat compares two identical runs | A climb across identical runs is the memory gate; `gc-heap-size` says whether it is managed |
| `capacity reached at N/s` | The staircase stopped because a ceiling was crossed with every check passing | Capacity, not a defect. The trace confirms where the time went |

The stress staircase is also the memory gate: it repeats the highest rate that held and compares
the settled RSS of the two identical runs. A climb there is the one memory result that is not
explained by the first run's warm-up.

### Step 2: a counters session over a load plateau

Boot a server you own, so the process outlives one scenario and you can attach between them:

```bash
ASPNETCORE_ENVIRONMENT=Development RotMud__AllowAnyLogin=true \
RotMud__DatabasePath=/tmp/rotmud-diagnose.db Logging__File__Enabled=false \
    dotnet src/RotMud.Server/bin/Release/net11.0/RotMud.Server.dll --urls http://127.0.0.1:5631 &

pid=$(ss -ltnp | grep ':5631' | sed -E 's/.*pid=([0-9]+).*/\1/')
dotnet-counters ps | grep RotMud.Server
```

`dotnet-counters ps` lists the process by its command line, which is how you find the server
`tools/k6.sh` started when you do not have the PID. Then record the run:

```bash
mkdir -p artifacts/k6

dotnet-counters collect --process-id "$pid" \
    --counters 'System.Runtime[cpu-usage,working-set,gc-heap-size,alloc-rate,gen-2-gc-count,threadpool-queue-length],Microsoft.AspNetCore.Server.Kestrel' \
    --refresh-interval 1 --format csv --output artifacts/k6/counters.csv \
    --duration 00:02:00 &

MUD_BASE_URL=ws://127.0.0.1:5631/ws k6 run tests/k6/load.js
```

The counter filter takes `Provider[counter,counter]` for the runtime and a whole provider for
Kestrel, because the connection instruments are named per meter and the provider form is the one
that emits them. The CSV columns are `Timestamp,Provider,Counter Name,Counter Type,Mean/Increment`;
the last column is a rate for instruments like `alloc-rate` and a total for instruments like
`gc-heap-size`.

What a healthy 200-session plateau looked like on this 8-core machine, with 67,400 commands at 402
per second and p95 at 269 ms:

| Counter | Observed | Reading |
| --- | --- | --- |
| `CPU Usage (%)` | 0.06 to 3.43, median under 1 | Percent of the whole machine, so under a third of one core. The server was not CPU-bound |
| `Working Set (MB)` | 266 to 273 | A long-lived server that had already served thousands of sessions; compare with the wrapper's own samples, not with a fresh boot |
| `GC Heap Size (MB)` | 69 to 127 | Managed heap, well under the working set, as expected with pooled buffers outside it |
| `Allocation Rate (B / 1 sec)` | 0.2 to 4.5 MB/s | The steady state the allocation budgets pin; a jump here is the hot path regressing |
| `Gen 2 GC Count` | 0 | No full collections during the plateau |
| `ThreadPool Queue Length` | 0, with a brief 37 at ramp | Work is picked up promptly. A sustained queue means something on the pool blocks |
| `kestrel.upgraded_connections` | 43 at 40 logins/s, `queued_connections` 0 | Every upgrade was accepted, and the concurrency matched the arrival rate |

Read those seven together. High CPU with a queue means the server is behind. Low CPU with a
climbing queue means something blocks a thread. Low CPU, an empty queue, and p95 at the pulse
floor means the server kept up, and the failure is elsewhere (k6, the network, or a check that
failed for a protocol reason).

### Step 3: a trace session on the same run

```bash
dotnet-trace collect --process-id "$pid" --profile dotnet-sampled-thread-time \
    --duration 00:00:20 --output artifacts/k6/cpu.nettrace

dotnet-trace report artifacts/k6/cpu.nettrace topN -n 15
```

`dotnet-sampled-thread-time` samples every managed thread at about 100 Hz, which is the profile
that applies to `collect` on Linux; `cpu-sampling` is a `collect-linux` profile and is rejected
here. From a 12-second step at 320 logins and 515 commands a second, the report opened with:

```
Top 15 Functions (Exclusive)                            Inclusive   Exclusive
1.  LowLevelLifoSemaphore.WaitForSignal(int32)            54.9%       54.89%
2.  WaitHandle.WaitOneNoCheck(...)                        13.9%       13.91%
3.  Missing Symbol                                         4.9%        4.92%
4.  Watcher!Interop+Sys.Read(...)                          4.6%        4.64%
5.  Monitor.Wait(class System.Object,int32)                4.6%        4.64%
...
11. SocketPal.SysSend(...)                                 0.3%        0.26%
12. MudWorld.MatchesMobileKeyword(...)                     0.2%        0.23%
```

That is the expected shape of a healthy server, not a broken one. The pulse loop does its work in
bursts once every 250 ms on one thread, so a 100 Hz sampler over every thread spends almost all its
samples in the thread pool's idle waits and finds the game code at a fraction of a percent. Two
things follow:

- `Missing Symbol` is framework code without a symbol file. It is normal and not worth chasing.
- The game methods are the *difference* between a healthy trace and a bad one. If
  `Interpreter`, `PromptWriter`, `AnsiParser`, or the serializer climbs into the top rows while p95
  is above twice the floor, the pulse thread is the bottleneck and the trace names the method.

When the top rows are not enough, convert the trace into a flamegraph and read the call tree
instead of the flat list:

```bash
dotnet-trace convert artifacts/k6/cpu.nettrace --format speedscope
```

The result opens in <https://www.speedscope.app>. A flamegraph makes the burst structure visible:
the pulse thread's 250 ms slices are narrow columns, and the width of the frames inside them is the
actual per-pulse cost.

### Step 4: when the heap is the suspect

The memory gate is `VmRSS`, which cannot say what is on the managed heap. When `GC Heap Size`
climbs with `Allocation Rate`, or the staircase's repeat shows a climb, one heap dump names the
types:

```bash
dotnet tool install --global dotnet-gcdump
dotnet-gcdump collect --process-id "$pid" --output artifacts/k6/heap.gcdump
dotnet-gcdump report artifacts/k6/heap.gcdump
```

After the load run on this machine, the report opened with:

```
     27,888,706  GC Heap bytes
        193,282  GC Heap objects

   Object Bytes     Count  Type
        202,080          1  Entry<System.Int32,RotMud.Core.Domain.Room>[] ...
         60,572          1  System.String ...
         46,368          1  Entry<System.Int32,RotMud.Core.Domain.ObjectData>[] ...
```

That is the shape of a healthy server: the largest objects are the world indexes the boot built
once, and the object count is a few hundred thousand. A type whose count grows with the number of
sessions served rather than the number in play is the retained-per-session leak the staircase gate
exists to catch. The collector warns that it falls back to lossy buffering, so treat the dump as a
pointer to the type, not as proof of the total.

### Step 5: match the shape to the tool that fixes it

| Shape | Meaning | Tool |
| --- | --- | --- |
| p95 at the pulse floor, low CPU, empty queue | The server kept up; look at k6, the network, or a failed check | The `checks` line and the k6 summary panel |
| p95 climbing with sessions, CPU high, queue empty | The pulse loop cannot finish its work inside 250 ms | The trace, then the per-command trend that is worst |
| p95 climbing with sessions, queue length sustained | A thread pool worker is blocked, which in this server means a synchronous database or file call | `dotnet-trace`, then the call tree around the block |
| `Allocation Rate` climbing, `Gen 2 GC Count` non-zero, heap growing | A hot path started allocating | `tools/test-perf.sh`, whose allocation budgets and benchmark comparer pin the four paths |
| Working set climbing across two identical stress steps | Something retains memory per session | The staircase repeat, then the heap dump in step 4 |
| `connection errors` above zero with `queued_connections` at zero | The listener refused or reset before the upgrade | The server log; check the ban list and the origin policy |

`dotnet-counters` and `dotnet-trace` attach to a process the smoke pass stops, so diagnose against
a server you booted yourself and stop it when the session is done:

```bash
kill -TERM "$pid"
rm -f /tmp/rotmud-diagnose.db /tmp/rotmud-diagnose.db-wal /tmp/rotmud-diagnose.db-shm
```

## 19. Regression goldens

A golden is a whole document, committed, that the suite reproduces and compares exactly. It catches
the change no behaviour case names: a field added to a save document, an SGR code that shifts by
one, a section the area writer reorders, a prompt token that loses a space. `tests/golden` holds six
families and `RegressionGoldenTests` owns every case.

| Family | File | Subject |
| --- | --- | --- |
| Characters | `characters/rich.json`, `characters/fresh.json` | `CharacterSaveData` of a levelled character wearing a vest and carrying a pack with a loaf in it, and of a new character |
| Areas | `areas/fixture.are` | `tests/fixtures/area/test.are` loaded by `AreaLoader` and written back by `AreaWriter`, so the load and the write are pinned together |
| Prompts | `prompts/default.txt`, `prompts/afk.txt`, `prompts/coloured.txt`, `prompts/mortal-tokens.txt`, `prompts/immortal-tokens.txt` | the prompt output exactly, down to the `\r\n` break ROT writes before the first output and the missing trailing break |
| ANSI | `ansi/colours.txt` | one row per case: the source, then the transform |
| Commands | `commands/command-table.txt` | every `CommandTable` row in order with its position, level, tier, log, and show flags |
| Help | `help/index.txt` | the keyword index a boot builds from `help.are` and `content/licensing.are` |

Rules the suite follows:

- Compare exactly, report the first difference. The failure names the file, the line, both sides,
  and the lines either side of it. A line count alone would not say what changed.
- Line endings are normalised before the comparison, so a checkout with CRLF does not fail the
  suite. The byte-level contract for a prompt's missing break is `PromptByteTests`' job; the goldens
  are about the text.
- Write what a reviewer can read. The stored character document is one line of JSON, so the golden
  is the same document with the context's own options and indentation on; `ansi/colours.txt` writes
  the escape byte as `\e` and a backslash as `\\`, so an SGR change is visible in a text diff. Both
  choices are stated in the case that produces the file.
- No orphans, either way round. `EveryGoldenFileHasASubject` compares the directory against the
  subject table in the test, so a file with no case and a case with no file both fail.

To accept a deliberate change, run the suite once with the refresh variable, read the diff, and
commit the rewritten files:

```bash
ROTMUD_GOLDEN_REFRESH=1 dotnet test --project tests/RotMud.Tests.Unit/RotMud.Tests.Unit.csproj \
  --filter "FullyQualifiedName~RegressionGoldenTests"
git diff --stat tests/golden
```

The variable rewrites every golden it compares and leaves the case passing, so the review is the
diff rather than the run. It is a release-time tool, not a way to make a red run green: a golden is
the output somebody decided was correct.

### The bug ledger map

`LedgerMapTests` ties each closed Phase 11 entry to the case that would fail if the defect came
back. The map is written out in the class rather than parsed from the roadmap's prose, because a
sentence can name a file, a constant, or a group of cases, and only a reader can say which one is the
guard. Three rules keep it honest:

- `TheMapCoversExactlyTheEntriesInTheLedger` reads the `- [x] **11.N**` headings out of
  `ROADMAP.md`, so a new entry with no mapping and a deleted entry with a stale mapping both fail.
- `EveryEntryNamesOneOfItsGuards` requires the entry's own text to name at least one of its mapped
  cases, so the map cannot invent a guard the ledger never claimed.
- `EveryMappedCaseExists` reads the method names declared under `tests/`, every project included, so
  a renamed or deleted case fails here rather than leaving a mapping that reads as coverage. It is a
  scan rather than a reflection because a guard belongs to whichever classification the fault showed
  up in: the ledger's last five entries were harness faults, watched by E2E journeys and a
  Performance gate case, and no single assembly holds them all.

## 20. Terminal journeys

`tools/ws-journey.sh` drives one session through the real endpoint with a client in a separate
process and keeps what crossed the socket as a transcript a person can read. The other end-to-end
probes are blind in different places: the xUnit transport tests share the process, the k6 scenarios
measure rather than narrate, and the browser journeys assert on xterm's buffer rather than on frames.

```bash
tools/ws-journey.sh            # run it, keeping the transcript and the server log
tools/ws-journey.sh --check    # print the websocat version and parse the step file, no server
```

A run boots the host on an ephemeral port with a temporary database and `AllowAnyLogin`, waits for
`/healthz`, drives `tests/ws/journey.steps`, then stops the host with SIGTERM. Three files land in
`artifacts/ws`: `transcript.log` (everything the client received), `server.log`, and `client.log`
(stderr, so it is empty on a clean run). `MUD_WS_WAIT` is the seconds a pattern gets, 15 by default.

### The step file

`tests/ws/journey.steps` is an ordered list, one `send:` or one `wait:` per line:

- `send: <text>` writes one frame. A payload beginning with `@BIN@` goes out as a binary frame with
  the prefix stripped, which is how the `client.hello` control frame leaves. A `send:` with no
  payload is the blank line the pager advances on.
- `wait: <regex>` is an extended regular expression that has to appear before the deadline.

The driver resumes reading after the text that matched, not after the end of the file, so two
patterns in one frame are two waits. That matters from the first second: the licence banner and the
name prompt arrive in the same frame, and a cursor that jumped to the end of the transcript would
swallow the second. A failed wait ends the journey, because the remaining steps would only fail the
same way.

The journey narrates the whole protocol: the binary `server.hello` with protocol 1 and `maxLine`
254, the `server.state` walk from `get-name` to `get-old-password` to `playing`, `server.echo` with
`mask: true` and then `mask: false`, the licence banner, the name and password prompts,
`Welcome, `, a prompt after every command, `look`, `say`, and `score`, the pager advancing on a
blank line and a word cancelling it, and a `server.error` with `line-too-long` from a 300-character
line. Two facts are named in the step file's header as out of scope: the prompt's missing trailing
newline, which this transport cannot show because the client terminates what it receives, and the
room's contents, because mobiles wander.

### The mechanism

One connection carries both frame types. `websocat --text --binary-prefix='@BIN@'` sends a line
that starts with the prefix as a binary frame with the prefix stripped, and writes every binary
frame it receives back with the prefix, so JSON control frames and game text are distinguishable in
one file. A FIFO on the client's stdin, with the write end held open by the driver, keeps the socket
alive while the driver polls the transcript; closing the write end closes the WebSocket with 1000,
which the server logs as `closed with 1000` and which the run asserts.

A run exits nonzero when the client is missing, when a `wait:` pattern never appears, when the
client exits nonzero, when the server does not stop within 30 seconds of SIGTERM, when it stops with
a nonzero status, or when the 1000 close never reached the log. The client is `WEBSOCAT` if that
variable is set, which is how the missing-client path is exercised.

Two behaviours worth knowing before editing the steps: `help` prints its command table as one long
line, so it does not page, and `help colours` is 49 lines and does; and a `line-too-long` refusal
carries no prompt, because nothing was written that could have moved the cursor, so the proof that
the session survived is that the next command still answers.

### The REPL journey

`tools/repl-journey.sh` drives the optional sidecar REPL, where the thing an operator does cannot be
reproduced in process: paste C# into a prompt that spans lines and read the result. `expect` is not
installed here, so the client is `socat` with `EXEC,pty`, which gives the sidecar a real terminal
and writes the transcript:

```bash
tools/repl-journey.sh            # run it, keeping artifacts/repl/sidecar.log
tools/repl-journey.sh --check    # print the client tools found and parse the step file, no process
```

`tests/repl/journey.steps` has four directives: `session: <name>` opens a sidecar process and names
its transcript, `send:` writes a line, `wait:` is an extended regular expression, and `close:`
closes the session's input and requires the client to exit 0. `@rooms@` is the room total read
from `docs/items/areas.csv`, so the sidecar world's answer is checked against the table the
repository keeps in step with the corpus rather than against a number written down twice. A
pattern ends in `[[:space:]]*` where the pty has turned the sidecar's line break into a carriage
return.

The journey starts `RotMud.Scripting.Sidecar --interactive`, waits for the banner and prompt, and
drives `2 + 2`, `Self!.Name`, `World.Rooms.Count`, a submission that opens a brace on its own line
and draws the `... ` continuation, a compile error the session survives, `:help`, and `:quit`. It
does not boot the main app or wait on a port: the sidecar process exits with the session. The
in-process REPL protocol remains covered by `ReplServerTests` against the JIT-only
`RotMud.Server.Repl` library.

## Related

- [Operations runbook](../operations/runbook.md)
- [Area file specification](../formats/area-file-spec.md)
