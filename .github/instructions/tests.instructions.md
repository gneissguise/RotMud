---
description: "Use when adding or editing tests in the five RotMud test projects: xUnit coverage, deterministic assertions, classification, and security randomness rules."
name: "RotMud Test Rules"
applyTo: "tests/**"
---

# RotMud Test Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points:

- Every new parser, formula, dice notation, flag mapping, or protocol codec needs an xUnit test.
- Tests must be deterministic. For gameplay randomness, assert invariants or seed the generator; never assert on unseeded rolls.
- Never use `System.Random` for security material. Use `RandomNumberGenerator`.
- Prefer focused unit tests. Add integration probes only for WebSocket, REPL, and full area corpus loading.
- Put each file in the project `tests/classification.json` names, and add it to the manifest in the same change. `TestLayoutTests` fails when the two disagree.
- Give every test class `[Trait("Suite", "<project>")]` and `[Trait("Speed", "Fast" or "Slow")]`. A class that opens SQLite, a probe host, the REPL port, or another shared process-wide resource joins the matching collection in the project's `Collections.cs`.
- Run `dotnet test RotMud.slnx`, or one classification with `tools/test-unit.sh` and its siblings. `tools/test-all.sh` runs the five in documented order.
- Mutation testing is scheduled, never part of the fast loop: `tools/mutation.sh` gates the Core and Commands baseline slice, and `--full` reports without gating.
- Fuzz seeds live in `tests/RotMud.Tests.Security/Fuzz/Corpus`. Copy a crash from `artifacts/fuzz/crashes` there in the same change, so `FuzzCorpusTests` keeps replaying it.
- Test names describe behavior, not implementation.
- Browser journeys use `[BrowserFact]`, which xUnit evaluates at discovery: it skips when Playwright's Chromium is missing, and `tools/playwright-install.sh` installs it.
