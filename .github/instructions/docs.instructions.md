---
description: "Use when editing Markdown files: punctuation style, Keep a Changelog entries, and ROADMAP milestone maintenance."
name: "RotMud Documentation Rules"
applyTo: "**/*.md"
---

# RotMud Documentation Rules

- Use plain punctuation. Do not use em dashes or en dashes; use commas, colons, semicolons, or parentheses.
- Keep `CHANGELOG.md` in Keep a Changelog format. Add entries under `## [Unreleased]` (or the current provisional version) using `Added`, `Changed`, `Removed`, `Fixed`, `Security`.
- When a feature is implemented, changed, or removed, update `ROADMAP.md` and `CHANGELOG.md` in the same change. `CHANGELOG.md` is the only log; `ROADMAP.md` records the plan.
- In `ROADMAP.md`, check off the matching milestone and update the phase `[STATUS: ...]`. Do not add history there.
- Append dated `YYYY-MM-DD: [Implemented|Modified|Removed|Architectural Decision|Verified] - Description` entries under `## Development log` in `CHANGELOG.md`.
- Never rewrite history in the changelog. Superseded decisions get a new `[Architectural Decision]` entry.
- Keep comments short and factual.
