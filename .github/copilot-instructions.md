# GitHub Copilot & DeepSeek Project Instructions: RotMud (.NET 11 C#)

## Core Architectural Thesis & Language Selection

**C# (.NET 11) was deliberately selected over Rust, Zig, and TypeScript for this engine.**
MUDs are inherently **cyclic, in-memory object graphs** (`ch.Fighting <-> victim.Fighting`, `ch.InRoom <-> room.People`, `ch.Master <-> follower.Leader`).

- Rust's borrow checker rejects cyclic mutable graphs without tedious arena indexing or `Rc<RefCell<T>>`.
- TypeScript/JavaScript runtimes risk silent memory leaks if cyclic references linger in un-cleared event closures.
- C# provides the exact sweet spot: a **high-throughput generational mark-and-sweep tracing GC** that collects cyclic reference islands naturally, paired with **`Span<T>`, `Memory<T>`, `ref struct`, and SIMD intrinsics** capable of running at near-C execution speeds with managed type safety.

**Directive for AI Generation:** Always prioritize **maximum mechanical sympathy, low Big-O complexity, and zero-allocation patterns** in the engine hot paths. Write code as a veteran systems programmer: clean, exact, simple, and allocation-free.

---

## 1. Zero-Allocation & Near-C Performance Guidelines

- **Strictly Prohibited in Hot Paths:** Never call `.Split()`, `Substring()`, `.Replace()`, `Regex`, or LINQ (`.Where()`, `.Select()`, `.ToList()`) during command dispatch, combat, ticks, or stream lexing.
- **Span-First Slicing:** Process all text and delimiters via `ReadOnlySpan<char>` and stack-allocated `ref struct` scanners (`AreaSpanLexer`).
- **Hardware-Accelerated Scanning:** Use `System.Buffers.SearchValues<char>` for multi-character searches (whitespace, delimiters, ANSI tokens).
- **Stack Allocations:** Use `stackalloc` for small temporary scratch buffers (e.g., number-to-string formatting, command token arrays).
- **Async Efficiency:** Use `ValueTask` / `ValueTask<T>` on hot socket and I/O methods. Never make internal combat, movement, or tick methods `async`; the game loop is synchronous.
- **Cache-Friendly Data:** Prefer flat arrays, spans, and indexed lookups over deeply nested OOP hierarchies where applicable.

---

## 2. Deterministic Pulse Loop & Actor-Mailbox I/O

- **Single-Threaded Authority:** The game world is strictly deterministic. Network reader threads MUST NOT mutate `MudWorld`, characters, or rooms directly.
- **Heartbeat:** Driven by `PeriodicTimer` at `4 pulses/sec` (250ms). Avoid `Thread.Sleep` or drifting timer callbacks.
  - `PULSE_VIOLENCE = 12` (3s): Round-based combat swings and stuns.
  - `PULSE_MOBILE = 16` (4s): Mob wandering and random trigger AI.
  - `PULSE_TICK = 240` (60s): Regen, spell durations, and area resets.
- **Mailbox Ingress:** Use `System.Threading.Channels` (`Channel<string>`) with `SingleWriter = true` and `SingleReader = true` per connection. WebSocket frame readers write lines asynchronously; the pulse loop drains them synchronously during the pulse step.
- **Thread-Safe Cross-Thread Queue:** Cross-thread operations (such as the live REPL or web API calls) enqueue delegates into a `ConcurrentQueue<Action>` drained synchronously at the start of each pulse.

---

## 3. ROT 1.4 Mechanics & Domain Invariants

Original C source is located in the repo at `rot14-src/` as behavioral ground truth. It is the RoT MUD v1.4 with OLC 2023 archive published by <jordan@itbacon.com> (`https://itbacon.com/mud/files/rot1.4wolc2023.tgz`); the URL, size, and SHA-256 are in `THIRD-PARTY-NOTICES.md`.

- **3 Vitals Plus a Stun Counter:** `char_data` stores `hit`/`max_hit`, `mana`/`max_mana`, and `move`/`max_move` as `sh_int` (max 32,767), plus a separate `int stunned` round counter. There is no `max_stun` and no stun prompt token. Do not add a fourth capped vital. Max values are computed from class/level/Con, not constants; `recycle.c` sets `max_hit = 100` for a new character. `stunned` decrements once per `PULSE_VIOLENCE`; at 0 the character regains equilibrium and skips attacks that round (`fight.c`).
- **3-Tier Currency System:** ROT uses `Platinum`, `Gold`, and `Silver` only (`long` fields on `char_data`). There is no Copper. Rates: 1 Platinum = 100 Gold = 10,000 Silver; 1 Gold = 100 Silver. Carry weight contributes `(silver/10) + (gold*2/5) + (platinum/100)`. Model currency as a dedicated value type (`Currency`).
- **Dedicated Shield Vectors (`shielded_by`):** ROT moved Sanctuary, Protection Evil, and Protection Good out of `affected_by` into `shielded_by` using `SHD_*` bits: `SHD_PROTECT_VOODOO` (A, 1), `SHD_INVISIBLE` (B, 2), `SHD_ICE` (C, 4), `SHD_FIRE` (D, 8), `SHD_SHOCK` (E, 16), `SHD_SANCTUARY` (H, 128 = `1 << 7`), `SHD_PROTECT_EVIL` (N, 8192), `SHD_PROTECT_GOOD` (O, 16384). Model them as a dedicated `ShieldFlags` set.
- **64-Bit Bitvectors:** Never use 32-bit `int` for ROT flags. Use `ulong` (64-bit) or `[Flags] enum : ulong` for `ActFlags`, `AffectedBy`, `ShieldFlags`, `WearFlags`, and `RoomFlags`. Decode uppercase `A`..`Z` as `1UL << (c - 'A')` (bits 0-25) and lowercase `a`..`z` as `1UL << (26 + c - 'a')` (bits 26-51), matching `flag_convert()` in `db.c`. `PLR_LONER` (`gg`, 2^32) proves the 64-bit requirement.
- **Command Prefix Matching:** Command table is strictly ordered (first match wins, matching `cmd_table` in `interp.c`). Match by testing whether the table name starts with the player input, for example `entry.Name.AsSpan().StartsWith(input, StringComparison.OrdinalIgnoreCase)`, with the first character required to match as in C. This ensures `k` resolves to `kill`, while `kic` resolves to `kick`.
- **ROT ANSI Color System:** Parse ROT inline `{` brace tokens from `colour()` in `comm.c`, honoring `PLR_COLOUR`. Base colors: `{r` red, `{g` green, `{y` yellow, `{b` blue, `{m` magenta, `{c` cyan, `{w` white, with digit aliases `{1`..`{7`. Bright variants: `{R` bright red, `{G` bright green, `{Y` bright yellow, `{B` bright blue, `{M` bright magenta, `{C` bright cyan, `{W` bright white, `{D` dark grey. Control tokens: `{x`/`{0` reset, `{z` blink, `{{` literal brace. Channel tokens (`{A` auction, `{E` clan gossip, `{F` clan talk, `{H` gossip, `{J` grats, `{K` group tell, `{L` immtalk, `{N` music, `{P` question/answer, `{Q` quote, `{S` say, `{T` shout, `{U` tell, `{V` wiznet, `{a` mob talk, `{e` room title, `{f` opponent condition, `{h`/`{i` fight actions, `{j` disarm, `{k` witness, `{l` quest gossip) are user-overridable. Transform to standard ANSI SGR (`\x1b[...m`) without allocating intermediate strings.
- **Prompts Do Not End with Newline:** The default prompt is `<%dhp %dm %dmv> %s` (hit, mana, move, prefix). It MUST NOT have a trailing `\r\n`. Flush the network buffer immediately so the client displays the prompt on the active line. Supported tokens include `%h`/`%H` (hit/max hit), `%m`/`%M` (mana/max mana), `%v`/`%V` (move/max move), `%x`/`%X` (exp/exp to next level), `%p`/`%g`/`%s` (platinum/gold/silver), `%a` (alignment), `%e` (exits), `%r` (room name), `%o` (room vnum, immortal), `%z` (area name, immortal), and `%c` (newline, emitted as `\n\r`). `%O` and `%R` are the OLC editor name and editor vnum (immortal only, empty outside an editor). Every immortal token prints a single space for a mortal rather than nothing.

---

## 4. Legacy File Ingestion (`.are` format)

- Read raw `.are` files from `content/area/` (the shipped corpus that `tools/export-content.sh` copies from `rot14-src/area/`) unmodified with zero source file changes.
- Ingestion runs through `AreaSpanLexer` (`ref struct` cursor over `ReadOnlySpan<char>`):
  - `ReadTildeString()`: Read to `~`. Clean leading `\n` and strip `\r`.
  - `ReadNumber()`: Zero-allocation integer parser.
  - `ReadWordSpan()`: Read non-whitespace slice.
  - `ReadLetter()`: Read next non-whitespace char.
- **Area record details:**
  - `#AREADATA` keys: `Name`, `Builders`, `Credits`, `Security`, `VNUMs <min> <max>`, `End`.
  - `#ROOMS` doors: `locks` 1 = ISDOOR, 2 = ISDOOR+PICKPROOF, 3 = ISDOOR+NOPASS, 4 = ISDOOR+NOPASS+PICKPROOF.
  - `#RESETS` letters: `M`, `O`, `P`, `G`, `E`, `D`, `R`; a `*` starts a comment line.
  - Room vnum hacks: 2900-3399 force `ROOM_LAW`; 20000-20999 force `ROOM_NOWHERE`.
  - Object condition letters: `P`=100, `G`=90, `A`=75, `W`=50, `D`=25, `B`=10, `R`=0, else 100.
  - Object `value[]` layout varies by item type (weapon, container/pit, drink/fountain, wand/staff, potion/pill/scroll, default).
  - Mob records: `ac[4]` values are stored `* 10`; hit, mana, and damage are dice triples; `wealth` is a plain number.
- **Dice Rolls:** Zero-allocation stack parsing for `DiceRoll` (`Count d Sides + Bonus`, for example `3d8+12` and `18d9+100`). Area files write a literal `+`; negative bonuses, if supported at all, are a port extension.
- **ROM 2.4 Area Compatibility:** When loading vintage ROM 2.4 areas, detect format flavor from the legacy `#AREA` format string (`ROM` without `ROT` means ROM 2.4; `#AREADATA` is ROT 1.4) and normalize: map legacy `AFF_SANCTUARY` (`H`, `1 << 7` in both ROM and ROT) into ROT's `ShieldFlags.Sanctuary` (`SHD_SANCTUARY`, `H`, `1 << 7`), clear the unused `affected_by` bits `B`, `H`, `N`, and `O`, and leave stun to runtime initialization (a new character starts at `Stun = 0`).

---

## 5. MobProg Execution: Interpreter

- **Never interpret MobProgs line-by-line during gameplay.**
- The runtime parses each `#MOBPROGS` record once into a typed tree in `RotMud.MobProg` and walks it. The interpreter calls the same `ProgContext.Test`, `Command`, and `MobCommand` surface the old generated code used.
- The application is Native AOT. It does not compile or load assemblies at runtime and does not use `AssemblyLoadContext`.
- Roslyn is deleted. `MobProgTranspiler`, `MobProgCompiler`, and the collectible load context must not return.

---

## 6. Scripting Evaluator and the Admin REPL

- `eval` uses the configured `IScriptEvaluator`: `Disabled` (default) or `InProcess` (live world, pulse loop).
- `RotMud.Server.Scripting` is the only evaluator. It is a typed lexer, parser, and evaluator with a generated member registry, no reflection, and no dynamic code.
- The admin REPL is an in-process listener started only by `RotMud__Repl__Enabled=true` plus a non-empty `RotMud__Repl__Token`; it binds loopback, requires the token, and names an in-play immortal in each `EVAL` frame. There is no `--sidecar` verb and no separate scripting process.
- Ambient context: `World`, `Self`, `Announce(string)`. There is no `Dump`.
- **Thread Safety:** Both surfaces queue every submission on `MudWorld.EnqueueAction()` so it runs inside the pulse step.

---

## 7. Modern Persistence: Relational Shell + Hybrid JSON Document

- **Zero-Join Player Hydration:** Persist characters using an embedded relational shell with a document body (**SQLite** in Write-Ahead Logging mode via `Microsoft.Data.Sqlite`, or **PostgreSQL** `jsonb`).
- **Relational Columns:** Indexed columns for cross-player queries: `id` (PK), `name_normalized` (UNIQUE), `account_id`, `level`, `clan_id`, `password_hash`, and `updated_at`.
- **Hybrid JSON Payload:** Entire hierarchical character graph (vitals, 64-bit bitmasks, skills dictionary, active affects, recursive inventory/equipment tree) is serialized into a single `data` column using `System.Text.Json` (source-generated or compact). Never use `Newtonsoft.Json`.
- **Sub-Millisecond Loading:** Loading a player is a single clustered index seek:
  `SELECT data FROM characters WHERE name_normalized = @name LIMIT 1;`
- **No Blocking Disk I/O:** Never call blocking file I/O on the main pulse loop. Autosave and character persistence run asynchronously via background workers or asynchronous repository methods.

---

## 8. Modern Cryptography & Authentication Standards

- **Zero Legacy Hashes:** Completely eliminate 1990s Unix DES `crypt()` and unsalted MD5.
- **Password Hashing:** Use **Argon2id** (via `Konscious.Security.Cryptography.Argon2` or modern platform bindings) as the mandatory password hashing algorithm:
  - Salt: Minimum 16 bytes generated using `System.Security.Cryptography.RandomNumberGenerator`.
  - Tuning targets: Memory >= 64 MB, Iterations >= 3, Parallelism >= 2 threads.
- **Cryptographic Randomness:** Never use `System.Random` for security, tokens, salt generation, or secret material. Always use `RandomNumberGenerator.GetBytes()` or `RandomNumberGenerator.GetInt32()`. (`Random.Shared` is strictly reserved for gameplay dice rolls and combat calculations).
- **Constant-Time Verification:** Use `CryptographicOperations.FixedTimeEquals()` for comparing authentication tokens or password hash bytes to protect against timing attacks.

---

## 9. Connection Lifecycle & OLC Modal Handling

- **State Pattern for Descriptors:** Use a state machine (`CON_GET_NAME`, `CON_GET_OLD_PASSWORD`, `CON_PLAYING`) on `DescriptorData` rather than polluting the gameplay interpreter.
- **Modal Interpreter Stack for OLC:** When builders enter Oasis OLC (`redit`, `medit`, `oedit`), push a dedicated `IInterpreter` onto the descriptor's modal stack. Popping it on `done` restores standard game commands without altering character state.
- **WebSocket Protocol:** Binary/UTF-8 frames over WSS. Client renders in `xterm.js` via browser. Password masking handled via client/server control messages rather than Telnet `IAC WILL ECHO`.

---

## 10. CLI & Build Commands for Verification

- **Build Solution:** `dotnet build RotMud.slnx`
- **Automatic Verification Loop:** `tools/test-unit.sh` and `tools/test-integration.sh`. Unit and integration are the **only** suites that run automatically after a feature is implemented.
- **On Demand Only:** `tools/test-e2e.sh`, `tools/test-security.sh`, `tools/test-perf.sh`, `tools/test-all.sh`, `tools/coverage.sh`, `tools/mutation.sh`, `tools/fuzz.sh`, `tools/playwright-install.sh`, `tools/k6.sh <scenario>`, `tools/smoke.sh`, and `tools/security-check.sh`. Run one of these when the user asks for it or when a release or scheduled gate is being run deliberately. Never run them as part of the automatic feature loop, and never report a feature as unverified because one of them was not run.
- **Run Specific Test Filter:** `dotnet test --project tests/RotMud.Tests.Unit/RotMud.Tests.Unit.csproj --filter "FullyQualifiedName~AreaLoaderTests"`
- **Run Server:** `dotnet run --project src/RotMud.Server/RotMud.Server.csproj`

---

## Unit Testing Standards

- **No filler tests:** Never generate tautological assertions (e.g., `assert 1 == 1`), tests for trivial getters/setters, or tests that merely assert mock configurations.
- **Test behavior, not boilerplate:** Every test must exercise actual production logic and be capable of failing if that logic breaks.
- **Focus on high-signal cases:** Prioritize edge cases, boundary values, state mutations, and error handling over happy-path padding.

---

## 11. Living Documentation Maintenance (ROADMAP.md & CHANGELOG.md)

- **Mandatory on Every Change:** Whenever a feature is implemented, changed, or removed, update `ROADMAP.md` and `CHANGELOG.md` in the same change. A task is not complete until both files reflect the work.
- **ROADMAP.md (the plan):**
  - Check off the matching milestone (`- [ ]` -> `- [x]`), or mark it `- [/]` while in progress.
  - Update the phase marker (`[STATUS: NOT STARTED | IN PROGRESS | COMPLETE]`).
  - Keep milestone text, dependencies, and the remaining-work ledger current. History does not go here.
- **CHANGELOG.md (the one log):**
  - Append a chronological entry under `## Development log` using `YYYY-MM-DD: [Implemented|Modified|Removed|Architectural Decision|Verified] - Description`.
  - Add player-visible changes under `## [Unreleased]` using Keep a Changelog categories: `Added`, `Changed`, `Removed`, `Fixed`, `Security`.
  - Move entries into a versioned section only when a release is cut.
- **Never Rewrite History:** Superseded decisions receive a new `[Architectural Decision]` entry instead of editing old ones.
- **Scope:** Documentation updates are part of the change, not an optional follow-up. The commit message comes after them, per section 12.

---

## 12. Commit Message, Last

Green tests and updated docs are not the finish line: the change is finished when the commit
message that describes it is ready. Keep that order, and do not skip a step.

1. Lint every new or changed maintained source file, shell script, and Markdown document before
   proposing a commit. Use the commands in `CONTRIBUTING.md`: .NET analyzers and `dotnet format`
   for C#, Clang for C, Ruff for Python, ESLint for JavaScript, HTML-validate and Stylelint for
   web markup and CSS, SQLFluff for SQL, ShellCheck for shell, and markdownlint for Markdown.
   Correct findings and rerun the applicable checks. A missing tool or failed check is
   a blocker, not a pass. Preserve the read-only reference tree, vendored code, generated files,
   and historical changelog text; use documented exclusions rather than rewriting them.
2. `dotnet build RotMud.slnx` is clean and the unit and integration suites pass:
   `tools/test-unit.sh` and `tools/test-integration.sh`. The other classifications run on demand,
   never as part of this step.
3. `ROADMAP.md` and `CHANGELOG.md` are updated (section 11).
4. A Conventional Commit message for the finished change is proposed.

- **Never commit, push, stage, or rebase on your own.** Do not run `git add`, `git commit`, `git push`, or `git rebase` unless the user asks for it. Present the message and the commands so the user reviews and runs them.
- **Format:** `<type>(<scope>): <summary>`, imperative mood, lowercase, no trailing period, subject of 72 characters or fewer.
- **Types:** `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `chore`, `build`, `ci`.
- **Scopes:** the affected area, for example `core`, `io`, `commands`, `scripting`, `server`, `tests`, `docs`, `persistence`, `spells`, `specials`. Omit it when the change covers the whole repository.
- **No milestone numbers in the subject.** The checkbox in `ROADMAP.md` is where a milestone belongs. Write `fix(commands): resolve kic to kick before kill`, not `fix(commands): resolve kic to kick (4.1)`.
- **Body:** one to three lines saying why the change was needed, wrapped near 75 characters, separated from the subject by one blank line. Omit it when the subject already says why.
- **Footer:** `BREAKING CHANGE:` only when a public shape genuinely changes.
- **One commit per change.** A mixed bag of refactor, feature, and docs edits in one message hides all three.

Example:

```text
fix(combat): apply the backstab and circle multipliers

one_hit never applied the two bonuses after the victim's state, so both
skills landed as an ordinary blow.
```

---

## 13. Source Fidelity Contract (rot14-src)

These are the C-side contracts the port must honor. Where the C source and an earlier draft disagree, the C source wins.

- **Area section dispatch (`boot_db`, `db.c`):** `$`, `AREA`, `AREADATA`, `HELPS`, `MOBOLD`, `MOBILES`, `MOBPROGS`, `OBJOLD`, `OBJECTS`, `RESETS`, `ROOMS`, `SHOPS`, `SOCIALS`, `SPECIALS`.
- **Dual record formats:** `#MOBOLD` (4 strings, no race, wealth divided by 20) and `#MOBILES` (5 strings plus race); `#OBJOLD` and `#OBJECTS`. Detect and parse both.
- **Command table gating (`interp.c`):** each entry carries `position`, `level`, `tier`, `log`, `show`. An entry with `tier != 1` requires `class >= MAX_CLASS/2` (7) or `level >= LEVEL_HERO` (101).
- **Login state machine (`merc.h`, `comm.c`):** `CON_GET_NAME`, `CON_GET_OLD_PASSWORD`, `CON_GET_NEW_PASSWORD`, `CON_GET_NEW_RACE`, `CON_GET_NEW_SEX`, `CON_GET_NEW_CLASS`, `CON_GET_ALIGNMENT`, then `CON_PLAYING`.
- **Flag and token reading (`db.c`):** `fread_flag` accepts a leading `-` (negation), `|` (OR), and decimal digits in addition to letter bits. `fread_number` accepts `|` chaining. `fread_word` accepts `'...'` and `"..."` quoted forms.
- **Shared `act` field:** `ACT_*` (NPC) and `PLR_*` (player) occupy the same `char_data.act` bitfield; select by `IS_NPC`.
- **`affected_by` gaps:** bits `B`, `H`, `N`, and `O` are unused; there is no `AFF_SANCTUARY`.
- **Keyword matching:** `is_name` matches space-delimited keyword lists with prefix semantics.
- **Constants (`merc.h`):** `MAX_LEVEL = 110`, `LEVEL_HERO = 101`, `LEVEL_IMMORTAL = 102`, `MAX_CLASS = 14`; `POS_DEAD = 0` through `POS_STANDING = 8`.

---

## 14. Licensing Contract (Do Not Regress)

RotMud is a derivative of RoT 1.4, ROM 2.4, Merc Diku Mud, and DikuMud. The MIT licence in `LICENSE` covers only the original C# code; the upstream terms bind the whole repository and every running instance. Read `THIRD-PARTY-NOTICES.md` before touching anything in this list.

- **`rot14-src/` is read-only ground truth.** Never edit it, and never regenerate or reformat it, so the original copyright notices and licence files keep shipping with the build. The tree is the RoT MUD v1.4 with OLC 2023 archive published by <jordan@itbacon.com> on 11 September 2023; do not swap it for another archive, and record any provenance change in `THIRD-PARTY-NOTICES.md` together with its URL, size, and SHA-256.
- **Never stub out or retitle `credits`.** `do_credits` is defined as `help diku` (`act_info.c:2975`), and the DikuMud licence requires that command to report the original authors, their addresses, and a notice that they created DikuMud.
- **Never edit the `diku`, `merc`, `rom`, or `rot` help entries.** `diku` comes from `content/area/help.are`; `merc`, `rom`, and `rot` are shipped by `content/area/rot.are`, which the boot loads first, and `content/licensing.are` carries copies that answer only where a corpus lacks them. All four must stay readable at player level (`-1`).
- **Never trim `LoginOptions.Banner`.** It carries the DikuMud author names and the RoT and ROM "based on" notices, which all three upstream licences require on the login sequence.
- **No profit, no charging for the code or the game, and the game must stay publicly reachable** (Diku and RoT terms). These are operator duties, documented in the README and runbook.
- **Do not name the game ROM or Rivers of Mud** (ROM terms). `RotMud` is correct.
- **New ports carry an attribution header.** A file that ports C behaviour starts with the source path and copyright line, per `CONTRIBUTING.md` section 8.
- **`LicensingComplianceTests` is not optional.** If it fails, the compliance work broke; fix the code, not the test.
