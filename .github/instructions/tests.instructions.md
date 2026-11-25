---
description: "Use when adding or editing tests in the five RotMud test projects: xUnit coverage, deterministic assertions, classification, and security randomness rules."
name: "RotMud Test Rules"
applyTo: "tests/**"
---

# RotMud Test Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points:

- Every new parser, formula, dice notation, flag mapping, or protocol codec needs an xUnit test.
- Tests must be deterministic. For gameplay randomness, assert invariants or seed the generator; never assert on unseeded rolls.
- Never wait for an outcome by sleeping or polling. Await the signal the work produces: `MudWorld.WaitForActionAsync`, `CharacterSaver.WaitForWriteAsync`, or a `TaskCompletionSource` the fake fills. A `Task.Delay` is only legitimate when the delay is the behaviour, and then a remark says why.
- Never use `System.Random` for security material. Use `RandomNumberGenerator`.
- Prefer focused unit tests. Add integration probes only for WebSocket, REPL, and full area corpus loading.
- Put each file in the project `tests/classification.json` names, and add it to the manifest in the same change. `TestLayoutTests` fails when the two disagree.
- Give every test class `[Trait("Suite", "<project>")]` and `[Trait("Speed", "Fast" or "Slow")]`. A class that opens SQLite, a probe host, the REPL port, or another shared process-wide resource joins the matching collection in the project's `Collections.cs`.
- After a feature change, run the unit and integration suites only: `tools/test-unit.sh` and `tools/test-integration.sh`. They are the automatic verification loop.
- Everything else is on demand: `tools/test-e2e.sh` (including the browser journeys), `tools/test-security.sh`, `tools/test-perf.sh`, `tools/test-all.sh`, `tools/coverage.sh`, `tools/mutation.sh`, `tools/fuzz.sh`, `tools/playwright-install.sh`, `tools/k6.sh <scenario>`, `tools/smoke.sh`, and `tools/security-check.sh`. Run one when the user asks for it or when a release or scheduled gate is being run deliberately, never as part of the automatic loop.
- Mutation testing is scheduled rather than part of any loop: `tools/mutation.sh` gates the Core and Commands baseline slice, and `--full` reports without gating.
- Fuzz seeds live in `tests/RotMud.Tests.Security/Fuzz/Corpus`. Copy a crash from `artifacts/fuzz/crashes` there in the same change, so `FuzzCorpusTests` keeps replaying it.
- Test names describe behavior, not implementation.
- A private helper nothing calls, or a private field nothing reads, is a build error in the test tree (`IDE0051` and `IDE0052` are errors under `tests/`). Delete the member rather than suppressing the diagnostic, and keep a fixture constant next to the case that needs it.
- Browser journeys use `[BrowserFact]`, which xUnit evaluates at discovery: it skips when Playwright's Chromium is missing, and `tools/playwright-install.sh` installs it.
