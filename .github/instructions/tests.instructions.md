---
description: "Use when adding or editing tests in RotMud.Tests: xUnit coverage, deterministic assertions, and security randomness rules."
name: "RotMud Test Rules"
applyTo: "tests/**"
---

# RotMud Test Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points:

- Every new parser, formula, dice notation, flag mapping, or protocol codec needs an xUnit test.
- Tests must be deterministic. For gameplay randomness, assert invariants or seed the generator; never assert on unseeded rolls.
- Never use `System.Random` for security material. Use `RandomNumberGenerator`.
- Prefer focused unit tests. Add integration probes only for WebSocket, REPL, and full area corpus loading.
- Run `dotnet test tests/RotMud.Tests/RotMud.Tests.csproj`.
- Test names describe behavior, not implementation.
