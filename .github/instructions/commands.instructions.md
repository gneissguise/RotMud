---
description: "Use when editing RotMud.Commands: ordered command table, prefix matching, position/level/tier gating, and is_name keyword lookup."
name: "RotMud Command Rules"
applyTo: "src/RotMud.Commands/**"
---

# RotMud Command Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points:

- The command table is ordered and first-match-wins, mirroring `cmd_table` in `interp.c`.
- Match by testing whether the table name starts with the input: `entry.Name.AsSpan().StartsWith(input, StringComparison.OrdinalIgnoreCase)`, plus the first-character check.
- `k` resolves to `kill`; `kic` resolves to `kick`.
- Each entry carries `position`, `level`, `tier`, `log`, and `show`.
- `tier != 1` requires `class >= MAX_CLASS/2` (7) or `level >= LEVEL_HERO` (101).
- Position gating uses `POS_DEAD` (0) through `POS_STANDING` (8).
- Keyword lookup uses `is_name` semantics: space-delimited keyword lists with prefix matching.
- No allocation in dispatch: no `Split`, LINQ, or regex.
