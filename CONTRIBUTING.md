# Contributing to RotMud

This document sets the technical baseline for code quality and constraints that
apply to every pull request and to AI-assisted changes. Read it together with
[`.github/copilot-instructions.md`](.github/copilot-instructions.md) and the
living plan in [`ROADMAP.md`](ROADMAP.md).

## 1. Zero-allocation mandate (hot paths)

MUDs run a tight, continuous tick loop. Allocations in that loop cause GC
pressure and latency spikes, so hot paths are allocation-free.

Hot paths include:
- Command dispatch and prefix matching.
- Combat, movement, and tick resolution.
- Area and file lexing.
- WebSocket frame framing and ANSI parsing.

Rules:
- Process text with `ReadOnlySpan<char>` and `ref struct` scanners such as
  `AreaSpanLexer`.
- Use `stackalloc` for small scratch buffers (number formatting, token slices).
- Use `System.Buffers.SearchValues<char>` for multi-character searches.
- Use `ValueTask` / `ValueTask<T>` on socket and I/O boundaries.
- Do not use LINQ (`.Where`, `.Select`, `.ToList`), `string.Split`,
  `Substring`, `Replace`, or `Regex` in the hot loop.
- Do not box, and do not allocate per tick.
- If an allocation is unavoidable, document why and measure it with the
  benchmark harness before merging:
  `dotnet run -c Release --project benchmarks/RotMud.Benchmarks`.

## 2. Single-threaded game loop determinism

The world has a single-threaded authority. Only the pulse step mutates
`MudWorld`.

- The loop is driven by `PeriodicTimer` at 4 pulses per second (250 ms).
- Pulse phases: `PULSE_VIOLENCE` (12), `PULSE_MOBILE` (16), `PULSE_TICK` (240).
- Network readers, WebSocket handlers, background workers, and the REPL must
  never mutate characters, rooms, or objects directly.
- Cross-thread work is marshalled into the pulse step:
  - Connection input goes through a per-connection `Channel<string>`.
  - Arbitrary cross-thread work goes through `MudWorld.EnqueueAction(Action)`.
- Do not use `Thread.Sleep` or drifting timer callbacks.
- Persistence runs off-loop and hands results back through the action queue.

## 3. Testing requirement

Every new parser, formula, dice notation, flag mapping, or protocol codec
requires an xUnit test in the project `tests/classification.json` names.

- Do not merge behavior without a test that fails before the change and passes
  after it.
- Keep tests deterministic. For gameplay randomness, assert invariants or seed
  the generator; never assert on exact unseeded rolls.
- Never use `System.Random` for security, tokens, salts, or secrets. Use
  `RandomNumberGenerator`; `Random.Shared` is only for gameplay dice.
- Add integration probes for WebSocket and REPL paths that cannot be covered by
  a unit test.
- Run the unit and integration suites before opening a pull request:

```bash
tools/test-unit.sh
tools/test-integration.sh
```

Those two are the automatic verification loop after a feature change. The other
classifications are on demand: `tools/test-e2e.sh`, `tools/test-security.sh`,
and `tools/test-perf.sh`, plus the coverage, mutation, fuzz, k6, smoke, and
hygiene gates. Run one when the change calls for it or when a reviewer asks for
it; `tools/test-all.sh` is the full sweep for a release.

Every route runs the same projects. Use `dotnet test --project
tests/RotMud.Tests.Unit/RotMud.Tests.Unit.csproj --filter
"FullyQualifiedName~AreaLoaderTests"` for a focused case, or the built
`Microsoft.Testing.Platform` executable directly for a substring filter. [The
README test table](README.md#test) lists the scripts, solution, project,
filter, `--no-build`, built-executable, and `dotnet run` forms.

## 4. Domain invariants (do not regress)

These were validated against the original C source and are non-negotiable:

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

## 5. Git workflow

### Branches

- `main` is protected and must always build and test green.
- Work on short-lived, focused branches:
  - `feature/<slug>`
  - `fix/<slug>`
  - `chore/<slug>`
  - `docs/<slug>`
- Rebase on `main` before opening a pull request.

### Commits

Use Conventional Commits:

```
<type>(<scope>): <summary>
```

- Types: `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `chore`, `build`,
  `ci`.
- Scope is the affected area, for example `core`, `io`, `commands`,
  `scripting`, `server`, `tests`, or `docs`.
- Summary is imperative, lowercase, and has no trailing period.
- Explain the why in the body when the change is not obvious.
- Mark breaking changes with a `BREAKING CHANGE:` footer.
- Reference related issues in the footer.

Examples:

```
feat(io): add AreaSpanLexer tilde string reader
fix(commands): resolve kic to kick before kill
test(core): cover dice notation 3d8+12
docs: add contribution guidelines
```

## 6. Pull request checklist

- [ ] `dotnet build` succeeds.
- [ ] `tools/test-unit.sh` and `tools/test-integration.sh` pass. The other
      classifications ran if the change or the reviewer called for them.
- [ ] New logic has tests.
- [ ] No allocation in hot paths (or documented and measured).
- [ ] No mutation of `MudWorld` outside the pulse step.
- [ ] `ROADMAP.md` and `CHANGELOG.md` are updated.
- [ ] No secrets, credentials, or local database files are committed.

## 7. Documentation style

- Use plain punctuation. Do not use em dashes or en dashes; use commas,
  colons, semicolons, or parentheses instead.
- Keep comments short and factual.
- Update the relevant plan milestone and changelog entry as part of the same
  change.

## 8. Attribution and licence rules

- The C# code is co-written by
  [Justin Greisiger Frost](https://github.com/gneissguise) (maintainer) and
  GitHub Copilot, used as an AI pair programmer. AI-assisted changes are
  welcome under every rule in this document, and the person opening the pull
  request is still responsible for reviewing, testing, and understanding them.
  Say in the pull request when Copilot produced a material part of the change.
  Copilot is a tool, not a copyright holder, so it changes nothing in
  `LICENSE` or the upstream terms.
- RotMud is a derivative of RoT 1.4, ROM 2.4, Merc Diku Mud, and DikuMud. The
  upstream terms are not MIT and they bind the whole repository. Read
  `THIRD-PARTY-NOTICES.md` before touching licence-bearing code or data.
- A file that ports C behaviour starts with a short header naming the source
  file and the copyright line, for example:

  ```text
  // Ported from RoT 1.4 (rot14-src/src/interp.c).
  // RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.
  ```

- `RotMud.Commands.Verbs.CreditsCommand`, the `help` command, and the `diku`,
  `merc`, `rom`, and `rot` help entries exist to satisfy the licence. Do not
  stub them out, retitle them, or edit their text.
- `rot14-src/` is read-only ground truth. Never edit it to make a test pass.
- `content/area/` is the shipped, editable corpus the server boots. Add or change
  areas there, and list a new file in `area.lst`. `tools/export-content.sh` puts
  the shipped copies back and never deletes a file you added.
- That tree is the **RoT MUD v1.4 with OLC 2023** distribution from
  <https://itbacon.com/mud/files/rot1.4wolc2023.tgz>, published by
  jordan@itbacon.com on 11 September 2023. Do not replace it with another RoT
  archive, a newer download, or a regenerated tree. If the provenance ever
  changes, record the new URL, size, and SHA-256 in `THIRD-PARTY-NOTICES.md` in
  the same change.
- `LoginOptions.Banner` must keep the DikuMud author names and the RoT and ROM
  notices. `LicensingComplianceTests` asserts it.
