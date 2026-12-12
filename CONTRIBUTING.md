# Contributing to RotMud

RotMud is a C# port of the RoT 1.4 MUD engine, and the original C source in
`rot14-src/` is the specification. This page is written for a C# developer who has
never read a MUD codebase. Read [ARCHITECTURE.md](ARCHITECTURE.md) first for the
solution layout and the pulse loop, then come back here for the rules a change
must satisfy, the recipes you will need first, and the gates to run.

[.github/copilot-instructions.md](.github/copilot-instructions.md) carries the same
rules in the form an AI assistant reads.

## 1. Start here

You need the .NET 11 SDK, which `global.json` pins. Python 3 drives the table
generators and the load-test gates, and Grafana k6 is needed only for the load
tests. Build and run:

```bash
dotnet build RotMud.slnx
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

Read the `Now listening on:` line at boot. That URL serves the browser client, the WebSocket
endpoint, and `/healthz`. [The quickstart](docs/quickstart.md) walks the first login, and
[build, test, run, and publish](docs/development/build-and-run.md) has every other route: profiles,
Release, the built DLL, `--headless`, and `--migrate`.

## 2. The three rules

Everything else on this page follows from these.

### 2.1 Only the pulse loop touches the world

The world is one cyclic object graph, and exactly one thread may mutate it. The
loop runs at 4 pulses per second in
[GameLoop](src/RotMud.Server/Loop/GameLoop.cs): it drains queued actions, runs at
most one command per connection, runs the timed phases, and flushes output.

- Never mutate a character, room, or object from a socket reader, a background
  worker, or the evaluator. Post the work with `MudWorld.EnqueueAction`, or hand
  the result of a `ValueTask` back through the queue.
- Never make a gameplay method `async`, and never block the loop on I/O.
- Do not add a second world thread or a per-area shard. A new timed behavior is
  an `IPulseHandler` with a `PulsePhase`, sorted into the existing order.
- Connection input arrives on a per-connection `Channel<string>`; the pulse step
  drains it. Do not read a socket from the loop.

### 2.2 Hot paths do not allocate

Combat, movement, the affects tick, command dispatch, `.are` parsing, and frame
writing do not allocate, because they run hundreds of times a second.

- Slice text with `ReadOnlySpan<char>` and `ref struct` scanners such as
  `AreaSpanLexer`, never `Substring`, `Split`, `Replace`, or `Regex`.
- Use `stackalloc` for bounded scratch buffers, `SearchValues<char>` for
  character sets, and `ValueTask` at socket and I/O seams.
- Do not box, do not use LINQ in the loop, and do not interpolate strings to log
  on a hot path.
- If an allocation is genuinely unavoidable, measure it with
  `dotnet run -c Release --project benchmarks/RotMud.Benchmarks` and say why in
  the commit message.

`AllocationBudgetTests` and `ArchitectureTests` fail the build when that slips.
[ARCHITECTURE.md](ARCHITECTURE.md#5-zero-allocation-on-hot-paths) has the full
list and the enforcement.

### 2.3 `rot14-src` is the specification

The port reproduces RoT behavior, including the parts that look wrong: a message
sent in a particular order, a prompt with no trailing newline, a table row that
makes `qui` unreachable. Before changing behavior, find the C function, read it,
and cite the file and line in the commit message. `rot14-src/` is read-only
ground truth; a test that needs it changed is a test that is wrong.

These invariants were validated against the C source and are not up for
renegotiation:

- Currency is 3-tier: Platinum, Gold, Silver (1 platinum = 100 gold = 10,000
  silver). There is no copper.
- Sanctuary is `ShieldFlags.Sanctuary = 1 << 7`. Legacy `AFF_SANCTUARY`
  (also `1 << 7`) maps to it.
- `Stun` is an `int` round counter with no maximum and no prompt token.
- The default prompt is `<hp m mv>` followed by a space, with no trailing
  `\r\n`.
- Flag vectors are 64-bit (`ulong` / `[Flags] enum : ulong`).
- The command table is ordered for first-match-wins prefix resolution (`k`
  resolves to `kill`, `kic` resolves to `kick`).

## 3. Adding a command

A command is a handler method plus one row in the ordered table. Nothing else
dispatches it.

1. **Write the handler** in the folder that matches its family:
   `src/RotMud.Commands/Verbs` for player verbs, `Combat`, `Commerce`, or `Olc`
   otherwise. The signature is fixed by `CommandHandler`:

   ```csharp
   // src/RotMud.Commands/Verbs/HoldCommand.cs
   public static class HoldCommand
   {
       public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
       {
           Character actor = context.Character;
           ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

           if (name.IsEmpty)
           {
               SendToCharacter.WriteLine(context, "Hold what?");
               return;
           }

           // Resolve the item, then mutate actor, item, and the room through the
           // domain model.
       }
   }
   ```

   Where that handler sits, and why it never touches a socket:

   ```mermaid
   sequenceDiagram
       participant C as Client
       participant R as Frame reader
       participant L as GameLoop.Step
       participant I as Interpreter
       participant T as CommandTable
       participant H as Handler
       participant S as Sink
       C->>R: text frame "hold sword"
       R->>L: line into the connection channel
       L->>I: dispatch one line
       I->>T: first prefix match
       T->>H: Execute(context, "sword")
       H->>S: SendToCharacter.WriteLine
       L->>C: flush the outbound buffer
   ```

2. **Register the row** in
   [CommandTable](src/RotMud.Commands/Interp/CommandTable.cs). Order is the
   contract: resolution is first match wins, so `k` reaches `kill` only because
   that row precedes `kick`. A ported command keeps its `cmd_table` position:

   ```csharp
   Row("hold", HoldCommand.Execute, Positions.Resting),
   ```

   The columns replace the checks the C source repeats by hand: `position`,
   `level`, `tier`, `log`, and `show` (whether `commands` and `wizhelp` list it).
   A row that exists only in C# goes after the ported block, next to `eval` and
   `remort`, and is added to `PortNames` in `CommandTableOrderingTests`.

3. **Parse with the shared readers.** `ArgumentReader.Word`, `NumberArgument`, and
   `MultArgument` return spans, so a handler never allocates to split a line.
   Write through `SendToCharacter` for the actor and `Act` for the room, so
   `$n`/`$N` expansion and colour handling stay in one place.

4. **Test it** with the line a player would type, in `tests/RotMud.Tests.Unit`:

   ```csharp
   string output = TestCommandRunner.Run(world, actor, "hold sword");
   Assert.Contains("You hold", output, StringComparison.Ordinal);
   ```

   `CommandFixtures` builds the world and characters, and
   `AdvanceCommandTests` shows the fixture setup. A command that changes state
   needs a second case for the refusal path, and one for the position or level
   gate if you added one.

5. **Update the order test** if the table changed. `CommandTableOrderingTests`
   pins all 306 C rows by name and position, which is what stops a refactor from
   silently changing which abbreviation wins.

## 4. Adding a spell

The skill table is generated from `const.c` by `tools/generate_tables.py`, so the
port never invents a skill: every one of the 109 rows the C table marks as a spell
already has a routine, and `SpellSweepTests` fails if that stops being true. To
give a new table row behavior, three code edits and no command change:

1. **Name the slot** in [SpellSlots](src/RotMud.Commands/Spells/SpellSlots.cs),
   resolved once per process:

   ```csharp
   public static readonly int Armor = SkillTable.Lookup("armor");
   ```

2. **Bind the routine** in `Spells.Find`, the port of the `spell_fun` pointer
   table:

   ```csharp
   _ when skill == SpellSlots.Armor => Armor,
   ```

3. **Write the routine** in the partial file that owns its family
   (`Spells.Status.cs`, `Spells.Offensive.cs`, `Spells.Objects.cs`,
   `Spells.Travel.cs`, and so on). The signature is `SpellRoutine`:

   ```csharp
   public static void Armor(
       in SpellContext context,
       int skill,
       int level,
       Character caster,
       Character? victim,
       GameObject? target)
   ```

   Land an affect with `AffectEngine.Add` and check it with
   `AffectEngine.IsAffected`. Skip the preamble: `cast` already resolves the target
   kind from `SkillTable.TargetOf`, charges mana from `MinimumManaOf`, applies the
   lag from `BeatsOf`, rolls concentration, and serves the item paths (`recite`,
   `zap`, `brandish`, `quaff`, `eat`). The routine performs the effect and sends
   its own messages through `context.For(victim)`.

4. **Test it.** `SpellSweepTests` already casts every row at the target its column
   asks for, so add a focused case beside the family tests (`ClericSpellTests`,
   `BreathSpellTests`) for the numbers and the messages, plus a case in
   `SpellSaveTests` if the affect persists.

A skill rather than a spell is a cast that happens and does nothing: the source
spends the mana and prints the placeholder line. That is parity, not a gap, so do
not "fix" it.

## 5. Running the tests

Every new parser, formula, dice notation, flag mapping, or protocol codec needs an
xUnit test in the project `tests/classification.json` names. Five projects split
the suite by verification classification, and two of them run after every feature
change:

```bash
tools/test-unit.sh
tools/test-integration.sh
```

Everything else is on demand: `tools/test-e2e.sh`, `tools/test-security.sh`,
`tools/test-perf.sh`, and `tools/test-all.sh` for the whole sweep. The
[test table](docs/development/build-and-run.md#test) lists every route and what each suite answers.

A focused run forwards its arguments to `dotnet test`, and the traits work as
filters:

```bash
tools/test-unit.sh --filter "FullyQualifiedName~AdvanceCommandTests"
tools/test-unit.sh --filter "Suite=Unit&Speed=Fast"
```

### Lint before a commit

Lint every new or changed maintained source file, shell script, and Markdown document before
proposing a commit. Run the relevant commands after the final edit; fix findings and rerun them.
Install Node.js 22.22.2 or newer in the 22.x line, 24.15 or newer in the 24.x line, or 26 or
newer, and the pinned JavaScript tools with `npm ci`. Install Clang and `uv` for the C, SQL,
Ruff, and ShellCheck checks below, or use equivalent locally installed tools. A missing tool is a
blocker, not a passed check.

The Markdown linter's transitive `micromark-extension-math` dependency requests KaTeX 0.16,
but the lockfile overrides it to 0.18.2 to address
[GHSA-238p-pmpm-9mq7](https://github.com/advisories/GHSA-238p-pmpm-9mq7). This is outside the
upstream declared range; verify Markdown lint and inline and display math when updating it, and
remove the override when an upstream compatible fix is available.

```bash
dotnet format RotMud.slnx --verify-no-changes
dotnet format tools/ScriptRegistryGenerator/ScriptRegistryGenerator.csproj --verify-no-changes
clang -fsyntax-only -Wall -Wextra -Werror path/to/changed.c
npm run lint:js
npm run lint:web
uvx --from sqlfluff==4.6.0 sqlfluff lint path/to/changed.sql
uvx --from ruff==0.17.7 ruff check --isolated --select E4,E7,E9,F path/to/changed.py
uvx --from shellcheck-py==0.11.0.1 shellcheck path/to/changed.sh
npx --no-install markdownlint path/to/changed.md
git diff --check
```

Give each command all applicable new and changed paths; `npm run lint:js` checks the maintained
browser and k6 files, while `npm run lint:web` checks the maintained HTML and CSS. For new
JavaScript, HTML, or CSS elsewhere, run the corresponding linter on those paths as well. SQLFluff
uses the SQLite dialect and checks large migration files without skipping them. The Markdown
configuration allows long lines and repeated headings under different parents, as in release notes.
Do not edit the read-only reference tree, vendored code, generated documentation, or historical
changelog entries to satisfy lint; use the existing documented exclusions.

Rules the suites enforce:

- A new test file must be added to `tests/classification.json`.
  `TestLayoutTests` fails when a file is in the wrong project or unlisted.
- Mark each class `[Trait("Suite", "Unit")]` and `[Trait("Speed", "Fast")]` or
  `Slow`, so the classification filters keep working.
- Keep the world deterministic. Seed `Random` (or pass
  `new CommandContext(actor, world, sink, random: new Random(42))`), drive time
  through `FakeTimeProvider` and `IPulseTimer`, and assert invariants rather than
  unseeded rolls. `RotMud.TestKit` has `RecordingSink`, `ScriptedRandom`, and
  `ProbeServerFactory` for that.
- Never use a random source for security, tokens, salts, or secrets; use
  `RandomNumberGenerator`. Gameplay rolls come from `MudWorld.Generator` or the
  `Random` on `CommandContext`. `GameplayRandom.Shared` is the only code that
  names `Random.Shared`, and `ArchitectureTests` enforces that.
- Add an integration probe for a WebSocket or REPL path a unit test cannot reach.

## 6. Load tests

The k6 scenarios drive the real WebSocket endpoint of a throwaway server.
`tools/k6.sh` builds the host in Release, boots it on an ephemeral port with a
temporary database and the transient development login, waits for `/healthz`,
asserts the world is playable, samples RSS, runs the scenario, and stops the server
with SIGTERM. Never point a scenario at a server someone else is using.

```bash
tools/k6.sh --check        # k6 installed, and every script declares its ceilings
tools/k6.sh performance    # two sessions, one pass of every command
tools/k6.sh load           # ramps to 200 concurrent sessions
tools/k6.sh stress         # arrival-rate staircase, and the settled-heap gate
```

`--ephemeral` keeps nothing, `--prometheus <url>` also pushes the metrics, and
`--web-dashboard` serves k6's own live UI. Summaries land in `artifacts/k6`. The
ceilings and world floors live in `tests/k6/lib/metrics.js`, and
`tools/k6_gates.py` reads them from there, so a threshold changes in one place.
[tests/k6/README.md](tests/k6/README.md) has the scenario shapes and the
environment names.

Run a scenario when the change touches the transport, the per-pulse cost, or the
output path, or when a reviewer asks. Latency that regresses while throughput
stays flat usually means the loop is doing more work per pulse; the k6 chapters in
[docs/development/k6.md](docs/development/k6.md)
say how to read that from a summary.

## 7. Style, documentation, and the pull request

The build is strict on purpose. `Directory.Build.props` sets
`TreatWarningsAsErrors`, `AnalysisLevel=latest-recommended`, and the AOT and trim
analyzers, and `.editorconfig` fixes the naming and formatting. A warning is a
failed build, not a suggestion.

- Names are idiomatic C#: `PascalCase` members, `_camelCase` private fields,
  file-scoped namespaces, `sealed` on concrete classes, `readonly` on small
  structs, pattern matching over flag tests.
- Domain nouns are the port's own: `actor`, `target`, `item`, `affect`, `mobile`.
  A C-style `ch`, `vict`, or `obj` is a rename waiting to happen.
- Every public and internal type and non-trivial member carries XML documentation
  that states the invariant or the contract, not the method name.
- A file that ports C behavior starts with the source path and copyright line:

  ```text
  // Ported from RoT 1.4 (rot14-src/src/interp.c).
  // RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.
  ```

- Documentation uses plain punctuation: no em dashes or en dashes, and a code
  span is never padded on one side only.
- `ROADMAP.md` and `CHANGELOG.md` change in the same commit as the code: check off
  the milestone, and append a dated `## Development log` entry
  (`YYYY-MM-DD: [Implemented|Modified|Removed|Architectural Decision|Verified] - ...`).
  Never rewrite an old entry; record a change of mind as a new one.

Commits follow Conventional Commits, one change per commit:

```text
<type>(<scope>): <summary>
```

Types are `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `chore`, `build`, and
`ci`; the scope is the affected area, such as `core`, `io`, `commands`,
`scripting`, `server`, `persistence`, `tests`, or `docs`. Imperative, lowercase, no
trailing period, at most 72 characters. The body says why the change was needed and
cites the C source when the behavior is ported. Mark a real public break with a
`BREAKING CHANGE:` footer.

```text
feat(io): add AreaSpanLexer tilde string reader
fix(commands): resolve kic to kick before kill
test(core): cover dice notation 3d8+12
```

Before opening a pull request:

- [ ] `dotnet build RotMud.slnx` is clean, with no warnings.
- [ ] `tools/test-unit.sh` and `tools/test-integration.sh` pass.
- [ ] New behavior has a test that fails without the change.
- [ ] No allocation on a hot path, or a measurement and a reason.
- [ ] Nothing mutates the world outside the pulse loop.
- [ ] `ROADMAP.md` and `CHANGELOG.md` are updated.
- [ ] No secrets, credentials, or local `content/data/` files are committed.

## 8. Attribution and licence rules

RotMud is a derivative of RoT 1.4, ROM 2.4, Merc Diku Mud, and DikuMud. The MIT
licence in `LICENSE` covers only the original C# code; the upstream terms bind the
whole repository and every running instance. Read
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) before touching licence-bearing
code or data.

- The C# code is co-written by
  [Justin Greisiger Frost](https://github.com/gneissguise) (maintainer) and
  GitHub Copilot, used as an AI pair programmer. AI-assisted changes are
  welcome under every rule in this document, and the person opening the pull
  request is still responsible for reviewing, testing, and understanding them.
  Say in the pull request when Copilot produced a material part of the change.
  Copilot is a tool, not a copyright holder, so it changes nothing in
  `LICENSE` or the upstream terms.
- `RotMud.Commands.Verbs.CreditsCommand`, the `help` command, and the `diku`,
  `merc`, `rom`, and `rot` help entries exist to satisfy the licence. Do not
  stub them out, retitle them, or edit their text.
- `LoginOptions.Banner` must keep the DikuMud author names and the RoT and ROM
  notices. `LicensingComplianceTests` asserts it.
- `rot14-src/` is read-only ground truth. Never edit it to make a test pass.
- `content/area/` is the shipped, editable corpus the server boots. Add or change
  areas there, and list a new file in `area.lst`. `tools/export-content.sh` puts
  the shipped copies back and never deletes a file you added.
- That tree is the **RoT MUD v1.4 with OLC 2023** distribution from
  <https://itbacon.com/mud/files/rot1.4wolc2023.tgz>, published by
  <jordan@itbacon.com> on 11 September 2023. Do not replace it with another RoT
  archive, a newer download, or a regenerated tree. If the provenance ever
  changes, record the new URL, size, and SHA-256 in `THIRD-PARTY-NOTICES.md` in
  the same change.
- No profit, no charging for the code or the game, and the game stays publicly
  reachable. Those are operator duties, documented in the README and the runbook.
- Do not name the game ROM or Rivers of Mud. `RotMud` is correct.
