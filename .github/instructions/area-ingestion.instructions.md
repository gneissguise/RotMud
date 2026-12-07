---
description: "Use when editing RotMud.IO area ingestion: AreaSpanLexer, .are section dispatch, dual mob/object formats, and ROM 2.4 normalization."
name: "RotMud Area Ingestion Rules"
applyTo: "src/RotMud.IO/**"
---

# RotMud Area Ingestion Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points:

- Lex with `ReadOnlySpan<char>` and `ref struct` only. No `Split`, `Substring`, `Regex`, or LINQ.
- `AreaSpanLexer` primitives: `ReadTildeString`, `ReadNumber`, `ReadWordSpan`, `ReadLetter`, `ReadFlag`, `ReadToEol`.
- `fread_flag` semantics: leading `-` negation, `|` OR, decimal digits, and letter bits.
- `fread_number` supports `|` chaining. `fread_word` supports `'...'` and `"..."` quoted forms.
- Section dispatch: `$`, `AREA`, `AREADATA`, `HELPS`, `MOBOLD`, `MOBILES`, `MOBPROGS`, `OBJOLD`, `OBJECTS`, `RESETS`, `ROOMS`, `SHOPS`, `SOCIALS`, `SPECIALS`.
- Parse both `#MOBOLD`/`#MOBILES` and `#OBJOLD`/`#OBJECTS`.
- Door, reset, vnum, object condition, `value[]`, and mob AC details are in `.github/copilot-instructions.md` Section 4.
- ROM 2.4 normalization detects flavor from the legacy `#AREA` format string, maps legacy `AFF_SANCTUARY` (`1 << 7`) to `ShieldFlags.Sanctuary`, clears the unused `affected_by` bits `B`, `H`, `N`, and `O`, and leaves stun to runtime initialization (a new character starts at `Stun = 0`).
- The server reads the shipped corpus at `content/area`; `rot14-src/area` is the read-only source that `tools/export-content.sh` copies from. The parser never rewrites a file it reads, and `rot14-src/` is never edited.
