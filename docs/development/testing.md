# Testing and Benchmarking

**Status:** Reference. The suite covers ingestion, the engine, commands,
persistence, transport, and the static site, and it is deterministic and
wall-clock free. Checked against the port on 2026-11-04.

## 1. Projects and packages

| Item | Value |
| --- | --- |
| Test framework | xUnit 2.9.3 |
| Runner | `xunit.runner.visualstudio` 3.1.4 |
| Test SDK | `Microsoft.NET.Test.Sdk` 17.14.1 |
| Coverage | `coverlet.collector` 6.0.4 |
| Test host | `Microsoft.AspNetCore.Mvc.Testing` 10.0.10 |
| Test project | `tests/RotMud.Tests` |
| References | Core, IO, Commands, Scripting, Server |
| Benchmarks | `benchmarks/RotMud.Benchmarks`, BenchmarkDotNet 0.15.8 |

## 2. Running tests

```bash
dotnet test tests/RotMud.Tests/RotMud.Tests.csproj
```

Filter by class or name:

```bash
dotnet test --filter "FullyQualifiedName~AreaLoaderTests"
dotnet test --filter "FullyQualifiedName~FlagParserTests"
```

Build first, then test without rebuilding:

```bash
dotnet build RotMud.slnx
dotnet test tests/RotMud.Tests/RotMud.Tests.csproj --no-build
```

The VS Code tasks `rotmud: test` and `rotmud: verify` wrap these commands.

## 3. Test layers

| Layer | Scope | Examples |
| --- | --- | --- |
| Unit | Pure functions and structs | Dice parsing, flag parsing, currency, `is_name`, ANSI transform |
| Parser | Area grammar per section | `#MOBILES`, `#OBJECTS`, `#ROOMS`, resets, doors, lookup tables |
| Corpus | Every shipped `.are` file | Full `area.lst` load with counts and no exceptions |
| Domain | Cyclic graph, vitals, stun, world indexes | Safe traversal, GC of cycles, cap clamping, action queue bounds |
| Integration | Loop, channels, boot assembly | `GameLoop.Step()`, `ConnectionChannel`, full corpus `WorldAssembler.Run` |
| Probe | Live server behavior | `WebApplicationFactory<Program>` plus `WebSocketClient` over the real pipeline |

What each class pins, layer by layer, is in [the test inventory](test-inventory.md).
Search that page for a class name before writing a case, because most surfaces
already have one and the row says which behaviours are already pinned.

## 4. Determinism rules

- Never read wall-clock time in a test or in code under test. Inject a clock or
  drive the loop with a fake timer.
- Never use `Random.Shared` in tests that assert exact outcomes. Inject a
  seeded `Random` or a small deterministic source.
- A command test gets its generator from `CommandFixtures.Run`, whose fourth
  argument is the `Random` the `CommandContext` rolls from. Leave it out and the
  context falls back to `Random.Shared`, which is only safe when the command
  under test does not roll, or rolls against a zero skill.
- The percentage triggers are the case that catches people. `Roll.Percent`
  answers 1 to 100 and `Triggers.Percent` fires only when the roll is below the
  binding's phrase, so a phrase of 100 fires 99 times in 100 in the source too.
  `MobProgTriggerTests` scripts its generator to a roll of 1 for exactly that
  reason and pins the edge separately in
  `APhraseOfOneHundredStillMissesOnARollOfOneHundred`.
- Never depend on hash-set or dictionary enumeration order for assertions.
- Use `[Theory]` with `InlineData` for the letter and number tables rather than
  looping inside one test.
- Assert exact bytes for ANSI output, not normalized strings.

The production hot path must stay allocation-free. Add a test that measures
allocations with `GC.GetAllocatedBytesForCurrentThread` where the contract
matters, and pair it with a benchmark for statistical confidence.

## 5. Corpus test

Milestone 1.7 is implemented by `AreaLoaderFullCorpusTests`:

1. Read `ROT1_4Src/area/area.lst` and stop at the `$` terminator.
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
dotnet test tests/RotMud.Tests/RotMud.Tests.csproj \
  --filter "FullyQualifiedName~AreaLoaderFullCorpusTests"
```

Run it in CI too. It is the cheapest guard against a loader regression.

## 6. Security tests

- Salt generation uses `RandomNumberGenerator`, never `System.Random`.
- Argon2id roundtrip: hash, verify true, verify false for a wrong password.
- Parameter rehash on login when policy changes.
- Constant-time comparison used for tokens and hashes.
- Password values never appear in log output.
- Fuzzed area input does not throw unhandled exceptions or allocate unbounded
  strings.

## 7. Benchmarks

Run the full harness in Release:

```bash
dotnet run -c Release --project benchmarks/RotMud.Benchmarks
```

Quick smoke, no interactive prompt:

```bash
dotnet run -c Release --project benchmarks/RotMud.Benchmarks -- --filter "*" --job dry
```

The harness uses `BenchmarkSwitcher` so `--filter` and `--job` are forwarded.
When no arguments are passed it injects `--filter *`, because the switcher
otherwise prompts.

`WordScanBenchmarks` is a scaffold benchmark. It compares a span word scan with
`string.Split` and must report 0 B allocated on the span path. The real lexer
and dice benchmarks live beside it in the same project.

Benchmark rules:

- Always Release. Debug numbers are meaningless for this code.
- Close other work on the machine. The harness reports environment details in
  every run.
- Compare allocations, not just mean time. A zero-allocation lower-Big-O path
  is the target.
- Keep individual benchmarks small and single-purpose. Do not benchmark a whole
  command dispatcher in one method.
- Use `[MemoryDiagnoser]` and a baseline method.

## 8. Continuous integration

Milestone 0.9 is still open, so CI is a documented intent rather than a running
workflow. The workflow to add on push and pull request:

1. `dotnet restore`
2. `dotnet build RotMud.slnx -c Release`
3. `dotnet test tests/RotMud.Tests/RotMud.Tests.csproj -c Release`
4. Corpus test as part of the suite
5. Publish test results and coverage

Do not run benchmarks in CI. Runner variance makes them noise; run them on a
quiet machine and commit the report artifact instead.

## Related

- [Operations runbook](../operations/runbook.md)
- [Area file specification](../formats/area-file-spec.md)
