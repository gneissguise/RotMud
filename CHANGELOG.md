# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `global.json` pinning SDK `10.0.302` with `rollForward: latestFeature`.
- `benchmarks/RotMud.Benchmarks`, a BenchmarkDotNet 0.15.8 harness registered in
  `RotMud.slnx`, with a `WordScanBenchmarks` smoke benchmark comparing span word
  scanning against `string.Split`.
- Optional `.vscode/tasks.json` with `rotmud: verify` (build plus tests) and
  `rotmud: benchmark` tasks.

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
