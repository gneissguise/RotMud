---
description: "Use when editing Markdown files: punctuation style, Keep a Changelog entries, and ROADMAP milestone maintenance."
name: "RotMud Documentation Rules"
applyTo: "**/*.md"
---

# RotMud Documentation Rules

- Use plain punctuation. Do not use em dashes or en dashes; use commas, colons, semicolons, or parentheses.
- Keep `CHANGELOG.md` in Keep a Changelog format. Add entries under `## [Unreleased]` (or the current provisional version) using `Added`, `Changed`, `Removed`, `Fixed`, `Security`.
- When a feature is implemented, changed, or removed, update both `ROADMAP.md` and `CHANGELOG.md` in the same change.
- In `ROADMAP.md`, check off the matching milestone, update the phase `[STATUS: ...]`, and append a chronological entry under `# Changelog & Architectural Decisions`.
- Never rewrite history in the changelog. Superseded decisions get a new `[Architectural Decision]` entry.
- Keep comments short and factual.
