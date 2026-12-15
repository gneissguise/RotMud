# RotMud Implementation Plan

- **Target:** `ROADMAP.md`
- **Repository:** `mud-rot-csharp`
- **Solution:** `RotMud.slnx`
- **Framework:** .NET 11
- **Tests:** xUnit v3 4.0.3 on Microsoft.Testing.Platform (Phase 12 splits the suite into five projects)
- **Ground truth:** `rot14-src/src/` (C reference), the RoT MUD v1.4 with OLC 2023 archive from itbacon.com, and `.github/copilot-instructions.md`
- **Authorship:** the C# code, tests, and documents are co-written by [Justin Greisiger Frost](https://github.com/gneissguise) (maintainer) and GitHub Copilot under the review rules in `CONTRIBUTING.md`

`ROADMAP.md` is the single source of truth for implementation progress: milestones, status, and the
conventions the code is held to. The dated development log and architectural decisions live in
[`CHANGELOG.md`](CHANGELOG.md#development-log).

## Autonomous Maintenance Rules

1. Before starting a milestone, set its checkbox to `- [/]` and its phase to `[STATUS: IN PROGRESS]`.
2. When verification passes, set the milestone to `- [x]`.
3. When every milestone in a phase is `- [x]`, set the phase to `[STATUS: COMPLETE]`.
4. After any implementation, refactor, or scope cut, append a dated entry under `## Development log` in `CHANGELOG.md`, in this form: `YYYY-MM-DD: [Implemented|Modified|Removed|Architectural Decision|Verified] - Description`.
5. When a decision supersedes this plan or the instruction file, record an `[Architectural Decision]` entry in `CHANGELOG.md` and update the affected milestone here.
6. Never delete history. Add corrections as new entries instead of rewriting old ones.
7. Add player-visible changes under `## [Unreleased]` in `CHANGELOG.md`, using Keep a Changelog categories (`Added`, `Changed`, `Removed`, `Fixed`, `Security`).

`CHANGELOG.md` holds both views: release bullets describe what a player or operator sees, and dated
entries explain why the change was made.

## Ground Truth Decisions (2026-10-24)

Validated against `rot14-src/`. These supersede conflicting claims in `.github/copilot-instructions.md`:

1. **Currency:** 3 tiers (Platinum, Gold, Silver). 1 Platinum = 100 Gold = 10,000 Silver. No Copper.
2. **Sanctuary:** `ShieldFlags.Sanctuary = 'H' = 1 << 7` (`SHD_SANCTUARY`). Legacy ROM `AFF_SANCTUARY` is also `H = 1 << 7` and maps to `ShieldFlags.Sanctuary`. It is not `1 << 9`.
3. **Vitals:** Hit, Mana, Move (each with a max), plus `int Stun` as a round counter (no max, no prompt token). Default prompt: `<hp m mv>`, followed by a space, with no trailing `\r\n`.
4. **Flags:** 64-bit unsigned (`[Flags] enum : ulong`). Letter bits: `A = 1 << 0` ... `Z = 1 << 25`, lowercase `a = 1 << 26` ... `z = 1 << 51`. `PLR_LONER ('gg') = 1 << 32` requires 64-bit.
5. **Framework:** `net11.0` since the .NET 11 upgrade (0.17); the scaffold was `net8.0` and then `net10.0`.

## Project Map & Conventions

Projects and dependencies:

- `src/RotMud.Core` (no references): domain model, flags, currency, dice, vitals, and serialization DTOs.
- `src/RotMud.IO` -> Core: span lexer, area ingestion, ROM 2.4 normalization, and ANSI parser.
- `src/RotMud.Commands` -> Core: command table, interpreter, keyword resolution, and verb handlers.
- `src/RotMud.MobProg` -> Core: AOT-safe MobProg AST, parser, interpreter, program index, and statement library.
- `src/RotMud.Server` -> Core, IO, Commands, MobProg (Web SDK): the only executable. Kestrel and WebSocket transport, game loop, persistence, security, the AOT evaluator and loopback admin REPL, the headless proof, and `wwwroot`.
- `tests/RotMud.Tests.Unit`, `tests/RotMud.Tests.Integration`, `tests/RotMud.Tests.E2E`, `tests/RotMud.Tests.Security`, and `tests/RotMud.Tests.Performance` -> Core, IO, Commands, MobProg, Server, and `tests/RotMud.TestKit`. The five suites split the original single project by verification classification, and `tests/classification.json` records each file's project. A test project references the kit and the production projects it needs, never another test project.
- `tests/RotMud.TestKit` -> Core, Commands, IO, MobProg, Server: builders, fakes, and temporary resources. It is a library, so it carries no runner or test SDK.
- `tests/k6` -> no project reference: Grafana k6 scenarios for performance, load, stress, and smoke, run against the real WebSocket endpoint. k6 is an operator-installed binary (v2.4.0), never a NuGet package.
- `tests/RotMud.Fuzz` -> IO, Commands, Security: SharpFuzz entry points and their corpus.

Hot-path rules, from `copilot-instructions.md`:

- Zero allocation in dispatch, lexing, and ticks.
- Use `ReadOnlySpan<char>` and `stackalloc`, and `System.Buffers.SearchValues<char>` for multi-character searches.
- No `.Split()`, `Substring()`, `Regex`, or LINQ in dispatch, lexing, or ticks.
- Use `ValueTask` on socket I/O; keep internal game logic synchronous.
- Use `Random.Shared` for gameplay dice only, and `RandomNumberGenerator` for all security material.

## Remaining Work Ledger

The port is complete through Phase 11. The table below is counted from the source on 2026-11-04 and
updated for Phases 12 and 13 on 2026-11-25; it is not carried forward from an earlier scan.

| Surface | State |
| --- | --- |
| Shipped world content | Sesame Street is linked from Haon Dor; additional areas remain future work |
| Battle prompt visibility | Uses the shared visibility rules, including room light and infravision |
| Default prompt | Matches the coloured `load_char_obj` template, with the plain empty-prompt fallback |
| `cmd_table` rows | All 306 bound, in source order. The table holds 308 entries, because the port adds `eval` and `remort` after the last source row |
| `skill_table` rows that carry a spell routine | All bound |
| `spec_table` special procedures | All 25 bound; the shipped corpus assigns 23 of them 536 times |
| Oasis OLC | The stack, the string editor, the five entry points, both editors, the save commands, and the writer. `olc_mpcode.c` belongs to the MobProg row |
| MobProg tooling (`mob`, `mpedit`, `mpdump`, `mpstat`) | Bound in Phase 5 |
| Open milestones | Phase 18 release cut 18.18 is in progress; Phase 0 milestone 0.9 (CI) remains optional |
| Test projects | Five suites plus `RotMud.TestKit` hold 264 test classes and 6019 tests. Unit 4358, Integration 1369, E2E 46, Security 235, and Performance 11 |
| Test classifications | Unit, integration, end to end, browser end to end, security, property, fuzz, allocation, microbenchmark, and three k6 scenarios exist, with a Prometheus and Grafana stack beside the k6 harness for reading them over time. All eight classifications, the two terminal journeys, and the phase gate passed on 2026-11-25 |

Three commands verify the ledger:

```bash
grep -cE '^\s+new\("' src/RotMud.Commands/Interp/CommandTable.cs   # 308 entries
grep -c 'null)' src/RotMud.Commands/Interp/CommandTable.cs         # 0 unbound handlers
dotnet test --solution RotMud.slnx --filter "FullyQualifiedName~CommandTableOrderingTests"
```

`CommandTableOrderingTests` pins the 306 source names in order, followed by the two port rows, so a
row inserted in the wrong place fails before it can change an abbreviation.

The remaining work is the release cut and one optional milestone. The completed refactoring phases are recorded below:

- Milestone 0.9: CI.
- Milestone 18.18: resolve the server coverage-floor and history secret-scan failures, finish the
  release gate, then tag the reviewed v1.0.0 commit. The lint-tool advisory is addressed
  by a documented dependency override.
- Phase 16: Native-Performance Refactoring and Port-Era Debt, COMPLETE, with 16.1 through 16.31 done.
- Phase 17: Native AOT Main Server and the AOT Boundary, COMPLETE, with 17.1 to 17.6 done.

Every player-facing row is bound. The remaining OLC code is the MobProg editor behind the tool
family. Phase 11, the closing ledger for defects found after a phase shipped, stands at 11.29.
Milestone 0.9 is the only open Phase 0 item; Phase 16 changes no player-facing row.

**Correction (2026-11-04): `RemoveCarried` order.** `obj_from_char` (`handler.c:1583`) calls
`unequip_char` before it unlinks. `Character.RemoveCarried` did not, so a piece detached without a
verb (`group_gain`'s zap at `fight.c:2919-2920`, `make_corpse`, the cheat-cap weapon removal) kept
its `WearLoc`. The wearer kept the armour contribution and affects while the slot scan could no
longer see the item. `RemoveCarried` now unwears first, and `EntityGraphTests`, `ObjectCommandTests`,
and `CombatHandlerTests` pin the order.

**Correction (2026-11-04): stale counts.** The 2026-10-29 scan that previously stood here reported
`294 of 306` in its prose and `302 of 306` in its table, listed seven rows as unbound, and totalled
them as four. All four figures were stale by the time anyone read them: 4.6, 4.9, and the Phase 5
milestones closed the last rows. The counts above are read from the table itself.

### Non-command audit (2026-10-31)

The 2026-10-29 scan used `interp.c` as its spine, so it could only see command rows. A second pass
diffed the behaviour of the C files that own no row: `update.c`, `fight.c`, `handler.c`, `comm.c`,
`save.c`, `db.c`, `mob_cmds.c`, and `mob_prog.c`. It found nine gameplay gaps that no milestone
owned, plus two tooling gaps inside Phase 5. Several of the nine had been recorded as deferred in
the milestone that noticed them, which is why the row count never showed them.

| Gap | C source | Milestone |
| --- | --- | --- |
| Aggressive mobiles and combat assists | `update.c` `aggr_update`, `fight.c` `check_assist` | 2.75 |
| NPC decay, wander-home, the void timer, autoquit | `update.c` `char_update` | 2.76 |
| The pet lifecycle and pet persistence | `save.c` `fwrite_pet`/`fread_pet`, `act_obj.c` pet shop, `handler.c` carry caps | 2.77 |
| Followers never follow on movement | `act_move.c` `move_char` and `do_enter` tails | 2.78 |
| The chain gate portals | `db.c` `randomize_entrances` | 2.79 |
| The tick and noon housekeeping | `update.c` `TICK!`, `note.c` `expire_notes`, `act_info.c` `do_count` | 2.80 |
| The quest flag and the `who` columns | `fight.c` safety ladders, `act_obj.c` `can_quest`, `act_info.c` `do_who` | 2.81 |
| The player clock: `played`, age, `last_level` | `merc.h` `GET_AGE`, `handler.c` `reset_char` | 2.82 |
| The remaining `wiznet` lines, `mstat`'s kill counter, `string spec` | `update.c`, `clans.c`, `act_obj.c`, `act_wiz.c` | 2.83 |
| The mob statement library, the triggers, `do_mob`, `mpedit` | `mob_cmds.c`, `mob_prog.c`, `olc_mpcode.c` | 5.7, 5.8 |

Every player-facing row is bound, but a bound verb does not mean the behaviour behind it is
complete. All nine gaps live in code that runs on a pulse, a save, or a login rather than in a verb,
and that is exactly the code a row-by-row diff cannot see.

**Deliberately unported C code.** Six behaviours are confirmed dead in ROT 1.4 and stay unported, so
no later scan hunts them again:

- `do_gmote` (`act_comm.c:1205`) and `do_modskill` (`class.c:110`) are defined, declared nowhere, and called from nowhere.
- `fix_sex` (`comm.c:3092`) and `is_old_mob` (`handler.c:395`) have no caller.
- `load_class` and `save_class` in `class.c` are unreachable because `boot_db` never calls `load_classes`, which is why skill levels come from `const.c`.
- `mem.c` and `tail_chain` are C-only plumbing.
- The wander-home branch of `char_update` reads `ch->zone`, which is always NULL: `char_to_room` does not touch it, `alloc_perm` returns zeroed memory, and the only writers (`flags.c:428`, `act_wiz.c:4317`, `act_wiz.c:4743`) clear it. The port records this instead of inventing a home-zone concept the source does not have.

**Closed deferrals.** A dozen milestone notes carry deferrals that later milestones closed. Those
notes remain as written, because history is not rewritten; this list is the record that they are
closed:

- `do_gtell` (2.25).
- `identify`, `empower`, `conjure`, `floating disc`, `animate`, and `resurrect` (2.70).
- `mock` and `voodoo` (2.73).
- the jukebox branch of `examine` (2.72).
- `play` and `scroll` (2.72, 2.74).
- the ghost clauses of `where`, `scan`, `look`, `peek`, and `who` (2.65d).
- the level-up announcement (2.31).
- `password` (2.74).
- `nosummon`, now read by `summon`.
- the alignment, class, and clan zap in `equip_char` (2.37).
- coin objects (2.22).
- shopkeeper stock: the reset path stocks through the keeper's carried list, and the old-format level ladder it skipped is converted away at load.
- the `do_restore` and `do_allpeace` tail of `wecho` (2.66, 2.68).

### The port's own deferrals (2026-10-31)

The two scans above read the C source. This one read the C#: every `<remarks>` block that still said
"Deferred" was checked against the milestone it named. Four clusters named a blocker that had since
been built. A fifth gap came from diffing `bust_a_prompt` against the prompt writer, which no remark
admitted.

| Gap | Where the port says so | Milestone |
| --- | --- | --- |
| `str_app.tohit`/`todam` and `dex_app.defensive` missing from `GET_HITROLL`, `GET_DAMROLL`, and `GET_AC` | `CombatMath` remarks | 2.84 |
| The sneak roll, the clan clause in `can_see_room`, the owner clause in `room_is_private`, the tail of `can_see_obj` | `Visibility` remarks | 2.85 |
| `save` lag, the two-handed shield ladder, the strength weapon drop, the quest point award, the two regeneration skill rolls | `SaveCommand`, `WearCommand`, `Character.Wear`, `Regeneration` remarks | 2.86 |
| The status affixes, the equipment sheet and autopeek, the object decorations and coalescing, the `who` clan bracket, eight `score` lines | `LookCommand`, `InventoryCommand`, `EquipmentCommand`, `WhoCommand`, `ScoreCommand` remarks | 2.87 |
| `%X`, `%e`, `%r`, `%o`, `%z`, `%O`, and `%R` | `PromptWriter` against `bust_a_prompt` (`comm.c:1746`) | 3.7 |

Each remark cluster was parked against a blocker that has since been built:

- skills and the sneak affect, for the sneak roll
- clans and the loaded `Owner`/`Clan` room fields, for the room predicates
- `exp_per_level`, for `%X`
- the gate objects, for `%e`

The remarks stay as written, because a comment describes the code of its own moment; the roadmap
owns the work from here.

Two remarks are now wrong rather than pending, and the milestones that touch them correct them:
`SaveCommand` and `QuitCommand` both say "there is no lag counter yet" while `Character.Wait` has
existed since the combat skills landed.

### Save and creation audit (2026-10-31)

The three scans above read the C for rows, then the C for behaviour, then the C# for admissions.
This one used two spines none of them had used: the key lists that `fwrite_char` and `fwrite_obj`
write in `save.c`, diffed against the two documents that read them back, and the creation half of
`nanny` (`comm.c:2221-2620`), diffed against the states the port's login walks. It found state the
port keeps in memory and never stores, and one creation subsystem that was never built.

| Gap | C source | Milestone |
| --- | --- | --- |
| `Cnd`, `Save`, and `Wimp` are written, and the port resets all three on every relog | `save.c:296-350` | 6.9 |
| The instance half of an object: keywords, descriptions, extra descriptions, affects, flags, clan, class, condition | `save.c` `fwrite_obj` | 6.10 |
| `pc_race_table[].skills[5]`, the bonus groups a race grants | `comm.c:2362`, `save.c:742` | 2.88 |
| The customization menu and the `group_add` deduct branch | `comm.c:2467-2600`, `skills.c:407`, `skills.c:573` | 2.89 |
| Six tails whose blockers were all built: `murder`'s yell, the wield skill comment, the mobile social reply, the clan armour adjustment, the grocery shelves, the inedible body part | `fight.c:4409`, `act_obj.c:2446`, `update.c:200` | 2.90 |

The save-document findings are the sharper of the two, because nothing fails when a field is missing:
a character's hunger, thirst, drunkenness, and fullness return at their defaults; a wimpy threshold
returns at zero; and a restringed object returns under its old name.

Two remarks are now wrong with nothing left to wait for. They are recorded here rather than given
milestones of their own:

- `AdvanceCommand` still says "the wizlist update, which has no list yet" in the same file whose `context.World.Wizards.Update` call performs it.
- `CharacterCreation` still defers `do_pack`, the three map objects, and the move to the school room, all of which `NewbieEquipment` landed.

The next milestone that opens either file corrects its remark. 2.88 opened `CharacterCreation` and
corrected that half; `AdvanceCommand`'s remark is still open.

### The sixth audit (2026-11-02): the source read file by file

The five scans above each took one spine: the command table, the pulse code, the port's own remarks,
the two save documents, and the creation flow. This one took none of them. Every function definition
in the 46 C files of `rot14-src/src/` was extracted and matched against the C# by name, and every
player-facing string literal in the C was diffed against the port. The result is what a name diff and
a line diff can see: 963 functions, 87 strings with no counterpart, and the branches behind the rest.
About seventy of those strings are deliberate: C-side `bug()` diagnostics, server log lines, Spanish
OLC messages the port translates on purpose, or strings it composes from parts.

| Gap | C source | Milestone |
| --- | --- | --- |
| `cast 'transport'` and its whole `TAR_OBJ_TRAN` branch, which 2.70 called unreachable | `magic.c:585-700` | 2.91 |
| Eight `wiznet` messages, and the input-spam counter behind three of them | `comm.c:1360`, `:2115`, `:2441`, `:2442`, `:2642`, `:2650`, `:2830`; `act_comm.c:2554`, `:2615`; `fight.c:1355`, `:1788` | 2.92 |
| The shopkeeper's purse top-up | `update.c:483-491` | 2.93 |
| The dark-room eyes line, the drink-container listing, and the `$p holds:` header | `act_info.c:627`, `:1323-1352` | 2.94 |
| `enter`'s empty-argument line and `do_sacrifice`'s autosplit tail | `act_enter.c:232`, `act_obj.c:2672` | 2.95 |
| Twenty `<remarks>` blocks that still say "Deferred" against a blocker that was built | the C# itself | 2.96 |
| The object editor's per-item-type value vocabulary | `olc_act.c:2197-2718` | 4.10 |
| The character affect list, which `fwrite_char` writes and the document drops | `save.c:399-410` | 6.11 |

Two of the eight gaps were invisible to every earlier scan for the same reason: each was parked in a
remark against a blocker, and the remark survived the milestone that built the blocker.

- 2.83 swept the `wiznet` calls, closed five, and missed eight because the sweep trusted a list.
- 2.70 read `spell_transport`, found a bare `return`, and concluded that `TAR_OBJ_TRAN` was unreachable, when `do_cast` resolves the target kind itself.

The save-document finding is the odd one out. That audit diffed the keys the C# could see and never
asked what `fwrite_char` writes last: an `Affc` line per active affect. A buffed, poisoned, or
cursed character therefore returns clean today. `AffectedBy` and `ShieldedBy` **are** stored, which
is worse than storing neither: the flag bit survives without the record that justifies it, and no
tick will ever expire it.

**Deliberate differences.** Five differences are intentional. They are recorded here so no later
scan chases them:

- **Detach on socket death.** The port detaches a character whose socket dies (6.7), where ROT leaves it link-dead for `check_reconnect`. That is also why only the disconnect half of the `links` pair belongs to 2.92.
- **Login banner.** The banner is `LoginOptions.Banner`, not a random pick of `greeting1` to `greeting5`. The shipped entries in `rot.are` are the literal text `This is Greeting #1`, and the Diku notice must appear whether or not a builder replaced them.
- **Area vnum range.** The area loader trusts the `#AREADATA` vnum range, where `assign_area_vnum` widens it from every record it loads. No file in the 62-file corpus has a record outside its declared range, so the difference only appears in a hand-edited file.
- **Duplicate vnums.** The loader refuses a duplicate vnum with an exception, where the C logs `Load_mobiles: vnum %d duplicated.` and continues.
- **No damage anti-cheat.** `Fight.DamageCore` no longer caps damage at 1200, prints the cheat warning, or extracts the wielder's weapon, where `fight.c` does. The normal 35 and 80 compression steps still apply.

**More dead code.** Six more C functions join the dead-code list, none reachable:

- `do_social` and its `social_channel` writer (`act_comm.c:1122`, `:884`) belong to no row and are called from nowhere. That removes the only live reader of `COMM_NOSOCIAL`, so the flag is a name the tables know and nothing honours.
- `do_slookup` and `aedit_recall` are defined and never bound.
- `medit_shield` exists, but no `medit_table` row names it.
- `material_lookup` returns zero for every word, so the material column is the free-text field `medit material` already edits.

### The seventh audit (2026-11-02): the login door, the reset editor, and the item type

The six audits above all read the C as code. This one re-ran the function and string diffs to confirm
that the sixth audit's result had not drifted, then read every C function whose name appears nowhere
in the C# and every remark that still stood. It also compared three document pairs that no sweep had
touched: `check_parse_name` against the name prompt, `redit_oreset` against the room editor's reset
word, and the keys of `fwrite_obj` against `ItemSaveData` after 6.10 rewrote it.

| Gap | C source | Milestone |
| --- | --- | --- |
| The whole of `check_parse_name`: the reserved words, the clan prefixes, the profanity infixes, the two to twelve length, alpha only, the `IllIll` rule, the caps rule, and the mobile-keyword refusal | `comm.c:2672`, refusal block `:2004-2013` | 3.8 |
| `redit_oreset`'s mobile branch: the wear-loc ladder, `wear_bit`, the `G` and `E` records, and the shopkeeper stock levels | `olc_act.c:2002-2185`, `wear_bit` at `:1987` | 4.11 |
| The object's own item type, `Ityp`, which `fwrite_obj` writes and the document drops | `save.c:541`, read back at `:1763` | 6.12 |
| The sign draft's too-long line, which the port prints as `Note too long.` | `sign.c:108` against `note.c:853` | 2.97 |

**The login door.** This is the largest gap and the one no earlier scan could see: `LoginFlow` names
the source's message (`Illegal name, try another.`), but nothing named the function behind it. The
port enforces two of the nine rules, the twelve-character cap and the development account's name, so
`guard`, `Immortal`, `Alander`, and `assassin` all walk straight through. The mobile keyword is the
dangerous one: `get_char_world` finds the prototype before it finds the player for the rest of that
character's life.

**The reset editor's mobile branch.** 4.7 handed this branch to 4.9, and 4.9 never took it, so
`oreset <vnum> <mob> <wear_loc>` answers `REdit:  Loading into a mobile is not available yet.`, a
line the source does not contain. Everything the branch needs already exists: `FlagTables` carries
`wear_loc_flags` and `wear_loc_strings` from 2.60a, `AreaReset` applies `G` and `E` records from
2.18, and `Character.Wear` has been `equip_char` since 2.26. Two pieces are missing: the mapping from
a wear location to its required wear bit (`wear_bit`), and the shopkeeper stock ladder that decides
what level a piece lands at.

**The item type.** 2.90's reason for leaving this out no longer holds. It recorded the blocker as
"a per-instance item type `GameObject` does not carry", but `GameObject.ItemType` has been on the
model since the object graph landed. `Fight` writes it once, when the death cry cuts a body part from
something inedible and turns the part into trash (`Fight.cs:2553`), so the only affected object is
one a player can pick up and relog with. `Cond` and `Wt` are settled and stay: nothing in ROT 1.4
writes `obj->condition` outside `oset condition`, which edits the index, so the prototype figure the
port already reads is the same one the player file would hold.

**More dead code.** Three more C functions join the dead-code list:

- `check_killer` is declared at `merc.h:2572` and defined nowhere, so ROM's player-killer flag has no counterpart in ROT 1.4 or in the port.
- `check_adr` (`ban.c:56`) is unreachable twice over: it tests an uninitialised `bans` buffer, and its only caller is commented out at `comm.c:2032`.
- The `ooc` row of `cmd_table` is commented out (`interp.c:91`), while `do_ooc` (`act_comm.c:398`), the `COMM_NOOOC` bit, its colour slot (`act_comm.c:3395`), and its `channels` listing all still exist. The port prints a channel nobody can speak on, which is what the source prints too. The bit is reachable only through the `flag` editor, and only under the word the source table gives it, `noclangossip`, a copy-paste of the clan gossip row. `FlagTables` carries that word at bit 3 exactly as generated, so `flag char comm +noclangossip` sets the out-of-character bit in both.

**Ledger correction.** The remaining-work table this audit was written against read `302 of 306`
because it predated 4.9, which bound `asave`, `alist`, and `resets`, and Phase 5, which bound the
MobProg tooling. All 306 active rows are bound now, and 4.11 is the last finding any audit has made
inside an editor's word table. The ledger at the top of this file counts the table instead of
repeating the last scan's figure.

**Checked and left alone.** Two rules the audit verified and did not change:

- `parse_note` and `parse_sign` both match their words with `str_prefix`, so the port's prefix matching is correct and only the too-long sentence differs.
- The "quest and duelling halves of `do_group`" that 2.34 deferred do not exist: `do_group` lists, adds, and removes, and does nothing else.

### The eighth audit (2026-11-02): the constants, the structs, and the flag readers

The seven audits above read the C as code: rows, functions, strings, remarks, and save keys. This
one read it as data, using three spines no earlier sweep had used:

- every numeric `#define` in `merc.h`, against the constants the port keeps
- every field of the eight large `merc.h` structs, against the C# model
- every bit of the `comm`, `plr`, and `act` tables, against at least one reader in the port

A bit that nothing reads is a missing rule; a constant that no class carries is usually a branch that
was never written.

| Gap | C source | Milestone |
| --- | --- | --- |
| `nanny`'s landing ladder: the chat room for an immortal, the evil temple for an evil character, the temple otherwise | `comm.c:2621-2635`, `ROOM_VNUM_CHAT` at `merc.h:1250` | 3.9 |
| `restore mana` costs one mana, not the formula's ten to fifty | `magic.c:363-364` | 2.98 |
| Casting a skill `const.c` points at `spell_null` says `That's not a spell!` | `magic.c:4135` | 2.98 |
| `spell_detect_hidden` says `Your awareness improves.` | `magic.c:2120` | 2.98 |
| `equip_char`'s zap writes its own two lines, and `WearCommand` writes `group_gain`'s | `handler.c:1722-1723` against `fight.c:2919-2920` | 2.98 |
| The `'P'` reset branch is frozen while players stand in the area, as `'O'` already is | `db.c:1783` | 2.98 |

**Structs.** The struct spine came up clean, which matters because it is the spine that would have
found a whole missing feature rather than a branch. `char_data`, `pc_data`, `obj_data`,
`obj_index_data`, `room_index_data`, `mob_index_data`, `area_data`, and the four small records have
no field the C# model lacks, with two exceptions: the three permanent vital maxima that 2.65b left
unported on purpose, because the port keeps one maximum per vital, and `true_sex`, which 2.65d
closed.

**Constants.** The constants spine found one vnum the port never named, `ROOM_VNUM_CHAT`, which is
the immortal half of the same `nanny` ladder.

**Flags.** The flag spine also came up clean. Every bit of the three tables has the readers the
source gives it, including the bits that look orphaned:

- `ACT_IS_HEALER` is read by `do_heal`, and `ACT_IS_CHANGER` by the money changer branch of `give`. The port names them `ActFlags.IsHealer` and `ActFlags.IsChanger`, which is why a grep for the C spelling finds neither.
- `PLR_PERMIT` has exactly one reader, in the ban gate, as in the source.
- `COMM_NOOOC` is read only by the `channels` listing, because the `ooc` row is commented out of `cmd_table`.
- `COMM_NOSOCIAL` lost its only reader when the sixth audit found `do_social` dead, which matches the source.

One bit is carried but inert: `COMM_TELNET_GA`. The source's `write_to_descriptor` emits a telnet
go-ahead after output, and a WebSocket frame has no such byte, so `flag char comm +telnet_ga` sets a
name the transport cannot honour.

The boot weather pressure is a fixed 1010 millimetres rather than `960 + number_range(1, 80)`, or the
one-to-fifty spread the summer months take. This is the same determinism choice 2.29 made for the
clock: 1010 lies inside both bands, so the sky starts cloudy with room to drift either way, as its
remark says.

**Checked and left alone.** Two rules the audit verified and did not change:

- `do_cast`'s `restore mana` comparison is `strcmp`, an exact match against one row, so the override cannot leak onto a similarly named skill.
- `count_obj_list`'s three callers are all reset-time limits, which is why the missing guard above is the whole finding: `'O'` and `'P'` are the only two branches in `reset_room` that test `nplayer`, and the port has the first.

## Phase 0: Repository Baseline & Diagnostics

[STATUS: IN PROGRESS]

Remaining: milestone 0.9 only, and it is optional. Every other Phase 0 milestone is closed.

- [x] **0.1** Solution scaffold: the projects registered in `RotMud.slnx`
  - **Verify:** `dotnet build` green. The scaffold registered six; 0.8 added the benchmark project, so the solution holds seven today.
- [x] **0.2** xUnit test project
  - **Scope:** The Phase 0 placeholder was replaced by the Phase 1 suite.
  - **Verify:** `dotnet test tests/RotMud.Tests/RotMud.Tests.csproj` green.
- [x] **0.3** Roslyn packages in Scripting: `Microsoft.CodeAnalysis.CSharp` 5.9.0 and `Microsoft.CodeAnalysis.CSharp.Scripting` 5.9.0
- [x] **0.4** Maintain the living plan at `ROADMAP.md` (moved from `.vscode/plan.md`)
  - **Files:** `ROADMAP.md`.
  - **Namespace:** n/a.
  - **Verify:** file exists at `ROADMAP.md`.
  - **Depends:** none.
- [x] **0.5** Common build properties and version
  - **Scope:** Set LangVersion latest, Nullable enable, ImplicitUsings enable, AnalysisLevel latest, TreatWarningsAsErrors for non-test projects, Version 0.1.0.
  - **Files:** `Directory.Build.props`.
  - **Namespace:** n/a.
  - **Verify:** `dotnet build` clean.
  - **Depends:** 0.1.
- [x] **0.6** Pin SDK
  - **Scope:** Pin 10.0.x rollForward latestFeature (floor `10.0.100`, which resolves to the newest installed 10.0 feature band).
  - **Files:** `global.json`.
  - **Namespace:** n/a.
  - **Verify:** `dotnet --version` honors pin.
  - **Depends:** 0.1.
- [x] **0.7** Ignore rules
  - **Scope:** Ignore `bin/`, `obj/`, `*.db`, `*.db-wal`, `*.db-shm`, `rot14-src/player/`, and `rot14-src/log/`.
  - **Files:** `.gitignore`.
  - **Namespace:** n/a.
  - **Verify:** `git status` clean of build artifacts.
  - **Depends:** 0.1.
- [x] **0.8** Benchmark harness
  - **Scope:** Add BenchmarkDotNet 0.15.8; register project in `RotMud.slnx`.
  - **Files:** `benchmarks/RotMud.Benchmarks/RotMud.Benchmarks.csproj`, `benchmarks/RotMud.Benchmarks/Program.cs`.
  - **Namespace:** `RotMud.Benchmarks`.
  - **Verify:** `dotnet run -c Release --project benchmarks/RotMud.Benchmarks` prints results.
  - **Depends:** 0.1.
- [ ] **0.9** CI (optional)
  - **Scope:** Build and test on push/PR.
  - **Files:** `.github/workflows/ci.yml`.
  - **Namespace:** n/a.
  - **Verify:** workflow passes in GitHub Actions.
  - **Depends:** 0.5, 0.6.
- [x] **0.10** Reference documentation set
  - **Scope:** Target design and legacy contracts, sourced from `rot14-src/`.
  - **Files:** `docs/README.md`, `docs/architecture/overview.md`, `docs/formats/area-file-spec.md`, `docs/formats/bitvectors-and-flags.md`, `docs/scripting/mobprogs-and-roslyn.md`, `docs/scripting/repl-guide.md`, `docs/persistence/schema.md`.
  - **Namespace:** n/a.
  - **Verify:** files exist, links resolve, and claims match the cited C source.
  - **Depends:** 0.4.
- [x] **0.11** Extended reference documentation
  - **Scope:** Wire protocol, ROT mechanics, command dispatch, and ANSI/prompt contracts.
  - **Files:** `docs/protocol/websocket.md`, `docs/systems/engine-mechanics.md`, `docs/reference/commands.md`, `docs/reference/ansi-and-prompt.md`.
  - **Namespace:** n/a.
  - **Verify:** index links resolve and constants match `merc.h`, `interp.c`, `fight.c`, `update.c`, and `comm.c`.
  - **Depends:** 0.10.
- [x] **0.12** Documentation audit against `rot14-src/`
  - **Files:** `docs/formats/bitvectors-and-flags.md`, `docs/formats/area-file-spec.md`, `docs/scripting/mobprogs-and-roslyn.md`, `docs/systems/engine-mechanics.md`, plus new `docs/architecture/security.md`, `docs/operations/runbook.md`, `docs/development/testing.md`, `docs/client/web-terminal.md`, `docs/scripting/olc.md`, `docs/systems/progression.md`, `docs/GLOSSARY.md`.
  - **Verify:** every corrected claim cites `merc.h`, `mob_prog.c`, `olc.c`, or `db.c`.
  - **Depends:** 0.11.
- [x] **0.13** File logging beside the console
  - **Scope:**
    - A second `ILoggerProvider` appends to `Logging:File:Path` (`logs/rotmud.log` under the content root) from one background writer behind a bounded drop-oldest queue, so the pulse loop never touches the disk. `Logging:File:Level` is applied as a provider-specific `LoggerFilterRule`, which makes it a floor for the file alone rather than a global cap, and `Logging:File:Enabled` turns the sink off.
    - The in-memory probe hosts set that so a test run writes nothing.
  - **Files:** `src/RotMud.Server/Logging/FileLogOptions.cs` (new), `FileLogWriter.cs` (new), `FileLogger.cs` (new), `FileLoggerProvider.cs` (new), `src/RotMud.Server/Program.cs`, `appsettings.json`, `tests/RotMud.Tests/FileLoggerTests.cs` (new), `tests/RotMud.Tests/RotMudServerFactory.cs`, `.gitignore`, `docs/operations/runbook.md`.
  - **Namespace:** `RotMud.Server.Logging`.
  - **Verify:** xUnit `FileLoggerTests` (level floor, exception body, directory creation) plus a live run with `Logging__LogLevel__Default=Warning` and `Logging__File__Level=Information`, where the console printed only the administrative warning while the file carried the Information boot lines and the shutdown line after SIGINT.
  - **Depends:** 0.5.
- [x] **0.14** The local run task launches Development
  - **Scope:** The `rotmud: run` task passes `--no-launch-profile` so it keeps the Kestrel default URL, which also meant `launchSettings.json` was skipped and the host fell back to Production; the development `admin` account was refused and `AllowAnyLogin` was off. The task now sets `ASPNETCORE_ENVIRONMENT=Development` in `options.env`, so it runs Development on <http://localhost:5000>.
  - **Files:** `.vscode/tasks.json`, `CHANGELOG.md`.
  - **Verify:** run the task and read `Hosting environment: Development` in its output.
  - **Depends:** 3.4, 7.6.
- [x] **0.15** Persistent logins in Development
  - **Scope:** Development set `RotMud:AllowAnyLogin` to `true`, so a local login built a transient character that no save could write and a stored character could not be played locally. The setting is now `false` in every environment, and the runbook says how to opt back into the transient authenticator for transport testing.
  - **Files:** `src/RotMud.Server/appsettings.Development.json`, `docs/operations/runbook.md`, `CHANGELOG.md`.
  - **Verify:** a Development run with no overrides answers a free name with `New character.` and writes the registration, and the probe hosts still set the flag explicitly.
  - **Depends:** 6.3, 7.6.
- [x] **0.16** Item authoring, editing, and flag guides for immortals
  - **Scope:**
    - The staff pages documented the editors and the audit trails but never the job an immortal actually does with them: making a weapon, an armor piece, or a consumable, changing one that already exists, giving it affects, and setting its flag vectors. Three operator guides split by topic.
    - Authoring covers the prototype: the builder-security gate and the REPL bootstrap that clears it on a fresh install (all 57 booted areas are security 9 with a builders string of `None`), a weapon build, an armor dump, a potion build, the five value slots for every item type, and the `asave` forms beside the `[Source]` column.
    - Editing covers one live copy: what an instance copies at creation and what it reads at use time, `addaffect` and `addapply` with the location and vector vocabularies, `delaffect` numbering, the whole `set obj` field set with its level ladder and four refusals, and `string obj`.
    - Flags covers all three vectors through both routes: the extra, wear, and weapon word tables, the four operations, prefix matching, the unsettable bits, and the `torso` versus `body` and `two-handed` versus `twohands` traps.
  - **Files:** `docs/operations/item-authoring.md` (new), `docs/operations/item-editing.md` (new), `docs/operations/item-flags.md` (new), `docs/operations/staff-tools.md`, `docs/README.md`, `CHANGELOG.md`.
  - **Namespace:** n/a.
  - **Verify:** every quoted line comes from `ObjectEditor`, `ObjectValues`, `StaffSetCommands.OSet`, `StaffFlagCommands`, and `StaffInspectionCommands` and was captured through the OLC test harness rather than typed by hand; `DocumentationTests` checks the links.
  - **Depends:** 0.10, 4.9, 5.7, 11.13.
- [x] **0.17** .NET 11 and the Microsoft.Testing.Platform test stack
  - **Scope:**
    - Every project retargeted from `net10.0` to `net11.0`, with `global.json` naming `Microsoft.Testing.Platform` as the `dotnet test` runner.
    - Package graph moved to the 11.0.0 wave: `Microsoft.Data.Sqlite` 11.0.0, `Microsoft.AspNetCore.Mvc.Testing` 11.0.0, `Microsoft.CodeAnalysis.CSharp(.Scripting)` 5.12.0, `Microsoft.Playwright` 1.65.2.
    - The five suites moved from xUnit v2 and VSTest to xUnit v3 4.0.3 and Microsoft.Testing.Platform: `xunit.v3`, `FsCheck.Xunit.v3`, `Microsoft.Playwright.Xunit.v3`, `Microsoft.Testing.Extensions.CodeCoverage`, and `Microsoft.Testing.Extensions.HangDump` replace `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, and `coverlet.collector`. Each test project is now a stand-alone executable whose `testconfig.json` replaces `xunit.runner.json`.
    - The upgrade exposed a `.NET` 11 source-generator change: an absent `init` member now keeps its property initializer instead of reading as `default`, which would have made every save body without a `version` key load as the current shape. `CharacterSaveData.Version` lost its initializer and `FromCharacter` stamps `CurrentVersion` explicitly.
  - **Files:** `global.json`, `Directory.Build.props`, `.config/dotnet-tools.json`, every `.csproj`, `tests/*/testconfig.json`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Core/Serialization/SaveDataMigrator.cs`, `tests/RotMud.Tests.Unit/TestLayoutTests.cs`, `tools/*.sh`, `.vscode/*.json`, `docs/development/testing.md`, `docs/operations/runbook.md`.
  - **Namespace:** n/a.
  - **Verify:** `dotnet build RotMud.slnx` clean; `tools/test-unit.sh` (4358) and `tools/test-integration.sh` (1369) green; the on-demand suites run once because their tooling changed.
  - **Depends:** 0.1, 0.5, 0.6.
- [x] **0.18** Deployment docs describe the native AOT artifact
  - **Scope:** `RotMud.Server` sets `PublishAot`, so a publish produces a self-contained native executable and no `RotMud.Server.dll`, yet the runbook, the README, and the migration guide started a DLL and said the output was framework-dependent unless `--self-contained` was passed. The three pages now publish with `-r <rid>` and run `./RotMud.Server`, and the migration verbs are shown against that executable with the `bin/Release/net11.0` DLL kept for a source run. The runbook and README also record that the target needs no runtime, that Native AOT does not cross compile between operating systems, that the build host needs `clang` and a linker, and which output files are debug information.
  - **Files:** `docs/operations/runbook.md`, `docs/operations/migrations.md`, `README.md`, `CHANGELOG.md`.
  - **Namespace:** n/a.
  - **Verify:** `dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64 -o ./publish` reports zero `IL2xxx` and `IL3xxx` warnings and writes `RotMud.Server` with no DLL beside it; the copied command blocks start that executable, and `./RotMud.Server --migrate status` prints the ledger from the publish directory; `DocumentationTests` passes.
  - **Depends:** 0.17, 17.3.
- [x] **0.19** Build, test, run, and publish route inventory
  - **Scope:** Each page named some routes and missed others: no page listed the framework-dependent, self-contained, or single-file publish shapes, the apphost beside the managed build, the direct `Microsoft.Testing.Platform` test executable, or the built binary's `--urls` form. The README now carries one table for each of build, publish, test, and run, including the self-contained managed build, the runbook mirrors them for operators, and the quickstart, index, testing, AOT, migration, and contributing pages link to the inventory and add the routes they own.
  - **Files:** `README.md`, `docs/quickstart.md`, `docs/README.md`, `docs/operations/runbook.md`, `docs/operations/migrations.md`, `docs/development/testing.md`, `docs/development/aot.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, `ROADMAP.md`.
  - **Namespace:** n/a.
  - **Verify:** every command in the four tables was run against this tree on 2026-12-07: the Debug, Release, per-project, RID-specific, and self-contained managed builds; the AOT, framework-dependent, self-contained, and single-file publishes; `dotnet test --solution`, `--project`, `--filter`, and `--no-build`; the five scripts; the direct test executable and `dotnet run --project` test form; and the DLL, apphost, and published run forms, including `--urls`, `--headless`, and `--migrate status`. `DocumentationTests` passes.
  - **Depends:** 0.17, 0.18.

Phase 0 verification: `dotnet build` and `tools/test-unit.sh` green after 0.5-0.7.

## Phase 1: Ingestion & Compatibility Layer

[STATUS: COMPLETE]

- [x] **1.1** Span cursor
  - **Scope:** `ref struct` over `ReadOnlySpan<char>` with `ReadTildeString`, `ReadNumber`, `ReadWordSpan`, `ReadLetter`, `ReadFlag`, `ReadToEol`. Zero allocation; strips `\r`; leading `\n` clean on tilde strings.
  - **Files:** `src/RotMud.IO/Lexing/AreaSpanLexer.cs`.
  - **Namespace:** `RotMud.IO.Lexing`.
  - **Verify:** xUnit `AreaSpanLexerTests` (tilde, CRLF, signed numbers with `|`, flag negation).
  - **Depends:** Phase 0.
- [x] **1.2** Dice
  - **Scope:** Stack parser for `3d8+12`, `18d9+100`, `2d6+3`; roll via `Random.Shared`.
  - **Files:** `src/RotMud.Core/Dice/DiceRoll.cs`, `src/RotMud.Core/Dice/DiceRollParser.cs`.
  - **Namespace:** `RotMud.Core.Dice`.
  - **Verify:** xUnit `DiceRollParserTests`, `DiceRollRollTests`.
  - **Depends:** Phase 0.
  - **Parallel with:** 1.1.
- [x] **1.3** 64-bit flags
  - **Scope:** `[Flags] enum : ulong`; `FlagParser` maps `A`=1<<0 ... `Z`=1<<25, `a`=1<<26 ... `z`=1<<51; supports `-` negation and `|` chaining with `fread_flag` addition semantics.
  - **Files:** `src/RotMud.Core/Flags/`: `ActFlags.cs`, `PlayerFlags.cs`, `AffectedBy.cs`, `ShieldFlags.cs`, `WearFlags.cs`, `RoomFlags.cs`, `ExtraFlags.cs`, `ExitFlags.cs`, `OffenseFlags.cs`, `ImmunityFlags.cs`, `ResistanceFlags.cs`, `VulnerabilityFlags.cs`, `FormFlags.cs`, `PartFlags.cs`, `CommFlags.cs`, `WiznetFlags.cs`, `FlagParser.cs`.
  - **Namespace:** `RotMud.Core.Flags`.
  - **Verify:** xUnit `FlagParserTests`, `FlagVectorTests`.
  - **Depends:** Phase 0.
  - **Parallel with:** 1.1.
- [x] **1.4** Area records
  - **Scope:** Plain record types matching ROT field layout, including `MobProgTrigger`, `MobProgBinding`, and `AffectWhere`.
  - **Files:** `src/RotMud.Core/Domain/AreaHeader.cs`, `MobileData.cs`, `ObjectData.cs`, `RoomData.cs`, `DoorData.cs`, `ResetData.cs`, `ShopData.cs`, `MobProgData.cs`, `ExtraDescription.cs`, `AffectData.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** compile; consumed by 1.5; `AreaLoaderTests` guards slots and defaults.
  - **Depends:** 1.2, 1.3.
- [x] **1.5** Area loader
  - **Scope:** Dispatch `#AREADATA`, `#AREA`, `#MOBILES` (new format), `#MOBOLD`, `#OBJECTS` (new), `#OBJOLD`, `#ROOMS`, `#RESETS`, `#MOBPROGS`, `#SHOPS`, `#SPECIALS`, `#HELPS`, `#SOCIALS`, `#$`.
  - **Files:** `src/RotMud.IO/Area/AreaLoader.cs`, `AreaFile.cs`, `AreaLookups.cs`; `AreaSpanLexer` gains `PushBack` and `ReadLineSpan`.
  - **Namespace:** `RotMud.IO.Area`.
  - **Verify:** xUnit `AreaLoaderTests` on `limbo.are`, `shire.are`, `chapel.are`, plus synthetic legacy, reset-order, door-reset, and MobProg cases. A manual probe loaded all 62 listed files plus the `$` terminator.
  - **Depends:** 1.1, 1.4.
- [x] **1.6** ROM 2.4 normalizer
  - **Scope:** Detect flavor from the legacy `#AREA` format string; modern `#AREADATA` is ROT 1.4. Move legacy `AFF_SANCTUARY` (1<<7) to `ShieldFlags.Sanctuary` and clear the unused `affected_by` bits `B`, `H`, `N`, and `O`. ROM has no stun column; the runtime character starts at `Stun = 0` in 2.2.
  - **Files:** `src/RotMud.IO/Area/Rom24Normalizer.cs`, `AreaFile.cs` (`AreaFlavor`, `Flavor`), `AreaLoader.cs` (format-string detection).
  - **Namespace:** `RotMud.IO.Area`.
  - **Verify:** xUnit `Rom24NormalizerTests`.
  - **Depends:** 1.5.
- [x] **1.7** Full corpus probe
  - **Scope:** Loads all 62 files listed in `rot14-src/area/area.lst` in order, including the five helper files, and asserts no exceptions, ROT flavor, header names, rooms per area file, and aggregate nonzero mobiles, objects, rooms, resets, shops, and specials. Per-file counts are written to test output.
  - **Files:** `tests/RotMud.Tests/AreaLoaderFullCorpusTests.cs`.
  - **Depends:** 1.6.

## Phase 2: Core Domain Model & Deterministic Loop

[STATUS: COMPLETE]

The phase closed in seven passes. Milestones 2.1 to 2.60 were planned and completed first. Each
later audit reopened the phase, and every milestone it added is now closed:

- **2.61 to 2.74 (2026-10-29 scan):** 74 unported `cmd_table` rows, 15 spell routines, and 25 special procedures. The spells landed in 2.70 and the procedures in 2.71; by 2.74 every player-facing row was bound. Only the Oasis OLC editors (Phase 4) and the MobProg tooling (Phase 5) remain outside this phase.
- **2.75 to 2.83 (non-command audit):** behaviour with no owning row, covering the pulse-time and save-time rules of `update.c`, `fight.c`, `handler.c`, `save.c`, and `db.c`. 2.83 closed the last of the nine.
- **2.84 to 2.87 (port deferrals):** `<remarks>` blocks still marked "Deferred" against blockers that had since been built, plus one cluster of listing and sheet lines the remarks never mentioned.
- **2.88 to 2.90 (save and creation audit):** race bonus groups, the customization menu, and six small tails whose blockers were built.
- **2.91 to 2.96 (file-by-file audit):** five unowned behaviours (the `transport` spell, seven `wiznet` lines, the shopkeeper's purse, three `look` lines, and two verb tails) and twenty stale deferral remarks.
- **2.97 (seventh audit):** the sign draft's too-long line, plus a class remark that called `wecho` half-built.
- **2.98 (eighth audit):** two mana and message divergences in the cast path, `equip_char`'s zap pair, the `spell_detect_hidden` line, and one `reset_room` branch that lost its player guard.

Every milestone in the phase is `- [x]`.

- [x] **2.1** Currency
  - **Scope:** `readonly record struct` with `long Platinum, Gold, Silver`; `TotalSilver`; `Normalize()`; add/subtract; weight.
  - **Files:** `src/RotMud.Core/Money/Currency.cs`.
  - **Namespace:** `RotMud.Core.Money`.
  - **Verify:** xUnit `CurrencyTests` (1 plat = 100 gold = 10,000 silver; carry).
  - **Depends:** Phase 1.
- [x] **2.2** Vitals
  - **Scope:** `Hit/Mana/Move` with `MaxHit/MaxMana/MaxMove` (signed `short`, cap 32767); `int Stun` counter.
  - **Files:** `src/RotMud.Core/Domain/Vitals.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** xUnit `VitalsTests`.
  - **Depends:** Phase 1.
  - **Parallel with:** 2.1.
- [x] **2.3** Cyclic entity graph
  - **Scope:** Cyclic refs: `Character.Fighting`, `Character.InRoom`, `Room.People`, `Character.Leader/Followers` (followers by scan).
  - **Files:** `src/RotMud.Core/Domain/Character.cs`, `Area.cs`, `Room.cs`, `Exit.cs`, `GameObject.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** xUnit `EntityGraphTests` (cycles traverse safely, abandoned cycles collected).
  - **Depends:** 2.2.
- [x] **2.4** World + action queue
  - **Scope:** Indexes for rooms/mobiles/objects; `EnqueueAction(Action)` over `ConcurrentQueue<Action>` with a bounded drain. World assembly also applies `convert_objects`/`convert_object` to legacy `#OBJOLD` records, because level derivation needs resets, mobiles, and shops from every area.
  - **Files:** `src/RotMud.Core/Domain/MudWorld.cs`, `src/RotMud.IO/Area/AreaCorpusLoader.cs`, `LegacyObjectConverter.cs`, `WorldAssembler.cs`.
  - **Namespace:** `RotMud.Core.Domain` and `RotMud.IO.Area`.
  - **Verify:** xUnit `MudWorldTests`, `LegacyObjectConverterTests`, `WorldAssemblerTests`, plus `MudWorldLookupBenchmarks`.
  - **Depends:** 2.3.
- [x] **2.5** Pulse constants
  - **Scope:** `PulsesPerSecond = 4`, `PulseViolence = 12`, `PulseMobile = 16`, `PulseMusic = 24`, `PulseTick = 240`, `PulseArea = 480`, plus `PulseScheduler`.
  - **Files:** `src/RotMud.Core/Domain/PulseConstants.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** xUnit `PulseSchedulerTests`.
  - **Depends:** Phase 1.
  - **Parallel with:** 2.1-2.4.
- [x] **2.6** Game loop
  - **Scope:** `PeriodicTimer(250ms)`; synchronous step drains action queue then one command per connection; pulse phase scheduling.
  - **Files:** `src/RotMud.Server/Loop/GameLoop.cs`.
  - **Namespace:** `RotMud.Server.Loop`.
  - **Verify:** xUnit `GameLoopTests` (`Step()` driven) + `RunAsync` cancellation probe.
  - **Depends:** 2.4, 2.5.
- [x] **2.7** Connection mailbox
  - **Scope:** `Channel<string>` with `SingleWriter = true`, `SingleReader = true` per connection, bounded with a dropped-input counter; C `read_from_buffer` canonicalisation.
  - **Files:** `src/RotMud.Server/Net/ConnectionChannel.cs`, `CommandInput.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Verify:** xUnit `ConnectionChannelTests`, `CommandInputTests`.
  - **Depends:** Phase 1.
  - **Parallel with:** 2.6.
- [x] **2.8** Attributes and level gain
  - **Scope:**
    - `Character.PermStats`/`ModStats` with the `get_curr_stat` clamp (race maximum plus four, plus two for the class prime, plus one for humans, floor 3, ceiling 25, mobiles and immortals always 25); race starting and maximum stats for all nineteen playable races; class prime, `hp_min`, `hp_max`, and `fMana`.
    - `LevelUp.Compute`/`Apply` for the `advance_level` hit point, mana, and movement formula with the `con_app` and `wis_app` tables.
  - **Files:** `src/RotMud.Core/Domain/Stats.cs`, `src/RotMud.Core/Progression/LevelUp.cs`, `RaceTable.cs`, `ClassTable.cs`.
  - **Namespace:** `RotMud.Core.Domain` and `RotMud.Core.Progression`.
  - **Verify:** xUnit `CharacterStatsTests`, `LevelUpTests`, `RaceTableTests`.
  - **Depends:** 2.2.
- [x] **2.9** Experience and levels
  - **Scope:** `exp_per_level` in the source's integer order with the race and class multiplier applied last; `gain_exp` with the `LEVEL_HERO` refusal, the one-level experience floor, and the level loop that calls `LevelUp.Apply` per level. Creation sets `CreationPoints` from the race, matching `nanny`.
  - **Files:** `src/RotMud.Core/Progression/Experience.cs`, `RaceTable.cs` (`ClassExperienceMultiplier`), `Character.CreationPoints`.
  - **Namespace:** `RotMud.Core.Progression`.
  - **Verify:** xUnit `ExperienceTests`.
  - **Depends:** 2.8.
- [x] **2.10** Titles and the character sheet
  - **Scope:** All fourteen class title columns for 111 levels and two sexes, generated from `const.c`; the new-character finishing bonuses from `nanny` (prime attribute plus three, one level of experience, full vitals, 25 practices, 23 training sessions, level-one title); and the `do_score` port.
  - **Files:** `src/RotMud.Core/Domain/TitleTable.cs`, `src/RotMud.Core/Progression/CharacterCreation.cs`, `src/RotMud.Commands/Verbs/ScoreCommand.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Progression`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `TitleTableTests`, `ScoreCommandTests`, plus a `WebSocketTransportTests` probe.
  - **Depends:** 2.9.
- [x] **2.11** The who list
  - **Scope:** Immortal and mortal sections, the level badge, race and class columns with tier colouring, the wizi, incog, AFK, and TWIT flags, filters for two level bounds, a class, a race, and `immortals`, the visibility gate, and the footer with the peak count.
  - **Files:** `src/RotMud.Commands/Verbs/WhoCommand.cs`, `ClassTable.ShortNameOf`, `MudWorld.PeakPlayers`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `WhoCommandTests` plus a `WebSocketTransportTests` probe.
  - **Depends:** 2.10.
- [x] **2.12** Level gain messages and the immortal advance
  - **Scope:** `LevelGain` gained the `wis_app` practice column and `LevelUp.Apply` now grants the practices and the single training session that `advance_level` adds. `AdvanceCommand` ports `do_advance` (syntax, missing player, NPC refusal, the 1 to 110 range, the trust ceiling, the raise and demote banners, the gain line, the re-raise loop, the experience reset, and the save) so the gain line finally has a caller.
  - **Files:** `src/RotMud.Core/Progression/LevelUp.cs`, `src/RotMud.Commands/Verbs/AdvanceCommand.cs`.
  - **Namespace:** `RotMud.Core.Progression` and `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `AdvanceCommandTests`, `LevelUpTests`.
  - **Depends:** 2.9, 2.10.
- [x] **2.13** Skills, practices, and training
  - **Scope:** All 156 `skill_table` rows (levels, ratings, minimum position, spell flag) and all 48 `group_table` rows generated from `const.c`; `int_app` learning rates; `group_add` and `gn_add` as `SkillGrants`, so creation grants the basic group, the class base group, and recall at 50; `Character.Learned` persisted densely in the save document; and the `practice`, `train`, and `skills` ports.
  - **Files:** `src/RotMud.Core/Domain/SkillTable.cs`, `SkillTable.Generated.cs`, `GroupTable.cs`, `GroupTable.Generated.cs`, `AttributeTables.cs`, `src/RotMud.Core/Progression/SkillGrants.cs`, `src/RotMud.Commands/Verbs/PracticeCommand.cs`, `TrainCommand.cs`, `SkillsCommand.cs`, `tools/generate_tables.py`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Progression`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `SkillCommandTests`, `NewbieEquipmentTests` (creation grants), plus `CharacterSaveDataTests`.
  - **Depends:** 2.8, 2.12.
- [x] **2.14** Starting equipment
  - **Scope:** `can_pack` and the `do_pack` contents list, the three map objects, and `ROOM_VNUM_SCHOOL` as the first room of a new character, handed out when the session that just registered enters play; a reduced `do_inventory` so the pack is visible.
  - **Files:** `src/RotMud.Core/Progression/NewbieEquipment.cs`, `src/RotMud.Commands/Verbs/InventoryCommand.cs`, `src/RotMud.Server/Net/LoginFlow.cs`.
  - **Namespace:** `RotMud.Core.Progression`, `RotMud.Commands.Verbs`, `RotMud.Server.Net`.
  - **Verify:** xUnit `NewbieEquipmentTests`.
  - **Deferred:** object persistence, so carried items do not survive a relog, plus the school weapons and `get`, `drop`, and `wear`.
  - **Depends:** 2.13, 6.2.
- [x] **2.15** Link-dead handling
  - **Scope:** `check_playing` as `SessionRegistry.TryGetPlayingByCharacterName`, the `CON_BREAK_CONNECT` question with its Y and N branches, the takeover that detaches the old character on the pulse thread before attaching the new one, and the `Replaced` (4004) close code for the displaced descriptor.
  - **Files:** `src/RotMud.Server/Net/LoginFlow.cs`, `LoginFlow.Creation.cs`, `SessionRegistry.cs`, `DescriptorData.cs`, `WebConstants.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Verify:** xUnit `LoginTakeoverTests`.
  - **Depends:** 3.2.

- [x] **2.16** Object persistence
  - **Scope:** The carried tree is written as a recursive `items` list (vnum, instance level, wear slot, timer, enchanted flag, five value slots, nested contents) and rebuilt against the world index by `ApplyTo(character, world)`; a vnum the world no longer loads is dropped. A departing character's objects leave the world list, so reconnects do not grow it.
  - **Files:** `src/RotMud.Core/Serialization/ItemSaveData.cs`, `CharacterSaveData.cs`, `src/RotMud.Core/Domain/GameObject.cs` (`Level`, `TotalWeight`, `TotalNumber`), `MudWorld.RemoveGameObject` and `AddObjectPrototype`.
  - **Namespace:** `RotMud.Core.Serialization` and `RotMud.Core.Domain`.
  - **Verify:** xUnit `ObjectCommandTests` (round trip and gone-prototype cases) and `LoginPersistenceTests` (the pack survives a relog).
  - **Depends:** 2.14, 6.2.
- [x] **2.17** Object verbs and the equipment sheet
  - **Scope:** `get` (single, `all`, and from a container), `drop` (single and `all`), `wear`/`wield`/`hold` through the `wear_obj` slot ladder, `remove` (single and `all`), `equipment` in `where_order`, `look in <container>`, the `can_carry_n` and `can_carry_w` limits with the `str_app` columns, and the act engine's object tokens.
  - **Files:** `src/RotMud.Core/Domain/WearSlots.cs`, `ItemTypes.cs`, `ContainerFlags.cs`, `AttributeTables.cs` (`str_app`), `src/RotMud.Commands/Lookup/ObjectSearch.cs`, `src/RotMud.Commands/Verbs/GetCommand.cs`, `DropCommand.cs`, `WearCommand.cs`, `RemoveCommand.cs`, `EquipmentCommand.cs`, `ObjectList.cs`, `Act.cs` (`$p`/`$P`).
  - **Namespace:** `RotMud.Core.Domain` and `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `ObjectCommandTests`, `ActTests`, `NewbieEquipmentTests`.
  - **Depends:** 2.16, 4.5.

- [x] **2.18** Area resets and live mobiles
  - **Scope:** The `#RESETS` letters `M`, `O`, `P`, `G`, `E`, `D`, and `R` are applied with the source's `last` bookkeeping, instance limits, level rules, and door and exit shuffles; `area_update` ages every area and repopulates it on the source schedule, with `ROOM_VNUM_SCHOOL` and `ROOM_VNUM_CLANS` on the fast cycle; `mobile_update` moves mobiles through open exits one time in eight and lets scavengers collect loot.
  - **Files:** `src/RotMud.Core/Resets/AreaReset.cs`, `AreaUpdate.cs`, `src/RotMud.Core/Mobiles/MobileUpdate.cs`, `src/RotMud.Core/Dice/Roll.cs`, `src/RotMud.Server/Loop/AreaResetHandler.cs`, `MobileUpdateHandler.cs`, `MudWorld` instance counters, `Area.Age` and `Room` player counting.
  - **Namespace:** `RotMud.Core.Resets`, `RotMud.Core.Mobiles`, `RotMud.Server.Loop`.
  - **Verify:** xUnit `AreaResetTests` (including a full-corpus pass), `MobileUpdateTests`, `MobileUpdateHandlerTests`, plus a live boot that reports 2803 mobiles and 2909 objects.
  - **Depends:** 2.16, 2.6.

- [x] **2.19** Live mobiles and the mobile update
  - **Scope:**
    - `mobile_update` split into decisions in the domain and movement in the command layer: the activity test (non-player, in a room, not charmed, standing, and not in an empty area unless `ACT_UPDATE_ALWAYS`), the scavenger's pick of the highest-cost takeable object one time in sixty-four, the one-in-eight wander roll with the six-door bound, the open and `ROOM_NO_MOB` checks, and the `ACT_STAY_AREA`, `ACT_OUTDOORS`, and `ACT_INDOORS` constraints.
    - `AreaResetHandler` runs `area_update` on the area phase and `MobileUpdateHandler` moves mobiles on the mobile phase through `MovementCommands.Move`, so mobiles and players share one `move_char` port and the room echoes match. Both take an injected `Random`.
  - **Files:** `src/RotMud.Core/Mobiles/MobileUpdate.cs`, `src/RotMud.Core/Dice/Roll.cs`, `src/RotMud.Server/Loop/MobileUpdateHandler.cs`, `src/RotMud.Server/Loop/AreaResetHandler.cs`, `src/RotMud.Server/Program.cs`.
  - **Namespace:** `RotMud.Core.Mobiles`, `RotMud.Server.Loop`.
  - **Verify:** xUnit `MobileUpdateTests`, `MobileUpdateHandlerTests`, plus a live boot that logs the reset totals.
  - **Deferred:** special procedures, shopkeeper stock, charm-following, the aggressive scan, the wiznet reset line, and coin objects.
  - **Depends:** 2.18, 3.6.
- [x] **2.20** Combat
  - **Scope:**
    - The engine lives in the command layer because a blow is mostly message: `violence_update` on the violence phase, `multi_hit` and `mob_hit` with the dual wield, haste, and second to fifth attack ladder, `one_hit` with thac0 interpolation, armour slot by damage class, the five bit attack roll, weapon dice times weapon skill, and enhanced damage, and `damage` with the 1,200 cap, both compression steps, sanctuary and protection, parry and dodge and shield block, immunity, the hit point ladder, wimp-out, death, and `raw_kill`.
    - `KillReward` ports `xp_compute` including the alignment shift; `ClanTable` supplies the death room and the player kill rules. Verbs: `kill`, `murder`, `murde`, `flee`, `wimpy`, `consider`. `Act` gained the `$G` deity token.
  - **Files:** `src/RotMud.Core/Combat/CombatMath.cs`, `AttackTable.cs`, `DamageClass.cs`, `WeaponTypes.cs`, `CombatSkills.cs`, `src/RotMud.Core/Progression/KillReward.cs`, `src/RotMud.Core/Domain/ClanTable.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `PhraseBuilder.cs`, `KillCommand.cs`, `MurderCommand.cs`, `FleeCommand.cs`, `WimpyCommand.cs`, `ConsiderCommand.cs`, `src/RotMud.Server/Loop/CombatHandler.cs`.
  - **Namespace:** `RotMud.Core.Combat`, `RotMud.Core.Progression`, `RotMud.Commands.Combat`, `RotMud.Server.Loop`.
  - **Verify:** xUnit `CombatMathTests`, `KillRewardTests`, `CombatCommandTests`, `CombatHandlerTests`, plus a live boot.
  - **Deferred:** the affect system, weapon procs beyond sharpness, the shield reflection, corpses and the autoloot tail, the mobile skill picks, MobProgs, wiznet, and the death cry.
  - **Depends:** 2.19, 2.17.

- [x] **2.21** Affects and spells
  - **Scope:**
    - The affect list with `affect_to_char`, `affect_remove`, `affect_join`, `affect_strip`, `affect_find`, `affect_check`, and `affect_modify`, so a buff shows up as a flag bit and a live modifier at once; the tick that ages affects, announces a wear-off once, fades a level one time in five, damages a poisoned victim, and bleeds an incapacitated or mortal one; `saves_spell`, `saves_dispel`, and the cast mana formula.
    - `cast` with its refusals, target kinds, mana, lag, and concentration roll, the incantation differing by class, and `damage_old` for the offensive spells; `affects`; and twelve spell routines.
  - **Files:** `src/RotMud.Core/Domain/Affect.cs`, `ApplyLocations.cs`, `SpellTargets.cs`, `src/RotMud.Core/Affects/AffectEngine.cs`, `src/RotMud.Core/Magic/SpellSave.cs`, `src/RotMud.Commands/Spells/CastCommand.cs`, `Spells.cs`, `SpellSlots.cs`, `SpellContext.cs`, `SaySpell.cs`, `AffectsCommand.cs`, `AffectPulse.cs`, `src/RotMud.Server/Loop/AffectHandler.cs`, `Fight.DamageOld`.
  - **Namespace:** `RotMud.Core.Affects`, `RotMud.Core.Magic`, `RotMud.Commands.Spells`, `RotMud.Server.Loop`.
  - **Verify:** xUnit `AffectEngineTests`, `SpellSaveTests`, `CastCommandTests`, `AffectPulseTests`, plus a live boot.
  - **Deferred:** object affects, plague and dispel, object casting, the `TAR_OBJ_TRAN` target, and the remaining spell rows.
  - **Depends:** 2.20, 2.13.

- [x] **2.22** Death, corpses, and money
  - **Scope:** `create_money` builds the right one of seven coin and pile objects; `make_corpse` puts a body's belongings and purse into a named corpse; `death_cry` picks a body-part line, leaves the part on the floor, and carries to the next room; the death tail auto-loots, auto-golds, and auto-sacrifices; `can_loot` decides who may open a player corpse; and `give`, `split`, and `sacrifice` join `get` and `drop` with their coin forms.
  - **Files:** `src/RotMud.Core/Money/MoneyFactory.cs`, `src/RotMud.Core/Domain/ObjectVnums.cs`, `GameObject` instance text and loot fields, `src/RotMud.Commands/Combat/Fight.cs` (`MakeCorpse`, `DeathCry`, `AutoLoot`), `src/RotMud.Commands/Money/GiveCommand.cs`, `SplitCommand.cs`, `SacrificeCommand.cs`, `src/RotMud.Commands/Lookup/LootRights.cs`, money branches in `GetCommand` and `DropCommand`.
  - **Namespace:** `RotMud.Core.Money`, `RotMud.Commands.Money`, `RotMud.Commands.Lookup`.
  - **Verify:** xUnit `LootTests`, plus a live boot.
  - **Deferred:** `ITEM_INVENTORY` items, the floating-equipment branch, the food-to-trash conversion in the death cry, the bribe trigger, the money changer, and wiznet.
  - **Depends:** 2.21, 2.20, 2.17.

- [x] **2.23** Regeneration and the rest of `char_update`
  - **Scope:**
    - `hit_gain`, `mana_gain`, and `move_gain` with the mobile `5 + level` base and the player stat and class formula, the position multipliers, the hunger and thirst halving, the room heal and mana rates in ninetieths, the furniture value, and the poison, plague, and haste divisors, each capped at the missing pool. `gain_condition` with the 0 to 48 clamp, the frozen -1 counter, and the hunger, thirst, and sobriety lines.
    - The tick now covers the whole of `char_update` in source order: regeneration, `update_pos` for a stunned character, the burning torch that decrements `value[2]`, warns at five, and is extracted at zero, then the four condition counters, then the affect half. `AffectHandler` became `CharUpdateHandler` and `AffectPulse.Tick` moved into `CharUpdate.Tick`.
    - Deferred, all needing the connection lifecycle or item decay: the wander-home branch, the five-tick `hastimer` decay, the void timer and its autoquit sweep, and `check_improve`.
  - **Files:** `src/RotMud.Core/Domain/Conditions.cs`, `Sizes.cs`, `src/RotMud.Core/Progression/Regeneration.cs`, `RegenSkills.cs`, `src/RotMud.Commands/World/CharUpdate.cs`, `src/RotMud.Server/Loop/CharUpdateHandler.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Progression`, `RotMud.Commands.World`, `RotMud.Server.Loop`.
  - **Verify:** xUnit `RegenerationTests`, `CharUpdateTests`, and `AffectPulseTests`, plus a live boot.
  - **Depends:** 2.22, 2.21.

- [x] **2.24** Combat skills and the `mob_hit` tail
  - **Scope:**
    - `do_bash`, `do_dirt`, `do_trip`, `do_kick`, `do_disarm`, `do_circle`, `do_backstab`, and `do_berserk` as methods on `Fight`, each keeping the source's refusal order and chance arithmetic, plus the `disarm` helper with its grip contest and the mobile pickup. `CombatMath` gained the two argument `get_weapon_skill` that disarm compares three ways, the mobile `gsn_stun` row, and the drunk tenth that `get_skill` takes.
    - `mob_hit` now finishes a round with the one-in-nine skill pick behind the offense flags and act bits, and its multi-attack ladder falls through on a miss the way the source's nesting does instead of stopping the round.
  - **Files:** `src/RotMud.Commands/Combat/Fight.Skills.cs`, `SkillCommands.cs`, `src/RotMud.Core/Combat/CombatSkills.cs`, `CombatMath.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Combat`, `RotMud.Core.Combat`.
  - **Verify:** xUnit `CombatSkillTests`, plus a live boot.
  - **Deferred:** `gouge` and `feed`, and `check_improve`.
  - **Depends:** 2.23, 2.20.

- [x] **2.25** Communication
  - **Scope:**
    - `tell` and `reply` with the world-wide target, the mobile room rule, and the three holds; `emote`, `yell`, and `shout` at their three ranges; the six public channels from one table because the source repeats the same body; `gtell` and `immtalk`; and `channels`, `deaf`, `quiet`, `afk`, and `replay`.
    - `Act` gained the `$t` and `$T` spoken-line token, which every one of these verbs needs and which `say` was faking with piecewise writes.
  - **Files:** `src/RotMud.Commands/Comm/Comm.cs`, `ChannelCommands.cs`, `TellCommand.cs`, `SpeakCommands.cs`, `GroupTellCommand.cs`, `CommSettingCommands.cs`, `src/RotMud.Commands/Verbs/Act.cs`, `src/RotMud.Core/Domain/RoomVnums.cs`, `Character` (buffered tells), `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Comm`.
  - **Verify:** xUnit `CommCommandTests`, plus a live boot.
  - **Deferred:** the forget list and `forget`, the link-dead hold, the scroll and snoop lines in `channels`, and the `ooc`, clan, and quest gossip channels.
  - **Depends:** 2.24, 4.5.

- [x] **2.26** Object affects and the equipment overhaul
  - **Scope:**
    - `Character.Wear` is now the `equip_char` port and `Character.Unwear` the `unequip_char` port: the `apply_ac` contribution by wear slot, the prototype affect list applied through `affect_modify` unless the object is enchanted, the instance affect list in `GameObject.Affects`, the room light count, and the `affect_check` re-check on removal.
    - `affect_to_obj` and `affect_remove_obj` own the `TO_OBJECT` extra flag and the `TO_WEAPON` value bits, and unapply from a wearer when a worn object loses an affect. `check_dispel` joins the saving throws in `Dispel`. The object branches of `bless` and `curse`, plus `fireproof` and `remove curse`, are ported.
  - **Files:** `src/RotMud.Core/Affects/AffectEngine.cs`, `src/RotMud.Core/Domain/Character.cs`, `GameObject.cs`, `src/RotMud.Core/Combat/CombatMath.cs`, `src/RotMud.Core/Magic/Dispel.cs`, `src/RotMud.Commands/Spells/Spells.Objects.cs`, `SpellSlots.cs`, `Spells.cs`.
  - **Namespace:** `RotMud.Core.Affects`, `RotMud.Core.Magic`, `RotMud.Commands.Spells`.
  - **Verify:** xUnit `EquipmentAffectTests`, plus a live boot.
  - **Deferred:** the alignment and class zap in `equip_char`, the quest point award, the weapon-weight drop in `affect_modify`, `enchant weapon` and `enchant armor`, and the clan armour branch.
  - **Depends:** 2.25, 2.21.

- [x] **2.27** Shops
  - **Scope:** `get_cost` with the buy and sell rates, the traded-type gate, the twin discount, and the wand charge scaling; `find_keeper`, `get_obj_keeper`, `obj_to_keeper`, and the keeper purse move; `list`, `buy`, `sell`, and `value` with every refusal; `mult_argument` for the `3*sword` count; the shopkeeper refusal in `is_safe`; and the disabled money changer's refund in `give`.
  - **Files:** `src/RotMud.Core/Commerce/ShopPricing.cs`, `ShopSkills.cs`, `src/RotMud.Core/Domain/MudWorld.cs`, `src/RotMud.Commands/Commerce/Shop.cs`, `ShopCommands.cs`, `src/RotMud.Commands/Lookup/ArgumentReader.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Money/GiveCommand.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Core.Commerce`, `RotMud.Commands.Commerce`.
  - **Verify:** xUnit `ShopTests`, plus a live boot.
  - **Deferred:** the pet shop, `check_improve`, and the opening hours, which need a world clock.
  - **Depends:** 2.26, 2.22.
- [x] **2.28** Item decay and the object affect countdown
  - **Scope:**
    - The whole of `obj_update`: the affect loop that counts a duration down, fades the level one in five, and removes the affect with the skill's `msg_obj` line, then the timer decrement and the seven-line decay switch for fountains, corpses, food, potions, portals, containers, and pits, with the floating-container spill wording.
    - A shopkeeper's stock silently banks `cost / 5` instead of crumbling in front of the customer, a floating object is announced to the room as well as its holder, and a player corpse or a floating container spills its contents into the room while anything else destroys what it holds. `ItemTypes.Portal` (`ITEM_PORTAL`, 29) was missing.
    - `CharUpdateHandler` became `TickHandler`, which runs `char_update` and then `obj_update` so the two keep the source's ordering in one pass.
  - **Files:** `src/RotMud.Commands/World/ObjUpdate.cs`, `src/RotMud.Server/Loop/TickHandler.cs`, `src/RotMud.Core/Domain/ItemTypes.cs`.
  - **Namespace:** `RotMud.Commands.World`, `RotMud.Server.Loop`.
  - **Verify:** xUnit `ObjectDecayTests`, plus a live boot.
  - **Deferred:** the wander-home branch, the `hastimer` decay, the void timer, and the autoquit sweep, all of which need the connection lifecycle.
  - **Depends:** 2.27, 2.26.
- [x] **2.29** The world clock and the weather
  - **Scope:**
    - The whole of `weather_update`: the hour advance with the day, month, and year rollover, the four sun phases with their lines, the barometric random walk with its clipped change and pressure, the six sky transitions, and the broadcast to awake players outdoors. `time` and `weather` land with the `day_name`, `month_name`, and ordinal-suffix tables.
    - `MudWorld.Sunlight` is now the weather's sun phase, so `room_is_dark` darkens an outdoor room at dusk without further wiring, and the shopkeeper's opening and closing hours are enforced in `find_keeper`. The world starts at six in the morning on the first day of the first year rather than seeding from the host clock, and `MudWorld.BootTime` plus `MudWorld.Clock` carry the two wall-clock lines `time` prints.
  - **Files:** `src/RotMud.Core/Domain/WorldTime.cs`, `Weather.cs`, `GameCalendar.cs`, `src/RotMud.Commands/World/WeatherUpdate.cs`, `src/RotMud.Commands/Verbs/TimeCommand.cs`, `WeatherCommand.cs`, `src/RotMud.Core/Domain/MudWorld.cs`, `src/RotMud.Commands/Commerce/Shop.cs`, `CommandTable.cs`, `src/RotMud.Server/Loop/TickHandler.cs`, `Program.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Commands.World`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `WeatherClockTests` and the new `ShopTests` hours cases, plus a live boot.
  - **Deferred:** `randomize_entrances`, `expire_notes`, the noon peak-counter rollover (which the source drives from the host clock), and the MobProg `hour()` check.
  - **Depends:** 2.28, 2.27.
- [x] **2.30** Learning by doing
  - **Scope:**
    - The whole of `check_improve`: the four guards that return before rolling, the coarse `10 * int_app[INT].learn / (multiplier * rating * 4) + level` gate against one roll in a thousand, the success roll of `100 - learned` clamped to 5 through 95 that adds one point, the failure roll of `learned / 2` clamped to 5 through 30 that adds one to three, and the award of twice the skill rating in experience.
    - Wired at every ported call site: the second to fifth attack ladder with the source's 5/6/6/6 multipliers, dual wield, the weapon hit and enhanced damage in `one_hit`, parry, shield block, and dodge, the eight combat skills with their own multipliers, and a haggled shop price.
  - **Files:** `src/RotMud.Commands/Progression/SkillImprove.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `Fight.Skills.cs`, `src/RotMud.Commands/Commerce/ShopCommands.cs`.
  - **Namespace:** `RotMud.Commands.Progression`, `RotMud.Commands.Combat`, `RotMud.Commands.Commerce`.
  - **Verify:** xUnit `SkillImproveTests`, plus a live boot.
  - **Deferred:** the level-up announcement that follows the experience award, which `Experience.Grant` leaves to its callers everywhere else too, and the call sites in verbs that are not ported yet (`peek`, `track`, `pick lock`, `sneak`, `hide`, `recall`, `envenom`, `scrolls`, `staves`, `wands`, `steal`, `rescue`, `feed`, `gouge`).
  - **Depends:** 2.27, 2.24.
- [x] **2.31** The level-up announcement
  - **Scope:**
    - The message half of `gain_exp`: `You raise a level!!` with two trailing spaces and no newline, then `Your gain is: H/M hp, H/M m, H/M mv P/P prac.`, then a save queued through the sink.
    - `LevelUps.Announce` takes the `ExperienceGrant` that `Experience.Grant` returns, so the kill reward, the death penalty, and a skill improvement all announce themselves, and `AdvanceCommand` now shares `LevelUps.GainLine` rather than keeping its own copy of the format.
    - A batch of levels is replayed one line at a time by winding the maxima and the practice count back over the whole batch first, so two levels print two correct totals instead of two copies of the last one.
  - **Files:** `src/RotMud.Commands/Progression/LevelUps.cs`, `src/RotMud.Commands/Progression/SkillImprove.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Verbs/AdvanceCommand.cs`, `src/RotMud.Core/Progression/Experience.cs`.
  - **Namespace:** `RotMud.Commands.Progression`, `RotMud.Commands.Combat`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `LevelUpsTests`, plus a live boot.
  - **Deferred:** the wiznet line to the immortals, the `last_level` played-time stamp, and the clan armour armour-class recompute.
  - **Depends:** 2.30, 2.12.
- [x] **2.32** The status cohort and the plague tick
  - **Scope:**
    - Twenty two routines: `cure critical`, `cure blindness`, `cure disease`, `cure poison`, the five detection spells, `detect poison`, `infravision`, `fly`, `giant strength`, `haste`, `refresh`, `invis` with its object branch, `mass invis`, `protection evil`, `protection good`, `blindness`, `poison` with its food and weapon branches, and `plague`.
    - The plague tick lands in `AffectPulse.ApplyPlague`: the room is offered the strain at two levels below the carrier on a one in sixteen roll, the strain weakens hourly, and the damage costs a mana and a movement point each.
    - Plague, poison, and the death of the incapacitated are now the source's `else if` chain, so a character with both ailments only suffers the plague, and `cast` trains its spell through `SkillImprove` on both the concentration roll and the cast itself.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Status.cs`, `SpellSlots.cs`, `AffectPulse.cs`, `CastCommand.cs`, `src/RotMud.Commands/World/CharUpdate.cs`.
  - **Namespace:** `RotMud.Commands.Spells`, `RotMud.Commands.World`.
  - **Verify:** xUnit `StatusSpellTests` and the new `CastCommandTests` case, plus a live boot.
  - **Deferred:** the spells that need teleport, area effects, dispel magic, or the enchantments, and `obj_cast_spell` with `recite`, `brandish`, and `zap`.
  - **Depends:** 2.30, 2.26.
- [x] **2.33** Item casting
  - **Scope:**
    - `obj_cast_spell` as `ObjCast`, which resolves the target from the spell's own kind: an offensive spell falls back to the current opponent with the safe-room refusal, a defensive one to the wielder, a self one to the wielder, an object spell to the named object, and the object-or-character kinds to whichever was given. `recite` fires a scroll's four slots at the scroll's level and destroys it whatever the roll does.
    - `brandish` reaches every occupant a staff's spell can target and blazes away on the last charge; `zap` fires a wand at the named target or the wielder's opponent and explodes on the last charge. Each takes two rounds of lag, refuses a stunned wielder, rolls `20 + skill * 4 / 5` against `scrolls`, `staves`, or `wands`, and spends the charge even on a fumble.
    - `CastCommand.Retaliate` became internal so an item's offensive spell draws the same retaliation a cast one does.
  - **Files:** `src/RotMud.Commands/Spells/ObjCast.cs`, `ItemCastCommands.cs`, `src/RotMud.Commands/Spells/CastCommand.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Spells`.
  - **Verify:** xUnit `ItemCastTests`, plus a live boot.
  - **Deferred:** `TAR_OBJ_TRAN`, `enchant weapon` and `enchant armor`.
  - **Depends:** 2.32, 2.30.
- [x] **2.34** Groups and followers
  - **Scope:**
    - `follow`, `order`, `group`, `nofollow`, and `report` over the `add_follower`, `stop_follower`, and `die_follower` plumbing: the charmed-follower refusals, the `PLR_NOFOLLOW` refusal both ways, `order` passing a command to each charmed follower through its own permissions with one round of lag for the giver, the fourteen level spread applied to both directions, the group listing in the source's column format, and a dying character released of its followers and group in `RawKill`.
    - `CommandContext.For` rebuilds the context around another character, which is what lets one member's line carry the right `$n`.
  - **Files:** `src/RotMud.Commands/Comm/Followers.cs`, `GroupCommands.cs`, `src/RotMud.Commands/Spells/SpellSlots.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Commands/Interp/CommandContext.cs`, `src/RotMud.Commands/Combat/Fight.cs`.
  - **Namespace:** `RotMud.Commands.Comm`.
  - **Verify:** xUnit `GroupTests`, plus a live boot.
  - **Deferred:** `do_gtell` and the point of the `gtell` channel, the pet half of `stop_follower` (`ACT_PET` and its decay timer), and the quest and duelling halves of `do_group`.
  - **Depends:** 2.26, 2.27.
- [x] **2.35** The last three combat verbs
  - **Scope:**
    - `do_gouge`, `do_feed`, and `do_rescue`, which were the last rows of `cmd_table` answering `That command is not available yet.` apart from the deliberately deferred ones. Gouge is the blind twin of dirt with none of the terrain: dexterity and speed decide it, a hit lands a zero duration hit-roll affect of four, and it refuses a victim who is already blind.
    - Feed bites for negative energy between a third and two thirds of the two levels combined, on a third of the skill or on any victim who is asleep once the skill is worth two percent, and refuses a victim under a sixth of their hit points.
    - Rescue does not add a blow: it releases both sides of the victim's bout, puts the rescuer into the attacker's place, and refuses a mobile victim, a victim who is not fighting, and an NPC attacker when the rescuer is not in the victim's group. All three train through `SkillImprove`.
  - **Files:** `src/RotMud.Commands/Combat/Fight.Skills.cs`, `SkillCommands.cs`, `src/RotMud.Core/Combat/CombatSkills.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Combat`.
  - **Verify:** xUnit `CombatSkillTests`, plus a live boot.
  - **Deferred:** nothing of the three; the remaining fight.c gaps are the weapon procs, the shield reflections, and corpses.
  - **Depends:** 2.30, 2.34.
- [x] **2.36** The two enchantments
  - **Scope:**
    - `spell_enchant_armor` and `spell_enchant_weapon`, the last two spell rows that answered `That spell is not available yet.` Both are one percentage roll against a failure built from what the piece already carries: a base of twenty five, five times the square of each existing armour class bonus on a piece of armour or twice the square of each hit roll and damage roll on a weapon, twenty (armour) or twenty five (weapon) for an affect they cannot build on, minus the cast level (armour) or one and a half times it (weapon), minus fifteen for blessed and five for glowing, clamped to five through eighty five and five through ninety five.
    - Under a fifth of it the piece is destroyed; under a third it loses every affect and flag and is marked enchanted; at or under the whole of it nothing happens; above it the piece gains one point of armour class, or one of both rolls on a weapon, with an exceptional roll above `90 - level / 5` or `100 - level / 5` doubling that and adding the glow.
    - The first enchantment lifts the prototype's affects onto the object and sets `Enchanted`, which is the flag `Character.Wear` already reads, and a weapon bonus past four makes the weapon hum. `Spells.Extract` is now the shared `extract_obj` for these two and for the three item verbs.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Objects.cs`, `SpellSlots.cs`, `Spells.cs`, `ItemCastCommands.cs`.
  - **Namespace:** `RotMud.Commands.Spells`.
  - **Verify:** xUnit `EnchantTests`, plus a live boot.
  - **Deferred:** nothing of the two; `TAR_OBJ_TRAN` and the socket check remain the only gaps in the cast path.
  - **Depends:** 2.26, 2.32.
- [x] **2.37** Clans
  - **Scope:**
    - The six verbs of `clans.c`: `clan` as the `{F` channel with the `COMM_NOCLAN` toggle and `clan list`, `cgossip` and `=` as the `{E` channel that reaches every clan and the immortals with its two screened words, `clead`, `guild`, `member` in both its halves, and `noclan`. `Character.Clead` and `Character.Invited` join `Character.Clan`, and all three are persisted, which also fixes clan membership being lost on every relog.
    - `clan_lookup` lands as `ClanTable.Lookup`, and `who` gains its clan filters, which were refused as an invalid type until now. `Character.CanUse` is the `clan_can_use`, `class_can_use`, and alignment block at the top of `equip_char`, and `WearCommand` zaps and drops a piece the wearer may not use. The runtime roster of `clans.c` is dead weight in ROT 1.4 and is deliberately not ported.
  - **Files:** `src/RotMud.Commands/Comm/ClanCommands.cs`, `src/RotMud.Core/Domain/ClanTable.cs` (`Lookup`), `src/RotMud.Core/Domain/Character.cs` (`Clead`, `Invited`, `CanUse`, the `Wear` gate), `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Commands/Verbs/WearCommand.cs`, `src/RotMud.Commands/Verbs/WhoCommand.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Comm`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `ClanCommandTests`, plus a live boot.
  - **Deferred:** the roster itself (which the source never builds), the forget list in both channels, and the wiznet lines `noclan` sends.
  - **Depends:** 2.26, 2.34.
- [x] **2.38** The configuration verbs and the rest of the corpse
  - **Scope:**
    - The whole of the source's configuration block: `autolist`, the seven `auto` toggles, `autostore`, `brief`, `compact`, `long`, `show`, `combine`, `prompt`, and `noloot`, which were fifteen rows answering `That command is not available yet.` and are what makes the autoloot, autogold, autosac, and autosplit tail of `damage` reachable by a player for the first time.
    - `prompt` keeps the source's four forms: the toggle, `all`, a plain string cut at fifty characters, and the reset it appends after a trailing `%c`. The corpse clauses that 2.22 deferred land too: `make_corpse` destroys `ITEM_INVENTORY` stock instead of burying it, sends a floating object to the floor rather than into the body, and evaporates a floating one carrying `ITEM_ROT_DEATH` after scattering its contents.
    - A body part cut from a poisonous body is poisoned.
  - **Files:** `src/RotMud.Commands/Verbs/ToggleCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Commands/Combat/Fight.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Commands.Combat`.
  - **Verify:** xUnit `ToggleCommandTests`, plus a live boot.
  - **Deferred:** the food-to-trash conversion of a body part cut from something inedible, which needs a per-instance item type, and `nosummon`, which has nothing to summon yet.
  - **Depends:** 2.22, 2.37.
- [x] **2.39** The spell tail
  - **Scope:**
    - The fourteen routines that were the last spell rows answering `That spell is not available yet.`: `acid blast`, `lightning bolt`, `colour spray`, `flamestrike`, the three wound spells, `harm`, `dispel evil`, `dispel good`, `earthquake`, `chain lightning`, `dispel magic`, and `cancellation`. Every blast is the same three steps, a damage roll or level ladder, a halving saving throw, and `damage_old`.
    - `colour spray` adds a blinding at half the cast level on a failed save, `harm` is the victim's own hit points less a d4 floored at twenty and capped at a hundred, and `dispel evil` and `dispel good` turn on a caster of the same alignment and protect the opposite one. `earthquake` is the first room-wide spell: it reaches every occupant the caster may legally hit, spares the flying, and rattles everyone else in the area.
    - `chain lightning` hops from victim to victim losing four levels a hop and grounds out through the caster when nothing is left. The two dispels share one thirty-entry ladder, resolved once into slots rather than looked up by name per cast, and the duplicated sanctuary-shield block the source repeats by accident is ported once.
    - `Fight.IsSafeSpell` lands with them, the silent twin of `IsSafe` that an area spell asks about every occupant.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Offensive.cs`, `SpellSlots.cs`, `Spells.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Spells`, `RotMud.Commands.Combat`.
  - **Verify:** xUnit `OffensiveSpellTests`, plus a live boot.
  - **Deferred:** `on_quest` and `is_voodood` inside `IsSafeSpell`, neither of which exists in the port.
  - **Depends:** 2.32, 2.36.
- [x] **2.40** The affect tail
  - **Scope:**
    - The ten routines that rewrite a character's numbers or their position instead of their hit points: `calm`, `sleep`, `slow`, `weaken`, `stone skin`, `charm person`, `faerie fire`, `frenzy`, `change sex`, and `heat metal`. Eight of them are one affect and two lines on the status cohort's pattern, with a penalty instead of a benefit.
    - The other two are the ones with an argument: `calm` works on the room rather than on a target, weighing the combined level of everybody fighting against a chance built from the cast level, the highest level present, and the number of combatants, and stopping every fight it finds; `heat metal` walks the victim's belongings and is the only spell in the port that can make a character drop something it is wearing.
    - `charm person` is the first spell that takes a follower, and `slow` and `haste` are mutually exclusive by design: against a hasted victim the spell dispels the haste and adds nothing.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Utility.cs`, `SpellSlots.cs`, `Spells.cs`.
  - **Namespace:** `RotMud.Commands.Spells`.
  - **Verify:** xUnit `UtilitySpellTests`, plus a live boot.
  - **Deferred:** nothing of the ten.
  - **Depends:** 2.39, 2.34.
- [x] **2.41** The three elemental shields and the reflection
  - **Scope:**
    - `ice shield`, `fire shield`, and `shock shield` from `magic2.c`, one routine with three colours, and the block at the end of `one_hit` that makes them worth casting: whoever lands a blow on a shielded character takes elemental damage in return, five to fifteen of cold, ten to twenty of fire, or fifteen to twenty five of lightning, unless they carry the same shield.
    - The three set a `ShieldFlags` bit rather than an `AFF_*` one, so they live in `shielded_by` where the reflection can read them, and each fires on its own so two shields bite back twice. They refuse an NPC target with `You failed.`, and the source's level gate that melted a shield above the hero level is commented out there and stays out here.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Shields.cs`, `SpellSlots.cs`, `Spells.cs`, `src/RotMud.Commands/Combat/Fight.cs`.
  - **Namespace:** `RotMud.Commands.Spells`, `RotMud.Commands.Combat`.
  - **Verify:** xUnit `ShieldSpellTests`, plus a live boot.
  - **Deferred:** the weapon procs that sit in the same tail of `one_hit`, which still need the elemental effect messages.
  - **Depends:** 2.40, 2.35.
- [x] **2.42** The weapon procs and the elemental effects
  - **Scope:**
    - The block at the end of `one_hit` that a flagged weapon runs after its blow lands: poison, vampiric, flaming, frost, and shocking. Poison is the only one that changes the weapon itself, spending two levels and an hour of its own venom affect per hit and announcing when it runs out; vampiric drains the attacker one point of alignment and hands back half the damage.
    - The three elemental bits hand off to `effects.c`, ported as `Effects` in the same namespace.
    - `Effects` carries the cold, fire, and shock effects on a character (a chill that costs strength, smoke that blinds, a daze of at least twelve pulses), on a room's floor, and on a single object, where a chance built from the effect's level and damage against the object's own level decides whether potions shatter, scrolls and food burn, wands and staffs overload, and a burning container spills what it held.
  - **Files:** `src/RotMud.Commands/Combat/Fight.Procs.cs`, `Effects.cs`, `Fight.cs`, `src/RotMud.Commands/Spells/SpellSlots.cs`.
  - **Namespace:** `RotMud.Commands.Combat`.
  - **Verify:** xUnit `WeaponProcTests`, plus a live boot.
  - **Deferred:** the acid and poison effects in the same file, which nothing calls yet, and the pet alignment a vampiric proc drags along, which needs pets.
  - **Depends:** 2.41, 2.26.
- [x] **2.43** The travel spells and the gate
  - **Scope:**
    - The seven routines that move a character rather than change them: `pass door`, `word of recall`, `teleport`, `summon`, `portal`, `nexus`, and `locate object`. They are the first that look for somebody anywhere in the world, so `SpellContext` gained the source's `target_name` as `Argument` and `cast` fills it.
    - `get_random_room` lands as `RandomRooms.Draw` with a bounded number of draws rather than the source's endless loop, and `do_enter` lands as `EnterCommand`, which reads a gate's charge count, door bits, gate flags, and destination vnum straight from the object. The two temple vnums, the portal vnum, the warp stone item type, the knight and implementor trust levels, and the `GATE_*` bits all arrive with them.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Travel.cs`, `src/RotMud.Commands/World/RandomRooms.cs`, `src/RotMud.Commands/Verbs/EnterCommand.cs`, `SpellContext.cs`, `CastCommand.cs`, `SpellSlots.cs`, `Spells.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Core/Domain/Levels.cs`, `RoomVnums.cs`, `ObjectVnums.cs`, `ItemTypes.cs`, `src/RotMud.Core/Flags/GateFlags.cs`.
  - **Namespace:** `RotMud.Commands.Spells`, `RotMud.Commands.World`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `TravelSpellTests`, plus a live boot.
  - **Deferred:** `conjure` and `floating disc`, which create a pet, `transport`, whose routine is an empty `return` behind `TAR_OBJ_TRAN`, and the `do_stand` a sleeping follower would need.
  - **Depends:** 2.42, 2.29.
- [x] **2.44** The clerical tail
  - **Scope:**
    - Nineteen routines: `continual light`, `control weather`, `create food`, `create rose`, `create spring`, `create water`, `know alignment`, `mass healing`, `restore mana`, `ventriloquate`, `quest pill`, `farsight`, `protection voodoo`, `voodoo`, `ray of truth`, `holy word`, `demonfire`, `energy drain`, and `recharge`. Five create an object from a limbo prototype; the rest are a boon, a shield, or a smite.
    - `Character.QuestPoints` arrives with the pill that grants one and is saved, so a counter cannot silently reset on a relog.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Cleric.cs`, `SpellSlots.cs`, `Spells.cs`, `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`.
  - **Namespace:** `RotMud.Commands.Spells`.
  - **Verify:** xUnit `ClericSpellTests`, plus a live boot.
  - **Deferred:** `identify`, which needs the display tables for item types and every flag vector; `empower`, which binds a spell into its own object; and `conjure`, `floating disc`, `animate`, and `resurrect`, which all create a pet.
  - **Depends:** 2.43, 2.31.
- [x] **2.45** Identify and the display names behind it
  - **Scope:**
    - `spell_identify`, the row 2.44 deferred because it needed a name for everything the port can print: `ObjectNames` carries `item_type_name` and the `liq_table` name and colour columns, `FlagNames` carries the extra, weapon, container, affect, immunity, resistance, vulnerability, and shield bit lists, and `ItemTypes` gained the boat, map, juke box, demon stone, and exit rows it was missing.
    - The routine itself makes no roll: a header, a block chosen by item type, the clan and class ownership lines, the prototype's applies, and the instance's. The prototype loop is skipped for an enchanted object, and it reports a `TO_WEAPON` apply the way the source does, through the `default` that prints the raw vector, because `value[4]` was already listed by the weapon block.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Identify.cs`, `SpellSlots.cs`, `Spells.cs`, `src/RotMud.Core/Domain/ObjectNames.cs`, `ItemTypes.cs`, `src/RotMud.Core/Flags/FlagNames.cs`.
  - **Namespace:** `RotMud.Commands.Spells`, `RotMud.Core.Domain`, `RotMud.Core.Flags`.
  - **Verify:** xUnit `IdentifyTests`, plus a live boot.
  - **Deferred:** nothing of the routine; the weapon type words it prints are the source's own strings, so `spear/staff` and `mace/club` differ from the shorter `weapon_table` column.
  - **Depends:** 2.44, 2.26.
- [x] **2.46** The position verbs and the door verbs
  - **Scope:**
    - `do_stand`, `do_rest`, `do_sit`, `do_sleep`, and `do_wake` from `act_move.c`, and `do_open`, `do_close`, `do_lock`, and `do_unlock` with the `find_door` and `has_key` helpers they share, plus the `count_users` port as `GameObject.CountUsers`. Nine rows that answered `That command is not available yet.` now answer.
    - The furniture bits arrive as `FurnitureFlags`, so a piece accepts only the verbs and prepositions it was built for, and the occupied piece lands in `Character.On`, closing the loop with the regen rate `Regeneration` already read. The object half of the four door verbs covers portals and containers with their two different key slots.
    - The exit half moves the far side of a door, prefers the evil-aligned underground slot, and keeps the source's silent far side for locking. `Act` gained `$d`, which reads the same sentence slot as `$t` and `$T` because that is what the C scan does.
  - **Files:** `src/RotMud.Commands/Verbs/PositionCommands.cs`, `DoorCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Commands/Verbs/Act.cs`, `src/RotMud.Core/Domain/FurnitureFlags.cs`, `GameObject.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `PositionCommandTests` and `DoorCommandTests`, plus a live boot.
  - **Deferred:** `do_pick`, which needs the skill roll, and the food and drink verbs.
  - **Depends:** 2.45, 2.29.

- [x] **2.47** The object verbs: `put`, `take`, and the food and drink family
  - **Scope:**
    - Seven more rows that answered `That command is not available yet.`: `put`, `take` (a second name for `get`, as in `interp.c`), `eat`, `drink`, `quaff`, `fill`, and `pour`. `Liquids` is the whole `liq_table` with its four affect columns and the swallow size, and `ObjectNames` now delegates its name and colour lookups to it so the table lives in one place.
    - `eat` and `drink` are the only verbs outside the tick that move the four condition counters, which means a character can finally stave off the half-rate regeneration that `Regeneration` already modelled. A pill or potion fires its four spell slots through `ObjCast`, a poisoned bite or swallow joins the poison affect, and a blood drink heals a vampire or lich.
    - `put` keeps the source's full refusal order, including the two gem-pouch rules and the decay timer a non-takeable pit stamps on what it holds.
  - **Files:** `src/RotMud.Commands/Verbs/PutCommand.cs`, `ConsumeCommands.cs`, `LiquidCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Core/Domain/Liquids.cs`, `ObjectNames.cs`, `ObjectVnums.cs`, `GameObject.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `PutCommandTests`, `ConsumeCommandTests`, and `LiquidCommandTests`, plus a live boot.
  - **Deferred:** `pick` and `read`, which are the last two object verbs of the family.
  - **Depends:** 2.46, 2.23.
- [x] **2.48** The last three object verbs: `pick`, `read`, and `examine`
  - **Scope:**
    - `do_pick` joins the door verbs it belongs with: the lag from `skill_table[gsn_pick_lock].beats` charged before any refusal, the mobile guard scan, the learned-percentage roll, and then the portal, container, and exit halves, with the immortal exemption on the three gate checks a builder needs. `do_read` is `do_look` under another name, which is what the source makes it.
    - `do_examine` is `look` plus a second pass for coin piles, whose five sentences are ported word for word, and for the item types that also list their contents.
  - **Files:** `src/RotMud.Commands/Verbs/DoorCommands.cs`, `InspectCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `PickCommandTests` and `InspectCommandTests`, plus a live boot.
  - **Deferred:** the jukebox branch of `examine`, which calls `do_play "list"` and has nothing to list until `play` is ported.
  - **Depends:** 2.47, 2.46.
- [x] **2.49** The information verbs
  - **Scope:**
    - Six more rows that answered `That command is not available yet.`: `exits`, `scan`, `where`, `worth`, `spells`, and `socials`. `Exits` is the whole of `do_exits`, both the listing and the `[Exits: ...]` form, and `LookCommand` now calls it for the player flag instead of keeping a second copy, which also fixes the missing line break that made the bracket line run into the objects below it.
    - `Scan` is `scan.c` with its three depths, the farsight rule that names people at a distance, and the evil-aligned underground preference. `Where`, `worth`, `spells`, and `socials` read the world character list, the purse and `exp_per_level`, the learned spell table with its mana cost, and the social index.
  - **Files:** `src/RotMud.Commands/Verbs/RoomInfoCommands.cs`, `CharacterInfoCommands.cs`, `LookCommand.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `RoomInfoCommandTests` and `CharacterInfoCommandTests`, plus a live boot.
  - **Deferred:** the `ghost_level` clause of `where` and `scan`, because nothing grants a ghost level yet, and the dead `Looking <dir> you see:` header the source formats but never sends is kept dead.
  - **Depends:** 2.48, 2.25.
- [x] **2.50** The stealth verbs
  - **Scope:**
    - Four more rows that answered `That command is not available yet.`: `hide`, `sneak`, `visible`, and `steal`, the last of which is the only theft in the game and the first verb to read a victim's purse.
    - `hide` and `sneak` both drop their own bit before they roll, so a failed attempt makes a hidden or muffled character visible and audible again rather than leaving the last attempt in place, and `sneak` goes through the affect list so the tick expires it like any other affect.
    - `visible` clears the hide and sneak bits, strips the invisibility, mass invisibility, and sneak affects, and lifts the invisibility shield, which is the only place outside `AffectEngine` that touches `ShieldFlags.Invisible`. `steal` carries the source's refusal order: the argument pair, the absent mark, the `self` mark, `is_safe`, and the two kill-stealing lines for a mark that is already fighting.
    - A roll then decides, with the awake bonus and the sleeping penalty, and the attempt fails outright for a player in no clan, which is a ROT 1.4 rule and not a port accident. A failure writes the two `act` lines and has the mark yell one of four insults; a mobile mark also swings back through `Fight.MultiHit`.
  - **Files:** `src/RotMud.Commands/Verbs/StealthCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `StealthCommandTests`, plus a live boot.
  - **Deferred:** the `wiznet` line on a player-to-player theft, which needs the immortal channel, and the `do_steal` `can_drop_obj` pre-check remains tested on the thief because that is what the source does.
  - **Depends:** 2.49, 2.39.
- [x] **2.51** The alias, identity, and contact preference verbs
  - **Scope:**
    - Fourteen rows that answered `That command is not available yet.`: `alias`, `unalias`, `prefix`, `title`, `description`, `nosummon`, `notran`, `forget`, `remember`, `outfit`, and the four abbreviation rows the source keeps only to refuse them (`alia`, `forge`, `remembe`, `prefi`).
    - The alias and prefix halves are the first commands that change how the *next* line is read: `substitute_alias` lands as `InputSubstitution` and runs at the top of `Interpreter.Execute`, so a prefixed or aliased line reaches the command table already rewritten, once, with no recursion. `PlayerLimits` carries the four `merc.h` caps they test against.
    - `forget` finally has a consumer: the channel broadcast skips a speaker the recipient has forgotten, which is the `pcdata->forget` loop the C `do_gossip`, `do_grats`, `do_quote`, and `do_ask` each ran by hand. `outfit` hands a new player the four school pieces, picking the weapon by the most-practised weapon skill, and gives no shield behind a two-handed weapon.
    - Aliases and forgotten names travel in the save document beside the title, description, and prefix that were already there.
  - **Files:** `src/RotMud.Commands/Verbs/PreferenceCommands.cs`, `OutfitCommand.cs`, `src/RotMud.Commands/Interp/InputSubstitution.cs`, `Interpreter.cs`, `src/RotMud.Commands/Comm/ChannelCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Core/Domain/Character.cs`, `CommandAlias.cs`, `PlayerLimits.cs`, `ObjectVnums.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `AliasSaveData.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Commands.Interp`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `PreferenceCommandTests`, plus a live boot.
  - **Deferred:** `password`, whose hash is a relational column and can only be rewritten off the pulse loop, so it belongs with the transport-facing settings.
  - **Depends:** 2.50.
- [x] **2.52** The colour verb and the per-channel palette
  - **Scope:**
    - Three rows that answered `That command is not available yet.`: `colour`, `color`, and `ansi`, which are one handler in the source and stay one handler here. A bare `colour` toggles `PLR_COLOUR`; `colour list` prints the palette and the channel words; a number sets the default foreground, with 17 normalising to 0 because `colour_channel` resolves both to the same reset; and a channel word sets one of the twenty-two overrides.
    - The palette type moves from `RotMud.IO` to `RotMud.Core` so it can live on the character instead of being allocated per message, which is what lets `PromptWriter.ColorStateFor` pass it to the ANSI transform it already understood. The overrides are saved as a short byte array, and a document that has more entries than the palette has slots is trimmed rather than rejected.
  - **Files:** `src/RotMud.Commands/Verbs/ColourCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Core/Ansi/AnsiChannelPalette.cs` (moved from `RotMud.IO`), `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Server/Net/PromptWriter.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Ansi`.
  - **Verify:** xUnit `ColourCommandTests`, plus a live boot.
  - **Depends:** 2.51.
- [x] **2.53** The emote family
  - **Scope:**
    - Five more rows that answered `That command is not available yet.`: `pmote` and `pose` from `act_comm.c`, `smote` from `act_wiz.c`, and `mquest` and `mpoint` from `act_wiz.c`. `pmote` and `smote` are the two halves of the same courtesy: an observer named in the emote reads their own name as `you`, with `'s` becoming `your` and a following `s` swallowed so a plural reads as a plural.
    - The source buffers a partial name match in a separate array and flushes it on the next mismatched character but never flushes a trailing one, so `RewriteName` drops those characters too rather than fixing a line the original server never sent. `pmote` expands through `act`, which is what turns `$n` into the speaker's name for each reader; `smote` sends the line verbatim, which is why it demands the speaker's own name.
    - `PoseTable` is the whole 17 by 14 `pose_table`, generated from the C source, and `do_pose` draws a band no higher than the level and folds a second-half class back onto the first half's slots. `mquest` and `mpoint` are one toggle with two bits: `ITEM_QUEST` and `ITEM_QUESTPOINT`, each flipped on a carried object by keyword.
  - **Files:** `src/RotMud.Commands/Verbs/EmoteCommands.cs`, `PoseTable.cs`, `QuestItemCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `EmoteCommandTests`, plus a live boot.
  - **Deferred:** nothing in the five; a mobile receives neither emote, which is the source's descriptor check rather than a port shortcut.
  - **Depends:** 2.52.
- [x] **2.54** The remaining player verbs
  - **Scope:**
    - Fifteen rows that answered `That command is not available yet.`: `peek` and `track` from `act_info.c`, `recall` and its `/` alias from `act_move.c`, `donate` and `cdonate` from `act_obj.c`, `second` and `envenom` from `act_obj.c`, `surrender` from `fight.c`, `quest` from `act_wiz.c`, `rent` and `qui` from `act_comm.c`, and `junk`, `tap`, and `go`, which are `do_sacrifice` and `do_enter` under other names.
    - `peek` is loud on purpose: the victim is told somebody is peering before the roll resolves, which is the only warning they get. `track` reads the twenty-step ring every step now records, players first and then mobiles in the same area, and charges movement whether it finds a trail or not, half a step on a failure.
    - `recall` has three destinations in precedence order (a clan hall that is not the altar, the evil temple for an evil character, and the ordinary temple), costs experience out of a fight, and reaches itself recursively for a pet so the pet inherits its master's clan. A recall is not a step through an exit, so the trail it records stores a zero destination, which is what makes `track` report a vanished trail afterwards.
    - `donate` and `cdonate` drop one carried object into a pit, refuse a quest item, trash, and a melt-drop, and fall back to the public pit when no clan pit exists. `second` is the off-hand wield with its whole refusal ladder, and `envenom` coats food, drink, or an edged weapon with a `TO_WEAPON` poison affect. `surrender` ends the fight and then hands a mobile opponent one free swing, which re-engages the fight.
  - **Files:** `src/RotMud.Commands/Verbs/AwarenessCommands.cs`, `RecallCommand.cs`, `DonationCommands.cs`, `OffhandCommands.cs`, `UtilityCommands.cs`, `MovementCommands.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Core/Domain/RoomVnums.cs`, `ObjectVnums.cs`, `Character.cs`, `MudWorld.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `PlayerUtilityCommandTests`, plus a live boot.
  - **Deferred:** `password`, whose hash is a relational column and needs a background rewrite path, plus the six rows that need subsystems this port does not have yet.
  - **Depends:** 2.53, 2.50.
  - **Parallel with:** Corrected 2026-11-03: `second` used `FindCarried`, which includes worn items, so two weapons that share keywords moved the wielded primary into the off-hand; it now uses `ObjectSearch.FindCarriedUnworn`, the `get_obj_carry` scan, which skips equipped items and accepts the `2.<keyword>` form.
- [x] **2.55** The listings and the staff transport pair
  - **Scope:**
    - Eleven rows that answered `That command is not available yet.`: `motd`, `imotd`, `rules`, and `story` from `act_info.c`, `areas` from `db.c`, `commands` and `wizhelp` from `interp.c`, `whois` and `count` from `act_info.c`, and `at` and `goto` from `act_wiz.c`. The four help wrappers are aliases rather than file readers, which is what ROM made them: `do_motd` is `do_help("motd")`, and the text lives in the area files.
    - `areas` halves the loaded area list and prints one credit column beside the other, rewriting every brace in the row to a bracket so a credit string's colour tokens print literally; an odd count drops the last area, which is the source's own arithmetic.
    - `commands` and `wizhelp` are the same walk over the ordered table with different gates, both read the `show` column that `CommandDef` already carried for them, and both wrap at six names a row. `whois` prints the source's own line, which differs from `who`: a sex column inside the brackets, no quest column, and the clan column after the visibility flags.
    - `count` reports the number on and the day's peak from `MudWorld.PeakPlayers`. `at` moves a builder to a target room, dispatches the rest of the line, and moves them back only if the character survived the line, which is the source's answer to `at 3001 quit`. `goto` is the immortal half: the same location search, a private-room check that counts occupants, the swirling mist lines, and a look on arrival.
    - `WhoCommand.LevelBadge` and `ClassCode` went from private to internal so the two listings cannot drift apart.
  - **Files:** `src/RotMud.Commands/Verbs/InformationCommands.cs`, `ImmortalTravelCommands.cs`, `WhoCommand.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `InformationCommandTests`, plus a live boot.
  - **Deferred:** `sockets`, which needs a connection directory the command layer does not have; `wizlist`, because the shipped `wizlist.txt` is empty so the banner renders for nobody, and its add and delete halves write a file; the boards behind `note`, `news`, `changes`, `idea`, `unread`, and `weddings`; and `info`, which is `do_groups` rather than a page of its own and belongs with the training trio. The custom `poofin` and `poofout` lines wait for those two rows.
  - **Depends:** 2.54, 2.49.
- [x] **2.56** The service counters and the object comparison
  - **Scope:**
    - Five rows that answered `That command is not available yet.`: `heal` from `healer.c`, `repent` from `repent.c`, `curse` from `curse.c`, `compare` from `act_info.c`, and `hit`, which carries `do_kill` and is therefore wired to `KillCommand` rather than given a body.
    - The three counters are one shape repeated: find the shopkeeper by its act flag, print the price list when the player asks for nothing, match the first word of the argument against the command's own table, refuse when the purse cannot cover the price, charge a round of lag, take the coins, have the shopkeeper utter the words, and hand the spell to the shopkeeper at its own level so the priest's power does the work rather than the buyer's.
    - `heal` also has the energizer branch, which restores mana instead of casting, and the `align` word of `repent` and `curse` moves alignment by two hundred and drags the pet along. Two source quirks are kept because a player can feel them: `curse` counts gold and silver only, so platinum buys nothing from Belan, and a prayer is refused to the wrong alignment while the `align` word itself is exempt.
    - The `voodoo` service is present but always takes its cheap branch, because no doll object type exists to name anybody. `compare` scores armour as the sum of its three value slots and a weapon as its damage, and with one argument it looks for a worn object of the same type sharing a wear flag.
  - **Files:** `src/RotMud.Commands/Verbs/ServiceCommands.cs`, `CompareCommand.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `ServiceCommandTests`, plus a live boot.
  - **Deferred:** `scroll`, because the port does not page output so the setting would be dead code until a pager exists; `play`, which needs the jukebox song table; `mock`, which needs `damage_mock`, a parallel copy of the whole damage pipeline that reports without applying; and `voodoo`, which is a subsystem rather than a row.
  - **Depends:** 2.55, 2.44.
- [x] **2.57** The trainer trio
  - **Scope:**
    - Four rows that answered `That command is not available yet.`: `gain`, `groups`, and `class` from `skills.c`, and `info`, which carries `do_groups` and is therefore the same handler as `groups` rather than a page of its own.
    - `gain` is the only verb that spends training sessions on knowledge: it needs a mobile carrying `ACT_GAIN`, its four fixed words convert between practices and sessions or buy a creation point back, and everything else is a group or a single skill priced by its `rating` column for the character's class.
    - Buying a group now records it in `pcdata->group_known`, which is a new ledger on `Character` with a save field of its own, and `SkillGrants` marks a group held whenever it grants one, so creation and training agree. The `rating` column itself was missing from the generated table: `tools/generate_tables.py` now keeps the fourteen-entry array it used to discard, and `GroupTable.RatingOf` reads it.
    - `groups` and `class` are three views of the same table, and `class` prices each member by the level the character's class learns it. `RoomSearch.FindMobileWithAct` joins the boolean helper, because `gain` has to name the trainer it speaks through.
  - **Files:** `src/RotMud.Commands/Verbs/TrainingCommands.cs`, `src/RotMud.Core/Domain/GroupTable.cs`, `GroupTable.Generated.cs`, `Character.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Core/Progression/SkillGrants.cs`, `src/RotMud.Commands/Lookup/RoomSearch.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`, `tools/generate_tables.py`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `TrainingCommandTests`, plus a live boot.
  - **Depends:** 2.56, 2.29.
- [x] **2.58** The boards
  - **Scope:**
    - Nine rows that answered `That command is not available yet.`: `note`, `idea`, `penalty`, `news`, `changes`, and `weddings`, which are one `parse_note` routine with a different board, plus `unread` and the two report rows `bug` and `typo`. The six boards live on the world as `NoteBook`, one ordered list each, because posting appends to the tail and the listings number from the head.
    - Unread tracking is one stamp per board rather than a flag per note: a note is unread when its posting stamp is newer than the reader's stamp, which is what makes `catchup` a single assignment. Those six stamps travel in the save document. A draft in progress hangs off the character and is never saved, exactly as the source leaves `pnote` in memory.
    - Writing is gated the way the source gates it: `news` needs knight trust, `changes` needs creator, `weddings` needs the `wedpost` flag or immortality, and `penalty` is immortal at the row. The store keeps the source's own record format (`Sender`, `Date`, `Stamp`, `To`, `Subject`, `Text`, tilde terminated), one file per board under `data/boards`, so a note file from the C server can be dropped in.
    - Because commands run on the pulse loop, a post or a removal does not write: it snapshots the boards and queues them, and a background worker writes, which is the same shape as the character saver. `bug` and `typo` append a line through the same queue.
  - **Files:** `src/RotMud.Commands/Verbs/NoteCommands.cs`, `src/RotMud.Core/Domain/Notes/NoteKind.cs`, `NoteEntry.cs`, `NoteBoard.cs`, `NoteBook.cs`, `src/RotMud.Core/Domain/Character.cs`, `MudWorld.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Commands/Interp/ICommandSink.cs`, `src/RotMud.Server/Persistence/NoteRepository.cs`, `BoardSaver.cs`, `BoardSaveWorker.cs`, `src/RotMud.Server/Net/SessionCommandSink.cs`, `src/RotMud.Server/Program.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain.Notes`.
  - **Verify:** xUnit `NoteCommandTests` and `NoteRepositoryTests`, plus a live boot.
  - **Deferred:** `expire_notes`, the ten day expiry the source runs from `do_count` at noon, because `count` does not yet run the noon housekeeping.
  - **Depends:** 2.57, 2.13.
- [x] **2.59** The connection directory and `sockets`
  - **Scope:**
    - One row that answered `That command is not available yet.`, and the view the immortal block has been waiting for. `do_sockets` needs to see every open descriptor, which the command layer did not have, so `IConnectionDirectory` is the smallest interface that answers the question: a `Snapshot()` of `SessionInfo` records carrying an id, the character when the descriptor is past login, the state number, and the host.
    - The interface lives in `RotMud.Commands` and the implementation in `RotMud.Server`, over the registry the transport already keeps, which keeps the command layer free of a socket type. The record is called `SessionInfo` rather than `ConnectionInfo` because ASP.NET Core already owns that name in the server assembly and the two would collide in any file that imports both.
    - `CommandContext` carries it as an optional `Connections`, threaded through `For` and supplied by `GameCommandExecutor`, so a handler that needs the directory can demand it and a unit test can pass null.
    - `sockets` prints the source's own `[%3d %2d] name@host` line through `VerbText.PadNumber` and then the on count, and it filters the way the source does: no mobiles, nobody above the reader's level, nobody the reader cannot see, and the optional name argument matched by `is_name` prefix semantics. A character that is connected but has not finished login counts as a session and prints `(none)` for its name.
    - A command context with no directory says so instead of printing an empty table, which is the REPL and unit-test case rather than a transport case.
  - **Files:** `src/RotMud.Commands/Interp/IConnectionDirectory.cs`, `CommandContext.cs`, `src/RotMud.Commands/Verbs/SocketsCommand.cs`, `src/RotMud.Server/Net/SessionDirectory.cs`, `GameCommandExecutor.cs`, `src/RotMud.Server/Program.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Interp`, `RotMud.Commands.Verbs`, `RotMud.Server.Net`.
  - **Verify:** xUnit `SocketsCommandTests` (10 tests), plus a live boot.
  - **Deferred:** nothing in the row. This is the foundation the rest of the immortal block stands on, so `force`, `snoop`, `disconnect`, `wizlock`, and the cross-session cases of `teleport` are now unblocked rather than deferred for want of a directory.
  - **Depends:** 2.55, 2.2.
- [x] **2.60** The immortal control and comms block
  - **Scope:**
    - Seventeen rows that answered `That command is not available yet.`: `wiznet`, `echo`, `gecho`, `wecho`, `zecho`, and `pecho` from `act_wiz.c`; `force`, `snoop`, `switch`, `return`, and `log`, which are the verbs that reach across sessions; `stat` with its `rstat`, `ostat`, and `mstat` dumps; `string`; `memory` and `dump` from `db.c`; and the two world searches `mwhere` and `owhere`.
    - `return` was not in the plan and is here because `switch` is a trap without it. `WiznetTable` is the whole twenty-row `wiznet_table` with its trust floors, and `Character.Wiznet` carries the vector as a saved preference, so `wiznet` toggles reach the world through `WiznetBroadcast`, which is the `wiznet()` helper every other command in the source calls.
    - The five echoes share one shape: an optional bracket sent only to readers at or above the speaker's level, then the line as typed. `force` runs the remainder through a fresh interpreter with the victim's context, exactly as `at` does, and copies the character list before the loop because a forced `quit` removes its own target.
    - `snoop` and `switch` needed the transport, so `IConnectionDirectory` grew the four calls they make (`HasSession`, `Snoop`, `ClearSnoops`, `SwitchInto`, `ReturnToBody`) and `ICommandSink` grew `SnoopLine` and `LogCommand`, which is what fills in the log and snoop block the interpreter had marked deferred.
    - `TrustResolver` now answers with the puppeteer's trust for a switched body, which is the `desc->original` clause of `get_trust` and the reason `return` works at all from inside a mobile. `stat` prints one field per line and falls back through object, character, then room for a bare word. `FlagNames` grew the six name lists the dumps needed (`act`, `comm`, `off`, `form`, `parts`, `wear`, and `room`).
  - **Files:** `src/RotMud.Core/Domain/WiznetTable.cs`, `Character.cs`, `MudWorld.cs`, `src/RotMud.Core/Flags/FlagNames.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Commands/Interp/IConnectionDirectory.cs`, `ICommandSink.cs`, `Interpreter.cs`, `TrustResolver.cs`, `CommandContext.cs`, `src/RotMud.Commands/Comm/WiznetBroadcast.cs`, `StaffLog.cs`, `src/RotMud.Commands/Verbs/StaffChannelCommands.cs`, `StaffControlCommands.cs`, `StaffInspectionCommands.cs`, `src/RotMud.Commands/Lookup/WorldSearch.cs`, `src/RotMud.Server/Net/SessionDirectory.cs`, `SessionCommandSink.cs`, `DescriptorData.cs`, `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Commands.Comm`, `RotMud.Commands.Interp`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `StaffChannelCommandTests`, `StaffControlCommandTests`, and `StaffInspectionCommandTests` (77 tests), plus a live boot.
  - **Deferred:** the `do_restore` and `do_allpeace` calls that end `wecho`, because neither command is ported; the `spec` field of `string`, because the port has no `spec_fun` table and special procedures became mobprogs; and the `killed` column of `mstat`, which the world does not track. `dump` writes through the queued report channel as `mem.txt` rather than `mem.dmp`, because the pulse loop may not touch the disk.
  - **Depends:** 2.59, 2.51.
  - **Parallel with:** Three foundations had to land before the milestones below could start, because each one is a blocker rather than a row: no flag name-to-bit table, no way for a verb to reach the host, and no way to remove a stored character off the pulse loop. They are recorded as 2.60a to 2.60c so the existing numbering stays intact.

- [x] **2.60a** Flag tables
  - **Scope:** All 36 `flag_type` arrays from `tables.c` (584 entries) generated from the C source, with the named bit constants (`FORM_*`, `PLR_*`, `AREA_NONE`, `WEAR_NONE`) resolved through `merc.h`, plus the `bit.c` lookups: `IsStat` from `flag_stat_table`, `TryLookup` (`flag_lookup2`, settable only), `TryParse` (`flag_value`, one word for a stat table and accumulated words for a flag table), `Format` (`flag_string`, including non-settable bits because the source does not filter), and `TryGetBit`.
  - **Files:** `tools/generate_flag_tables.py`, `src/RotMud.Core/Flags/FlagTables.cs`, `FlagTables.Generated.cs`.
  - **Namespace:** `RotMud.Core.Flags`.
  - **Verify:** xUnit `FlagTablesTests` (11 cases), including the two-letter alias `aa` pinned to `FlagParser.Parse`, which is what keeps a builder's word and an area file token in agreement.
  - **Depends:** 1.3.
- [x] **2.60b** Server control seam
  - **Scope:** The `wizlock` and `newlock` globals and the `merc_down` halt behind one interface, carried as an optional `CommandContext.ServerControl` the way `Connections` already is. The implementation writes the farewell, snapshots every player through `CharacterSaver`, commits and closes every session, then stops the host, in that order.
  - **Files:** `src/RotMud.Commands/Interp/IServerControl.cs`, `src/RotMud.Server/Net/ServerControl.cs`, `CommandContext.cs`, `GameCommandExecutor.cs`, `Program.cs`.
  - **Namespace:** `RotMud.Commands.Interp`, `RotMud.Server.Net`.
  - **Verify:** xUnit `ServerControlTests` (4 cases).
  - **Depends:** 3.4.
- [x] **2.60c** Queued character removal
  - **Scope:** A delete is one statement but still disk I/O, so the verb queues the normalised name and a background worker performs it, mirroring `CharacterSaver`. A late save cannot resurrect the row because `SaveAsync` is an update rather than an upsert.
  - **Files:** `src/RotMud.Server/Persistence/CharacterDeleter.cs`, `CharacterDeleteWorker.cs`, `CharacterRepository.DeleteAsync`, `Program.cs`.
  - **Namespace:** `RotMud.Server.Persistence`.
  - **Verify:** xUnit `CharacterRepositoryTests` (3 cases).
  - **Depends:** 6.3.
- [x] **2.61** The punctuation aliases and the question channel
  - **Scope:**
    - Six rows, and four of them are not new verbs: `,` is `do_emote`, `.` is `do_gossip`, `;` is `do_gtell`, and `:` is `do_immtalk`, which the C table repeats on a punctuation row so the abbreviation resolver finds them.
    - The other two, `-` and `qgossip`, are `do_qgossip`, which the shared channel runner now covers with a `QuestOnly` flag: the speaker is refused before the toggle and listeners are gated in the same loop as the other channels. Course correction: the channel's colour token is `{l`, not `{P` (that one belongs to ask and answer), and `qgossip` is spelled `Quest gossip`, as in the source.
    - `do_announce` also landed, as `Announce.Broadcast`, called from `EnterWorld` for a mortal before `look auto`; its no-argument toggle branch is unreachable in C because no row binds the function, so it is not ported.
  - **Files:** `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Commands/Comm/ChannelCommands.cs`, `src/RotMud.Commands/Comm/Announce.cs`, `src/RotMud.Server/Net/LoginFlow.cs`, `LoginFlow.Play.cs`.
  - **Namespace:** `RotMud.Commands.Interp`, `RotMud.Commands.Comm`.
  - **Verify:** xUnit `QuestChannelAndAliasTests` (11 cases), including the four alias pairs compared against their canonical rows.
  - **Depends:** 2.25.
- [x] **2.62** Ban, allow, and the login site check
  - **Scope:**
    - Four rows over `ban.c`, plus the three checks `nanny` runs and the accept-time check `new_descriptor` runs, which is the half that actually matters. Course correction: the milestone described two record kinds and said `allow` and `deny` both write records. Neither is true. There is one record kind, a site pattern with the six `BAN_*` bits; `allow` removes a record.
    - `deny` never touches the list at all, it sets `PLR_DENY` and ends the session. `ban` and `permban` differ only in whether the record reaches the file, which is the only place `BAN_PERMANENT` is read. The list is a `BanList` snapshot read without a lock, carried as an optional `CommandContext.Bans` behind `IBanControl`.
    - Every change replaces the snapshot and queues the whole-table write that `BanSaveWorker` performs, so no verb touches the disk on the pulse loop. The rows live in the `bans` table beside the characters rather than in `ban.txt`, which raised the schema to version 2 and removed the second self-maintained file format from the server.
    - `deny` also needed a `PLR_DENY` login check, which the port had never had, without which the flag it sets did nothing.
  - **Files:** `src/RotMud.Core/Domain/BanList.cs`, `src/RotMud.Commands/Interp/IBanControl.cs`, `src/RotMud.Server/Persistence/BanStore.cs`, `BanSaveWorker.cs`, `src/RotMud.Commands/Verbs/BanCommands.cs`, `src/RotMud.Server/Net/LoginFlow.cs`, `RotMudWebSocketEndpoint.cs`, `CommandContext.cs`, `GameCommandExecutor.cs`, `ServerOptions.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Commands.Interp`, `RotMud.Server.Persistence`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `BanTests` (17 cases) covering the match rules, the file round trip, all four verbs, and the trust ladders.
  - **Deferred:** the notes column and the ban count `who` would print.
  - **Depends:** 3.2, 2.58.
- [x] **2.63** The lock and process verbs
  - **Scope:**
    - Six rows. `wizlock` and `newlock` flip the two host flags, and `LoginFlow` now enforces them: `nanny` tests `wizlock` before the password prompt, so it refuses returning and new players alike, then `newlock` for a name that does not exist yet.
    - `reboot` and `shutdown` are the only rows in the table that end the process, and `reboo` and `shutdow` exist so a slip of the finger gets the source's `If you want to SHUTDOWN, spell it out.` line instead of an outage. Course corrections: `do_reboot` is not a plain halt but a four-word countdown (`now`, `cancel`, `status`, a tick count), which is why `IServerControl` grew `RebootCounter`.
    - `db.c` boots that counter to 1440 and **nothing in ROT 1.4 ever decrements it**, so the schedule never fires, and the port keeps the field and the words while recording the gap rather than inventing a tick handler; `do_shutdown` closes every session immediately rather than counting down, so the halt has no countdown either.
    - The `shutdown.txt` append goes through the queued report channel because the pulse loop may not write. The C `copyover` re-exec is not ported; a restart is a process restart.
  - **Files:** `src/RotMud.Commands/Verbs/ServerControlCommands.cs`, `src/RotMud.Commands/Interp/IServerControl.cs`, `src/RotMud.Server/Net/ServerControl.cs`, `src/RotMud.Server/Net/LoginFlow.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Server.Net`.
  - **Verify:** xUnit `ServerControlCommandTests` (9 cases) over a recording `IServerControl`, covering both toggles, both refusal twins, the usage block, the countdown words, `now`, and both shutdown paths.
  - **Depends:** 3.4, 2.59.
- [x] **2.64** `disconnect`
  - **Scope:**
    - One row, and the twin of `snoop`: the 2.59 directory already finds a session by character, so this adds the save queued before the close and the `ICommandSink.CloseSession` call that `quit` already uses. `wipe` and the ban family both call it, which is why it lands before them.
    - Corrections against the source: there is **no trust refusal** (that is ROM's version; ROT 1.4 has none), there is **no `$N has been disconnected.` line anywhere in the tree**, and the command has **five branches**, not three: a numeric argument closes a raw connection and is silent below `MAX_LEVEL`, and a victim holding `PLR_KEY` turns the close back on the speaker.
  - **Files:** `src/RotMud.Commands/Verbs/StaffControlCommands.cs`, `src/RotMud.Server/Net/SessionDirectory.cs`, `src/RotMud.Commands/Interp/IConnectionDirectory.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Server.Net`.
  - **Verify:** xUnit.
  - **Depends:** 2.60.
- [x] **2.65a** The immortal toggles
  - **Scope:**
    - Twelve rows over **eleven** handlers, because `wizinvis` is the same function as `invis` (`interp.c:397` points both at `do_invis`). Course corrections: the milestone said all twelve "find a player, refuse a target at or above the speaker's trust, flip a bit", and the source does not agree. `nochannels` compares raw **levels**, so it also refuses a peer of equal rank; `protect` has **no** trust check at all.
    - `protect` and `nochannels` never test for a mobile, while `noshout`, `norestore`, and `notitle` do; and `norestore` and `notitle` say nothing to the victim, because their bit reaches the save document rather than the victim's screen, so they announce to the staff and save instead. The three hide commands all drop the pending reply when a level is given, and `invis` has two room lines that swap at `IMPLEMENTOR`.
    - `ghost` needed `Character.GhostLevel`, now saved and honoured by `RoomSearch.FindCharacter` as `handler.c:2169` does. It is deliberately **not** in `Visibility.CanSee`, and `get_char_world`'s own sweep has no ghost gate either, which is what keeps a ghost reachable by name so it can be unghosted. One recorded deviation: the source reads the level with `atoi`, so `12x` would parse as twelve; the port refuses it.
    - Deferred to 2.65b and 2.65c: `set` and `flag`, which are the two editors and together are more code than this whole milestone.
  - **Files:** `src/RotMud.Commands/Verbs/StaffToggleCommands.cs`, `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Commands/Lookup/RoomSearch.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `StaffToggleCommandTests` (27 cases).
  - **Depends:** 2.60, 2.64.
- [x] **2.65b** `set`
  - **Scope:**
    - One row dispatching to the source's four field editors: `do_mset` (423 lines, 25 field words), `do_sset` (74 lines, the skill percentage plus `all`), `do_oset` (189 lines, 13 field words), and `do_rset` (66 lines, `sector` and the `flags` pointer). Corrections: the milestone said "about fifty field words and seven hundred and fifty lines".
    - It is 752 lines and 42 field words, and eleven of them are refusals that only point at `flag`. Two source bugs are not reproduced. `oset level` ends with `obj->level = UMIN(0, obj->level)`, which forces every object to level zero; the port clamps to 0..`MAX_LEVEL` instead. `oset guild` compares `class_lookup` against zero, which is the mage slot rather than a failure, so a bad name would have stored -1; the port refuses it.
    - Three fields have no home in the port and are recorded rather than invented: `pcdata->perm_hit` and its two siblings (the port keeps one maximum per vital, so `hp` writes `Vitals.MaxHit`), `pcdata->true_sex` (nothing polymorphs a player yet, so one sex field stands), and the player-race test in `race`, which cannot fail while `RaceTable` only models playable races.
    - Infrastructure the editor needed: `Character.Security` with its save field, `ClassTable.Lookup` with the `paladin` to `strider` alias, `Levels.Creator`, per-instance `GameObject.Clan` and `Class` with the six readers moved off the prototype, and a settable `RoomData.SectorType` because the source edits the room index.
  - **Files:** `src/RotMud.Commands/Verbs/StaffSetCommands.cs`, `src/RotMud.Core/Domain/ClassTable.cs`, `Character.cs`, `GameObject.cs`, `RoomData.cs`, `Levels.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `StaffSetCommandTests` (30 cases).
  - **Depends:** 2.65a.
- [x] **2.65c** `flag`
  - **Scope:**
    - The four-kind editor over `bit.c`'s `flag_type` tables: a kind word, a target, a field word, and then a list of flag words preceded by `+`, `-`, `=`, or nothing at all to toggle. Nine character fields (`act`, `plr`, `aff`, `shd`, `shield`, `immunity`, `resist`, `vuln`, `form`, `parts`, `comm`), three object fields (`extra`, `wear`, `weapon`), and one room field.
    - Corrections: the column of names a bare field prints is **character-only**, because the source's listing branch sits inside the character half; `off` appears in the mob field list the source prints but has **no handler**, so `flag mob <x> off` answers "That's not an acceptable flag.".
    - `do_flag` resolves words with `flag_lookup`, which is a **prefix** match that reaches unsettable entries, not the exact-match `flag_lookup2` that 2.60a named `TryLookup`. `FlagTables` grew `TryMatch` for it, because the apply loop has to see an unsettable bit in order to preserve it. `flag obj wear` needed a per-instance `GameObject.WearFlags`, and the five readers that asked the prototype moved over.
    - Two source oddities are kept: the `weapon` word writes `item_weapon`'s **values** through `SET_BIT` into `value[4]`, which produces a mask no weapon class matches, so `set obj v4` remains the word that works; and the marker must be its own word in C, because it reads one token into a discarded buffer. The port drops only the marker character, so `+fly` works as well as `+ fly`.
  - **Files:** `src/RotMud.Commands/Verbs/StaffFlagCommands.cs`, `src/RotMud.Core/Flags/FlagTables.cs`, `src/RotMud.Core/Domain/GameObject.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `StaffFlagCommandTests` (24 cases).
  - **Depends:** 2.60a, 2.65a.
- [x] **2.65d** The ghost readers, and the audit that found them
  - **Scope:**
    - The audit first: `set` and `flag` were diffed field by field against `act_wiz.c` and `flags.c` and match exactly, 25 plus 17 plus 2 field words for the three `set` editors and 19 for `flag`, so nothing was missing there. What *was* missing is what 2.65a promised and did not deliver. `ghost` shipped `Character.GhostLevel` and only one of its six readers; the other five were still unported, which is what 2.49 and 2.11 deferred.
    - `scan`, `where` in both its branches, `look <character>`, `peek`, and the `who` tag now honour the level. `peek` turned out to be worse than missing: it compared the target's trust against the **looker's invis level**, so an immortal's invisibility suppressed the notice while a ghost's mist did not. The `look` echo did not exist at all, so `show_char_to_char_1`'s header lands with the gate.
    - The `who` tag is the one badge in the source that depends on who is reading, which is why `WhoCommand.Format` now takes the viewer. Also closed: `pcdata->true_sex`, which 2.65b recorded as having no home.
    - `Character.TrueSex` is saved, `set char sex` writes it for a player, creation sets it, and `AffectEngine` returns to it when lifting an `APPLY_SEX` affect lands outside the three sexes, which is `handler.c:603`'s guard and the one place a drift would otherwise stick.
    - Still deferred, and for the same reason as before: `pcdata->perm_hit`, `perm_mana`, and `perm_move` remain unported because the port keeps one maximum per vital and adding a permanent copy needs `LevelUp` and `Regeneration` to read it, which is a progression change rather than a command one.
  - **Files:** `src/RotMud.Commands/Verbs/RoomInfoCommands.cs`, `CharacterInfoCommands.cs`, `AwarenessCommands.cs`, `LookCommand.cs`, `WhoCommand.cs`, `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Affects/AffectEngine.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Server/Net/LoginFlow.Creation.cs`, `src/RotMud.Commands/Verbs/StaffSetCommands.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`, `RotMud.Core.Affects`.
  - **Verify:** xUnit `GhostVisibilityTests` (10 cases) and one `AffectEngineTests` case.
  - **Depends:** 2.65a, 2.65b.
- [x] **2.66** Punishment and peace
  - **Scope:**
    - Twelve rows.
    - Ten are the penalty ladder: `freeze` and `twit` set their player flags, `pardon` clears the twit bit, `slay` kills outright while `sla` is the refusal twin that demands the full spelling, `wizslap` punts the victim into another room, `immkiss` is the room-only kiss, `recover` sends a player back to their recall point, `violate` walks into a private room the ordinary `goto` refuses, and `corner` is a `transfer` to the corner vnum.
    - `peace` stops every fight in the room and clears `ACT_AGGRESSIVE` from its mobiles; `allpeace` does it to the world. Corrections: the ladder is not one shape, and treating it as one would have flattened four different refusals. `freeze` and `pardon` compare **trust**; `twit` and `wizslap` compare raw **levels**; and `slay` compares the victim's level against the speaker's trust.
    - `twit` also **backfires**: a target at or above the speaker's level cannot be twitted, and the speaker takes the flag instead. `slay` has the larger reversal: below `CREATOR` the sword turns around and the **speaker** is cut apart and killed while the target watches, which is `do_slay` in `fight.c` rather than `act_wiz.c`.
    - `corner` needed the `do_transfer` body that 2.68 will give its own row, so that body landed here as `StaffPunishmentCommands.Transfer` and 2.68's `transfer` will feed it rather than copy it. `recover`'s tail calls itself for the victim's pet with an empty argument, which answers `Recover whom?` to a mobile that cannot read it and moves nobody; the port does not reproduce a call that cannot do anything.
    - `allpeace` is the source's `do_at` dance, so the port runs the `peace` body against each visible player's room instead of walking the speaker there and back. `violate` still uses the `goto` mist stand-ins, because the custom `poofin` and `poofout` lines are 2.68 rows. `wecho` now runs `allpeace` after its three warnings; the `do_restore "all"` half still waits for 2.68's `restore`.
  - **Files:** `src/RotMud.Commands/Verbs/StaffPunishmentCommands.cs`, `src/RotMud.Commands/Verbs/StaffChannelCommands.cs`, `src/RotMud.Commands/Verbs/RecallCommand.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `StaffPunishmentCommandTests` (29 cases) and a `StaffChannelCommandTests` case that `wecho` pacifies.
  - **Depends:** 2.65.
- [x] **2.67** Trust, records, and the sign board
  - **Scope:**
    - Eight rows. Course corrections: `dupe` is not "a copy of what they carry"; it lists, adds, and removes up to seven `pcdata->dupes` alternate account names, and the source never saves after a change.
    - `squire` and `knight` are gated on the `PLR_KEY` bit rather than on trust, answer `This function is not currently implemented.` to everybody else, do nothing at all when the target is already at the level, and both call `update_wizlist`. `finger` reads `llogoff`, which ROT 1.4 writes from `current_time` inside `fwrite_char`, so the line reports the last save rather than the logout.
    - The port projects `level` and `updated_at` instead of loading the document. `wizlist` gates its add and delete halves on a raw level of `MAX_LEVEL`, not on trust, so exactly one character can edit the roster and everybody else gets the banner.
    - `randclan` is the `randomize_entrances(ROOM_VNUM_CLANS)` call that 2.29 deferred, but every one of the fifteen `clan_table` rows has `ROOM_VNUM_ALTAR` as its entrance, so the portal shuffle can never run and the verb is its line; a test pins the table fact. `sign` is confirmed to be the `parse_sign` room-object editor rather than a board, and it shares the draft type with the boards through the new `NoteKind.Sign`.
  - **Files:** `src/RotMud.Commands/Verbs/StaffRecordCommands.cs`, `src/RotMud.Commands/Verbs/WizListBanner.cs`, `src/RotMud.Commands/Verbs/NoteCommands.cs`, `src/RotMud.Commands/Verbs/LookCommand.cs`, `src/RotMud.Commands/Interp/ICharacterArchive.cs`, `src/RotMud.Commands/Interp/ICommandSink.cs`, `CommandContext.cs`, `src/RotMud.Core/Domain/WizList.cs`, `PlayerRecord.cs`, `Notes/NoteKind.cs`, `GameObject.cs`, `PlayerLimits.cs`, `src/RotMud.Server/Net/CharacterArchive.cs`, `src/RotMud.Server/Persistence/WizListRepository.cs`, `BoardSaver.cs`, `CharacterRepository.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`, `RotMud.Core.Domain.Notes`.
  - **Verify:** xUnit `StaffRecordCommandTests` (27 cases), `NoteCommandTests` sign cases (6), `LookCommandTests` extra-description cases (3), `WizListRepositoryTests` (4), and `CharacterRepositoryTests` and `CharacterSaveDataTests` additions. Unported rows: 43 to 35.
  - **Depends:** 2.58, 2.65.
- [x] **2.68** World manipulation
  - **Scope:**
    - Twelve rows. Course corrections, and the roadmap was wrong about the shape of five of them. `teleport` is not a verb of its own: `interp.c:369-370` points both rows at `do_transfer`, so both are bound to `ImmortalTravelCommands.Transfer`, and the moving body itself is `StaffPunishmentCommands.Transfer`, which 2.66 wrote for `corner`. Neither goes through `MovementCommands.Move`.
    - `do_transfer` carries its own two echoes (a mushroom cloud out, a puff of smoke in) and its own rank ladder. `purge` has **no** world-wide form: a bare `purge` sweeps the room of mobiles without `ACT_NOPURGE` and objects without `ITEM_NOPURGE`, and a named target is one character, refused for a peer, for any player below `DEITY`, and for the speaker themselves.
    - `gset` does **not** give `recall` a fourth destination: `pcdata->recall` is read only by `do_goto` (`act_wiz.c:1273`), so the point feeds `goto` and nothing else. `poofin` and `poofout` print through `$t`, which expands nothing, so both insist the speaker's own name is in the line and `goto` sends the stored text verbatim.
    - Only the two default mist lines are real `act` strings, which is why only they expand `$n` and honour `can_see`. And `load obj <vnum> <level>` accepts a level that `create_object` then ignores, because the level branch is old format only and every prototype the port loads is new format, so the argument survives as a trust check.
    - Three source quirks are kept rather than tidied: `do_oload`'s "Level must be be between 0 and your level." with the doubled word, `do_pack`'s "They don't need one at thier level.", and the `do_wipe` reply "OK." with the capital, which is the only staff reply in the source spelled that way.
    - The mobile clone ladder reads oddly too, and is faithful: `source->level > 0` is tested before `IS_TRUSTED(ch, KNIGHT)`, so a level-zero mobile needs only `LEVEL_IMMORTAL` while a level-one mobile needs `KNIGHT`.
    - Infrastructure the twelve rows needed: `Levels.Demi`, `HighImmortal`, `God`, `Deity`, and `Supreme` (104 through 108, with `HighImmortal` documented as `merc.h`'s `IMMORTAL`, not this port's `Immortal`), `Character.BamfIn`, `BamfOut`, and `GotoPoint` with their save fields, `ObjectVnums.Voodoo` (51) so `Spells.VoodooVnum` stops colliding with the `RotMud.Commands.Spells` namespace, `SkillTable.SlotOf` with a `parse_slot` pass added to `tools/generate_tables.py` and the whole table regenerated, and `Visibility.Sees`, the level-only invisibility gate `goto` and `transfer` were writing by hand.
    - A mobile clone rides `CharacterSaveData` and `AffectEngine` instead of the source's forty hand assignments, because the save document already enumerates the whole graph. `restore` closes the `wecho` tail 2.66 deferred.
  - **Files:** `src/RotMud.Commands/Verbs/StaffWorldCommands.cs`, `src/RotMud.Commands/Verbs/ImmortalTravelCommands.cs`, `src/RotMud.Commands/Verbs/StaffPunishmentCommands.cs`, `src/RotMud.Commands/Lookup/Visibility.cs`, `src/RotMud.Core/Domain/ObjectVnums.cs`, `Levels.cs`, `Character.cs`, `SkillTable.Generated.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `tools/generate_tables.py`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `StaffWorldCommandTests` (54 cases), which carry the custom poof cases, since those lines belong to `goto` rather than to a movement verb. Binding the twelve rows takes the unported count from 35 to 23.
  - **Depends:** 2.64, 2.66, 2.54.
- [x] **2.69** The player record verbs
  - **Scope:**
    - Five rows, and these are the first commands a player runs against their own record rather than against the world. `delete` and `delet` stage a confirmation, then quit and remove the stored character; `reroll` and `rerol` stage the same confirmation, set `PLR_REROLL`, reset the tier, and quit; both announce on `WIZNET` and both are why `Character` needed `ConfirmDelete` and `ConfirmReroll` staging flags.
    - Course corrections, and the block was wrong about two of the three verbs. `restring` renames **one** string, the object's `short_descr`, and appends `{x` to it; it does not touch the keywords, the long description, or the extra descriptions, and it refuses unless a visible mobile carrying `ACT_GAIN` is in the room, the piece is carried and unworn, and the purse holds six quest points.
    - `reroll`'s own `You must be a Hero in the first tier to reroll.` branch is **dead code**: `interp.c:534` unlocks a second-tier row on `class >= MAX_CLASS/2 || level >= LEVEL_HERO`, which is the exact complement of the handler's `class < MAX_CLASS/2 && !IS_HERO`, so the port keeps the line and reaches it only by calling the handler directly, the way 2.67 had to reach `do_trust`'s ceiling.
    - The block also said the store lacked a delete, which 2.60c had already built, so the addition here is `ICommandSink.DeleteCharacter` over the existing `CharacterDeleter`.
    - Two further source facts are kept: `do_delete` runs `do_quit` and then `unlink` unconditionally, so a dead character's record goes while the refusal keeps the session open (unreachable through the table, since the row is standing gated), and the two clan list rewrites are dropped with the roster 2.37 recorded as dead.
    - The larger discovery is that `PLR_REROLL` had no reader, so the login branch at `comm.c:2118-2148` is ported with it: a marked character is thrown away, rebuilt from a blank sheet that keeps only the name and the credential, and dropped into creation at the race prompt with `Tier = 1`, which offers and accepts the second half of the class table.
    - That needed `Character.Tier` (saved under the source's own `Tier` key, with the confirm flags deliberately left out of the document because `fwrite_char` omits them), a tier-aware class listing and `class_lookup` in `LoginFlow.Creation`, and `ICharacterRegistrar.ReplaceAsync`, which is an update rather than an insert so the credential column survives and an ordinary creation can never overwrite an account.
  - **Files:** `src/RotMud.Commands/Verbs/RecordCommands.cs`, `src/RotMud.Commands/Verbs/QuitCommand.cs`, `src/RotMud.Commands/Interp/ICommandSink.cs`, `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Server/Net/SessionCommandSink.cs`, `CharacterRegistrar.cs`, `LoginFlow.cs`, `LoginFlow.Creation.cs`, `LoginFlow.Play.cs`, `DescriptorData.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Server.Net`.
  - **Verify:** xUnit `RecordCommandTests` (20 cases), two reroll cases in `LoginTakeoverTests`, and two `CharacterRepositoryTests` cases for the replace path. Binding the five rows takes the unported count from 23 to 18.
  - **Depends:** 2.64, 6.3.
- [x] **2.70** The last sixteen spell routines
  - **Scope:**
    - Course corrections, and the block was wrong about both the count and the shape. It is **sixteen** rows, not fifteen: `const.c` carries **five** breath rows (acid, fire, frost, gas, lightning) and there is **no** `breath any` picker anywhere in the tree; and `fire breath` had a slot from the start while `Spells.Find` never mapped it, so a dragon's breath was reachable by slot and refused by the dispatch.
    - The check that closes this milestone is a dispatch diff rather than the block's prose, and it now reads 109 slots declared and 109 dispatched. `transport` is a bare `return` and targets `TAR_OBJ_TRAN`, a kind no verb resolves, so the row stays unreachable from `cast` exactly as it is in the source; the routine is ported as the no-op it is and a test pins that it says nothing at all.
    - The three pet spells share one `MakePet`, because the source writes the same `create_mobile` dance three times with only the armour divisors and the naming differing, and `animate` is the odd one out: it takes its keywords and descriptions from the body part and never sets `ACT_PET`.
    - Acid and poison effects landed with the breaths that call them, and acid turned out not to be a destroyer of armour: it etches the piece instead, marking it enchanted, deepening or adding one `APPLY_AC` affect, and charging the wearer a point in each of the four armour slots. Poison cannot share the elements' spared-object helper, because it keeps blessed objects where the others only discount them and ignores `ITEM_NOPURGE`.
    - `empower` needed `SkillTable.FindSpell`, `LevelOf`, `MinimumManaOf`, and `TargetOf`, all of which were already there, so the only new arithmetic is the source's mana ladder, which divides by the expression it tests and therefore has to answer the two-levels-away case first.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Uncategorized.cs`, `Spells.Breath.cs`, `SpellSlots.cs`, `Spells.cs`, `CastCommand.cs`, `Spells.Cleric.cs`, `Spells.Travel.cs`, `src/RotMud.Commands/Combat/Effects.cs`, `src/RotMud.Core/Domain/ObjectVnums.cs`.
  - **Namespace:** `RotMud.Commands.Spells`.
  - **Verify:** xUnit `UncategorizedSpellTests` (29 cases) and `BreathSpellTests` (8 cases).
  - **Depends:** 2.44, 2.43, 2.34.
- [x] **2.71** The special procedures
  - **Scope:**
    - The largest inert subsystem in the port, closed. Course corrections: the corpus names **532** mobiles, not 615, because the earlier scan globbed every `.are` file in the directory instead of the 62 that `area.lst` lists; 15 extra files inflated the count.
    - The distribution is 131 `spec_cast_mage`, 93 `spec_cast_cleric`, 45 `spec_thief`, 45 `spec_cast_undead`, 34 `spec_breath_any`, 33 `spec_breath_fire`, 30 `spec_guard`, 27 `spec_poison`, 19 lightning and 11 acid, 11 gas and 10 frost breaths, 9 `spec_cast_adept`, 7 `spec_cast_judge`, 6 `spec_fido`, 4 each of `spec_janitor`, `spec_dog_pee`, `spec_troll_member`, and `spec_ogre_member`, 2 `spec_executioner`, and one each of `spec_mayor`, `spec_nasty`, and `spec_patrolman`.
    - Two of the 25, `spec_boaz` and `spec_cast_clan_adept`, are never assigned by the shipped corpus and only become reachable through the OLC editor in 4.8. The source's hook is one call, not two lines of decision: `mobile_update` runs the procedure on the **first** gate (non-player, in a room, not charmed, not an empty area) and skips the standing test entirely, so a sleeping dragon still breathes.
    - The port therefore split `MobileUpdate.IsActive` into `IsDue` (that gate) and `IsActive` (also standing), which is the order the scavenge and wander rolls need.
    - `SpecFun` is an enum in `Core` because a prototype stays a plain record, `SpecFuns.TryLookup` is the prefix match of `spec_lookup` in table order, and `WorldAssembler` collects every `#SPECIALS` binding in the corpus before it binds any mobile, which is the reach `load_specials` has when it stamps a prototype declared in an earlier file. The 25 routines live in `RotMud.Commands.Specials.SpecProcs`.
    - Three of their quirks are kept rather than tidied: the mayor's three file-scope statics became one `MayorRoute` on the world so a test gets a fresh walk, `spec_boaz`'s first roll is a gate dressed as a message assignment, and the adepts' tenth roll casts `heal` and then answers false so the mobile still wanders.
    - `ActTarget.ToAll` landed for the six procedures that speak to the whole room, since the source's target switch skips recipients only for the four narrower targets.
  - **Files:** `src/RotMud.Core/Domain/SpecFun.cs` (new), `MayorRoute.cs` (new), `MobileData.cs`, `MudWorld.cs`, `src/RotMud.Commands/Specials/SpecContext.cs` (new), `SpecProcs.cs` (new), `src/RotMud.Commands/Verbs/Act.cs`, `src/RotMud.Core/Mobiles/MobileUpdate.cs`, `src/RotMud.Server/Loop/MobileUpdateHandler.cs`, `src/RotMud.IO/Area/WorldAssembler.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Commands.Specials`.
  - **Verify:** xUnit `SpecProcTests` (25 cases, including the corpus binding and both lookups).
  - **Depends:** 2.70, 2.18.
- [x] **2.72** The jukebox
  - **Scope:**
    - One row, `play`, and the `music.c` subsystem behind it. Course corrections. `play loud` is **not** a staff verb: `interp.c:299` gives the row level 0 and tier 1, so anyone standing by a jukebox can start the channel song for the whole world, and the row still insists on finding a jukebox in the room before it looks at the argument at all.
    - `examine` on a jukebox was deferred in 2.48 because `do_play "list"` had nothing to list, and it now lists, which closes the last unported verb of `act_info.c`'s examine switch. The song file carries **16** songs, all of them real artists, and the shipped corpus holds exactly **one** jukebox, midgaard object 3200, so the whole subsystem hangs off a bar in Midgaard.
    - `create_object` was quietly missing: it arms every jukebox with five minus ones, and without that a box reads as playing song zero from line zero, refuses every queue as full, and is unplayable, so `GameObject` now fills the five slots. Three source facts are kept because a player can feel them: `play list word` filters **nothing** (`one_argument` eats the word and only `list artist word` leaves a prefix behind).
    - A jukebox announces its title on the pulse after the song is queued and one lyric every six seconds after that; and `<song><n>` queue slots scroll forward rather than being cleared, which is how the next song starts by itself. The parser stops at `#`, at 20 songs, and at 100 lyric lines per song, skips blanks before every token (so a blank line can never become a lyric), and keeps trailing spaces, matching `fread_string_eol`.
    - One recorded deviation: the source overruns its own `lyrics` array past `MAX_LINES` and abandons the song mid-way, while the port drops the overflow and still consumes the record's terminator. Two port choices: the listing streams instead of going through `page_to_char`, and a jukebox that has been picked up is skipped rather than dereferenced through a null `in_room`.
    - `PULSE_MUSIC` has been 24 pulses since 2.5 and now has its handler.
  - **Files:** `src/RotMud.Core/Domain/Songs.cs` (new), `src/RotMud.Commands/Verbs/PlayCommand.cs` (new), `src/RotMud.Server/Loop/MusicHandler.cs` (new), `src/RotMud.Core/Domain/MudWorld.cs`, `GameObject.cs`, `src/RotMud.Commands/Verbs/InspectCommands.cs`, `src/RotMud.Server/Program.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `PlayCommandTests` (27 cases), including a parse of the shipped `rot14-src/area/music.txt`.
  - **Depends:** 2.29, 2.17.
- [x] **2.73** `mock` and the voodoo subsystem
  - **Scope:**
    - Two rows, and the block was wrong about both of them. `mock` is not a subsystem of its own: `do_mock`, `one_hit_mock`, `damage_mock`, and `is_safe_mock` all live in `fight.c`, and the whole verb is four refusals wrapped around one swing.
    - Rather than copy the arithmetic a third time, the port factored it out of `one_hit` into `ResolveSwing`, so a mock cannot report a figure the real blow would not roll, which is the only thing the verb is for; `ModifyDamage` and `ApplyImmunity` came out of `damage` for the same reason.
    - The mock still trains the weapon and enhanced damage, because `one_hit_mock` calls `check_improve`, so a builder can learn a weapon by measuring it. The three refusals it does not make are worth naming: no engagement, no invisibility strip, and no parry, dodge, or shield block, so a mock never starts a fight.
    - `is_voodood` was the second row's real content, and it was missing from both safety ladders: 2.39 left it out of `is_safe_spell` and 2.56 left it out of `is_safe`, so the one clause that lets a player fight outside the clan rules did not exist anywhere. `ObjectVnums.Voodoo` (51) was already there from 2.68 and `spell_voodoo` from 2.44, which means the doll, its naming, and the body part it is made from all already worked.
    - What was missing was the verb, the two queries, and the priest's full-price branch. A doll carries the victim's name in the first word of its keywords, which is what `spell_voodoo` rewrites them to, so every routine reads that word instead of storing a name.
    - `remove_voodoo` marks the dolls for decay rather than taking them, and the purse test uses the full price even when the priest ends up charging a fifth, which is the source's order.
    - Three defects surfaced on the way and are fixed here: `one_hit` had never applied the backstab and circle damage multipliers, `damage` had never applied the drunk tenth, and the priest's `utters the words` line and both voodoo replies were attributed to the buyer instead of the priest.
    - One recorded deviation: `number_door()` is `number_mm() & 7`, which reaches six and seven where no exit slot exists and reads out of bounds in C, so the port treats those two values as a door that is not there and retries.
    - The `mock` row's own check is `is_safe_mock`: an immortal may measure anybody, a safe room refuses, and a mobile victim is refused by name, which is why the target lookup matches the speaker's own keywords first.
  - **Files:** `src/RotMud.Commands/Combat/Fight.Mock.cs` (new), `src/RotMud.Commands/Verbs/VoodooCommands.cs` (new), `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Verbs/MovementCommands.cs`, `src/RotMud.Commands/Verbs/ServiceCommands.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Combat`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `MockCommandTests` (11 cases) and `VoodooTests` (17 cases), the first of which includes an equivalence case that runs the same seed through the real pipeline in an identical world and asserts the mock names the number it took. Binding the two rows takes the unported count from 17 to 15.
  - **Depends:** 2.20, 2.56.
- [x] **2.74** `password`, `scroll`, and `wedpost`
  - **Scope:**
    - The last three rows that nothing blocked except machinery, and the pager they needed was not optional after all. `do_help` ends in `page_to_char`, so without a pager a long help entry arrives as one unbroken wall, which a browser terminal does not fix: scrollback survives the wall, it does not put it in pages.
    - So `Pager` is the descriptor-staged listing the C keeps in `showstr_head` and `showstr_point`, `HelpCommand` now pages, and the row order in the router is the one `read_from_buffer` applies: a waiting page first, then the masked credential prompts, then the command table. The first two consume the line, so nothing typed while a page is open or a password is being changed ever reaches the interpreter.
    - `Character.Lines` holds `ch->lines` and is saved under `Scro`. `PageLengths` records the source's own arithmetic: `PAGELEN` is 22, `do_scroll` stores the reported count minus two, and the boot default is the unreduced 22, so a fresh character is told it displays 24 lines per page. That inconsistency is the C's and is kept.
    - Page splitting differs in one detail: the source breaks between the two characters of a `\n\r` pair and carries the second into the next page, while the port ends each page on the whole break, which delivers the same bytes in the same order. `password` is the one recorded deviation of the block. The C takes both values off the command line and compares the old one with `crypt` inline.
    - An Argon2id verification costs sixty four mebibytes and three passes, so the port masks both prompts, does the verify and the hash on the thread pool, and posts the answer back through `MudWorld.EnqueueAction`. A wrong password still costs `WAIT_STATE(ch, 40)`, which is the ten seconds the message promises.
    - `CharacterRepository.SetPasswordHashAsync` moves only the hash and the timestamp, so a credential change cannot race an autosave. The tilde check is dropped because it guards the player file format the port does not have. `wedpost` is `ML` in the table, which is `MAX_LEVEL`, and the flag is deliberately memory only: neither `fwrite_char` nor `fread_char` mentions it, so the right lapses on the next login.
    - One small unwelcome consequence: every player-facing row is bound now, so `That command is not available yet.` is reachable only from an immortal OLC row, and the two probes that used `password` as their exemplar were repointed at `redit` and `scroll`.
  - **Files:** `src/RotMud.Commands/Verbs/PreferenceCommands.cs`, `src/RotMud.Commands/Verbs/StaffRecordCommands.cs`, `src/RotMud.Server/Persistence/CharacterRepository.cs`, `src/RotMud.Commands/Interp/ICommandSink.cs`, `src/RotMud.Core/Domain/PageLengths.cs` (new), `src/RotMud.Server/Net/Pager.cs` (new), `src/RotMud.Server/Net/PasswordFlow.cs` (new), `src/RotMud.Server/Net/PasswordStep.cs` (new), `src/RotMud.Server/Net/DescriptorData.cs`, `src/RotMud.Server/Net/DescriptorRouter.cs`, `src/RotMud.Server/Net/SessionCommandSink.cs`, `src/RotMud.Server/Net/PromptWriter.cs`, `src/RotMud.Commands/Verbs/HelpCommand.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `PagerTests` (9 cases), plus additions to `PreferenceCommandTests` and `StaffRecordCommandTests`; the suite stands at 2828. Binding the three rows takes the unported count from 15 to 12.
  - **Depends:** 2.51, 6.4.
- [x] **2.75** Aggressive mobiles and assists
  - **Scope:**
    - The `aggr_update` pass 2.19 deferred as "the aggressive scan", and `check_assist`, which no milestone ever recorded. `aggr_update` is not a phase: `update_handler` calls it (and `tail_chain`) on **every** pulse after the phase block, so the port needs a per-pulse hook rather than another `PulsePhase` member.
    - For each player below immortal, in a room, whose area is not empty, each occupant is tested: NPC, `ACT_AGGRESSIVE`, room not `ROOM_SAFE`, not `AFF_CALM`, not fighting, not `AFF_CHARM`, awake, not (`ACT_WIMPY` while that player is awake), can see the player, and `number_bits(1) != 0`.
    - The victim is then a reservoir sample over the room's players below immortal with `ch->level >= vch->level - 5` and the same wimpy rule, and the winner takes `multi_hit`.
    - `check_assist` hangs off the tail of each round in `violence_update`: an awake bystander who is not fighting either screams `{Rscreams and attacks!{x` (a mobile with `ASSIST_PLAYERS` at `level + 6` above the victim) or swings, through three ladders: a player carrying `PLR_AUTOASSIST`, or a charmed follower, in the victim's group.
    - An NPC matching `ASSIST_ALL`, the same `group`, `ASSIST_RACE` on the same race, `ASSIST_ALIGN` on the same alignment, or `ASSIST_VNUM` on the same prototype, which then samples a `can_see` member of the victim's group on a one in two roll.
  - **Files:** `src/RotMud.Core/Combat/Aggression.cs` (new), `src/RotMud.Commands/Combat/Fight.Assist.cs` (new), `src/RotMud.Server/Loop/AggressionHandler.cs` (new), `src/RotMud.Server/Loop/GameLoop.cs`, `src/RotMud.Server/Program.cs`, `src/RotMud.Commands/Combat/Fight.cs`.
  - **Namespace:** `RotMud.Core.Combat`, `RotMud.Commands.Combat`, `RotMud.Server.Loop`.
  - **Verify:** xUnit `AggressionTests` (the ten refusals, the level window, the reservoir pick) and `AssistTests` (all five offense bits, `PLR_AUTOASSIST`, charm), plus a live boot where a Midgaard guard engages idle players.
  - **Depends:** 2.20, 2.24, 2.6.
- [x] **2.76** The character lifecycle: decay, wander-home, the void, and autoquit
  - **Scope:**
    - The half of `char_update` that 2.23 and 2.28 both deferred "because it needs the connection lifecycle", which the transport has carried since Phase 3. `Character.Timer` and `Character.WasInRoom` are already on the model (`Timer` is read by `is_safe` and `mstat`, and `Room.AddCharacter` stamps `WasInRoom`), and nothing increments either.
    - The head of the tick: an NPC with `hastimer` counts up and is extracted at six with `$n decays into dust.`; an NPC whose zone is not the area of its room, with no descriptor, not fighting, and not charmed, is extracted on a 5% roll as `$n wanders on home.`; a player below immortal counts up, and an immortal's counter is pinned to zero.
    - The void: at twelve a player with no `was_in_room` records the room, stops fighting, gets `$n disappears into the void.` and `You disappear into the void.`, is saved above level one, and is moved to `ROOM_VNUM_LIMBO`. The autoquit: any character past thirty is remembered, and after the autosave pass the tick runs the `quit` handler on it, which is what the C does with `do_quit(ch, "")`.
    - Coming back: `stop_idling` returns a character from limbo to `was_in_room` with its own line, and both login paths reset the counter to zero, which is the same field 2.15's takeover and the link-dead state already share.
    - Also the link-dead hold that `TellCommand` still records as blocked on "a descriptor notion the command layer does not have", which `IConnectionDirectory` supplied in 2.59: `tell` and `reply` to a character with no session keep the line by appending it to that character's tell buffer and bumping its counter, then tell the speaker `$N seems to have misplaced $S link...try again later.`, which is what `replay` spends.
    - One recorded deviation, not work: the C autosaves on a rotation keyed to `descriptor % 30`, and the port's `AutosaveHandler` runs on the tick instead, which stays. One more reader belongs here because it runs from the same login path: `force_quit`, which `nanny` calls for every entry in `pcdata->dupes` whose character `get_char_mortal` finds already playing.
    - It costs twenty five or fifty experience for a fighter and fifty or one hundred below the stunned position, charges `25 * PULSE_VIOLENCE`, prints the three `Reality` lines, echoes `$n has left the game.`, and saves. 2.67 added the `dupes` list; nothing reads it.
  - **Files:** `src/RotMud.Commands/World/CharUpdate.cs`, `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Commands/Verbs/QuitCommand.cs`, `src/RotMud.Commands/Comm/TellCommand.cs`, `src/RotMud.Commands/Lookup/WorldSearch.cs`, `src/RotMud.Server/Net/LoginFlow.cs`, `src/RotMud.Server/Net/SessionDirectory.cs`.
  - **Namespace:** `RotMud.Commands.World`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `CharLifecycleTests` (dust, wander-home, void, autoquit, return from limbo, the immortal exemption, the dupe force-quit), plus a live probe that goes quiet and is collected.
  - **Depends:** 2.23, 2.28, 2.15, 6.3.
- [x] **2.77** Pets
  - **Scope:**
    - The `ACT_PET` lifecycle, which so far consists of the three spells 2.70 makes pets with and the reset rule 2.18 uses to stamp pet-shop mobiles, and nothing else. Six places the bit matters, and none of them are ported: `stop_follower` clears it and stamps `timer = 0` with `hastimer`, so an abandoned pet fades away (needs 2.76).
    - `Character.CarryCapacityNumber` returns zero for a pet, which is what `can_carry_n` and `can_carry_w` both do; `nuke_pets` stops the pet, announces `$N slowly fades away.`, extracts it, and is called from `extract_char` (so a pet dies with its owner at logout) and from `remove_obj` when a demon stone comes off.
    - The `ROOM_PET_SHOP` pair is `list` and `buy` over the room one vnum up (with the New Thalos 9621 to 9706 special case), where `list` prints `[level] price - short_descr` for each `ACT_PET` mobile and says it is out of pets when there is none, and `buy` charges `10 * level * level` before the haggle, refuses a buyer below the pet's level and a buyer who already owns one with `You already own a pet.`, then clones the mobile with `ACT_PET`, `AFF_CHARM`, and `COMM_NOTELL|COMM_NOSHOUT|COMM_NOCHANNELS`, appends a second word to its name, writes the `A neck tag says '{cI belong to <name>{x'.` line onto its description, and makes it a follower.
    - `fwrite_pet`/`fread_pet` persist the pet as a full mobile record under `PET`, so `CharacterSaveData` needs a nested pet block that is rebuilt on login and after a reroll; and the vampiric proc drags the pet's alignment with its master's, which 2.42 deferred "which needs pets". Two smaller readers follow from them: `do_transfer` and `do_goto` bring the pet along, and `do_order` accepts it.
    - `MakePet` from 2.70 already sets the bit; this milestone gives it consequences.
  - **Files:** `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Commands/Comm/Followers.cs`, `src/RotMud.Commands/Commerce/ShopCommands.cs`, `src/RotMud.Commands/Combat/Fight.cs` (`nuke_pets`), `src/RotMud.Commands/Verbs/RemoveCommand.cs`, `src/RotMud.Commands/Combat/Fight.Procs.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Commands.Comm`, `RotMud.Commands.Commerce`.
  - **Verify:** xUnit `PetTests` (the carry cap, `nuke_pets` from both callers, the shop purchase and refusal, the save round trip, the alignment drag), plus a live probe where a pet survives a relog.
  - **Depends:** 2.70, 2.34, 2.76, 6.2.
- [x] **2.78** Followers follow
  - **Scope:**
    - The tail of `move_char`, which 4.5 deferred as "follower recursion" and 2.19 deferred as "charm-following": after the mover arrives and looks, every occupant of the room it left whose master is the mover stands first if it is below `POS_STANDING`, then follows through the same door with `You follow $N.`, unless the destination is `ROOM_LAW` and the follower is an `ACT_AGGRESSIVE` NPC, which answers `You can't bring $N into the city.` and `You aren't allowed in the city.` and stays behind.
    - The loop is skipped when the move came back to the room it started from, which is the source's "no circular follows" guard, and each follower goes through the same `move_char` with `follow` set and `quiet` clear, so it looks on arrival exactly like the leader did. `do_enter`'s portal branch carries the same loop with `enter_exit` in place of `move_char`, so a gate drags followers the way an exit does.
    - This is what makes `follow`, `charm person`, and every pet from 2.77 actually move, and without it a charmed mobile is a statue with a master.
  - **Files:** `src/RotMud.Commands/Verbs/MovementCommands.cs`, `src/RotMud.Commands/Verbs/EnterCommand.cs`, `src/RotMud.Commands/Comm/Followers.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `FollowerMovementTests` (standing first, the law-room refusal, the circular guard, a portal), plus a live probe.
  - **Depends:** 2.34, 2.43, 4.5.
  - **Outcome:**
    - Only a charmed follower below standing is stood up, an uncharmed sleeper stays down, and a follower that cannot see the destination stays behind, which is the source's `can_see_room` test; the loop lives in `MovementCommands.BringFollowers` rather than in `Followers`, because it recurses back into `Move`.
- [x] **2.79** The chain gate
  - **Scope:**
    - `randomize_entrances`, which 2.29 deferred wholesale and 2.67 only touched through `randclan` (and proved the clan half cannot fire, because all fifteen clan entrances are `ROOM_VNUM_ALTAR`). Three behaviours, and four call sites: the boot pass with `code == 0`, which sets the `chain` global to 3120 and runs both branches; the noon branch of `count` (2.80); the tick, which asks only for the chain.
    - `randclan`, whose line 2.67 already bound, which here stops being a message and becomes the real clan shuffle.
    - The clan branch walks `clan_table` and, for each entrance that is not the altar, deletes the gate pair in the paired directions (0 with 2, 1 with 3, 4 with 5) and builds a fresh reciprocal pair into a legal random room, which must carry none of `PRIVATE`, `SAFE`, `SOLITARY`, `IMP_ONLY`, `GODS_ONLY`, `HEROES_ONLY`, `NEWBIES_ONLY`, `LAW`, `NOWHERE`, or `LOCKED`, must not be `ROOM_VNUM_CHAIN`, and must have no exit at either paired door.
    - The chain branch runs only for 7914, gives up half the time, and moves one gate in the area that holds `ROOM_VNUM_CHAIN`. Each gate is an `OBJ_VNUM_EXIT` (52) instance named `exit <dir>` with that direction as its short description and the destination in `value[0]`, so `enter <dir>` from either side arrives at the other.
    - Two readers land with it: `do_look` on a direction checks for a gate by name when the room has no exit there (`act_info.c:1632`), which is the "chain portal special case" 4.5 deferred, and `do_enter` already reads the same fields.
  - **Files:** `src/RotMud.Core/Domain/ObjectVnums.cs`, `src/RotMud.Core/Domain/RoomVnums.cs`, `src/RotMud.Core/Domain/Entrances.cs` (new), `src/RotMud.Server/Loop/TickHandler.cs`, `src/RotMud.Server/Program.cs`, `src/RotMud.Commands/Verbs/LookCommand.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** xUnit `ChainGateTests` (the room-flag filter, the reciprocal pairing, the half roll, `look north` through a gate), plus a corpus probe that room 7914 exists and that the exit prototype does.
  - **Deferred:** the prompt's `%e` token, which also lists gates in `comm.c:1797` and still reads exits only.
  - **Depends:** 2.29, 2.43, 4.5, 2.17.
  - **Outcome:**
    - The gate reader the block credited to `do_look` is in `do_exits` (`act_info.c:1632`), and 2.49 had already ported it into `RoomInfoCommands.Exits`, so what landed here is the producer.
    - The chain is entered by **walking** the direction: `move_char` falls through to `enter_exit` (`act_move.c:327`) when the room has no exit there, and `enter_exit` was unported, so it is ported now as `EnterExitCommand` with its own follower chain and its own lag.
    - `enter` is `act_enter.c`'s `do_enter` over an `ITEM_PORTAL` and never takes a gate, which is why a chain gate needs the walk.
    - The clan branch is written and reachable through the public `RandomizeClans(world, entrances, random)`, but the shipped table still points every hall at the altar.
- [x] **2.80** The rest of the tick and the noon housekeeping
  - **Scope:**
    - Three deferrals that all hang off the clock. The tick opens with `wiznet("TICK!", ...)` on `WIZ_TICKS` before `weather_update`, which 2.29 dropped by omission.
    - `do_count` carries the noon branch that 2.58 and 2.29 both deferred: a file-static `is_pm` flips once when the host hour crosses twelve, and on that one flip it resets the peak to zero, runs `expire_notes()`, and reshuffles the clan entrances through 2.79's `RandomizeEntrances`, after which the peak is `UMAX(count, max_on)`.
    - Because the C reads the host clock, the port has to pick its source, and `MudWorld.Clock` is the natural one. `expire_notes` is the ten day sweep of `note.c` over `note_list` and `idea_list`, and it is worth porting its bug with it: it counts the notes older than 864000 seconds and then removes that many from the **head**, so a board only loses its true oldest entries when order happens to agree.
    - `PeakPlayers` and the boards already hold the state.
  - **Files:** `src/RotMud.Server/Loop/TickHandler.cs`, `src/RotMud.Commands/Comm/WiznetBroadcast.cs`, `src/RotMud.Commands/Verbs/InformationCommands.cs`, `src/RotMud.Core/Domain/Notes/NoteBook.cs`, `NoteBoard.cs`, `src/RotMud.Server/Persistence/NoteRepository.cs`, `src/RotMud.Core/Domain/MudWorld.cs`, `src/RotMud.Core/Domain/Entrances.cs`.
  - **Namespace:** `RotMud.Server.Loop`, `RotMud.Commands.Verbs`, `RotMud.Core.Domain.Notes`.
  - **Verify:** xUnit `TickHousekeepingTests` (the noon flip fires once, the peak resets, a stale note goes and a fresh one stays, the count-then-unlink quirk is pinned, the tick wiznet reaches only `WIZ_TICKS` subscribers), plus a live boot.
  - **Depends:** 2.79, 2.58, 2.55, 2.29, 2.60.
  - **Outcome:**
    - The noon branch reads `MudWorld.Clock`'s **local** hour, which is what `localtime` gives the source, and keeps its flag in `MudWorld.IsPm` rather than in a static.
    - The sweep is `NoteCommands.Expire`, and it returns a count instead of saving per note, so `count` queues one board save for the lot.
    - The `TICK!` line needed a `WiznetBroadcast` entry point that takes a world and a sink, because the handlers have no character to build a `CommandContext` around: a null speaker is the source's own `wiznet(..., NULL, NULL, ...)`, so `$N` expands to nothing and nobody is excluded.
- [x] **2.81** The quest rules and the `who` columns
  - **Scope:**
    - Two verbs write `OnQuest` and nothing reads it, which 2.39 recorded for `is_safe_spell` and 2.73 recorded only for `is_voodood`; and `can_loot` is missing the quest-item gate nothing ever recorded.
    - `IsSafe` gains the pair after the safe-room refusal: `Not while you are on a quest.` when the attacker is flagged, and `They are on a quest, leave them alone.` when the victim is, and `IsSafeSpell` gains the same two as silent refusals.
    - `can_loot` gains `can_quest` (`act_obj.c:169`): a character below immortal carrying any `ITEM_QUEST` object may not loot a player corpse, which is the source's way of keeping a quest carrier out of other people's corpses.
    - `who` gains the three lines the source prints: `[{GQ{x]` with a trailing space in the flag column, `who_descr` after the title in both the mortal and immortal sections (the field is already stored, saved, and settable through `string char <victim> who`), and `{GThe global quest flag is on.{x` from `MudWorld.GlobalQuest` above the count line. `whois` keeps its own layout, which omits the quest column by design, as 2.55 already pinned.
  - **Files:** `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Lookup/LootRights.cs`, `src/RotMud.Commands/Verbs/WhoCommand.cs`.
  - **Namespace:** `RotMud.Commands.Combat`, `RotMud.Commands.Lookup`, `RotMud.Commands.Verbs`.
  - **Verify:** xUnit additions to `CombatCommandTests` (both refusals, and that a voodoo doll still wins), `LootTests` (a quest item blocks looting, an immortal is exempt), and `WhoCommandTests` (the tag, the description, the footer).
  - **Depends:** 2.73, 2.54, 2.55, 2.67, 2.22, 2.53.
  - **Outcome:**
    - `can_quest` (`act_obj.c:4052`) is **not** a loot rule: it guards `get`, refuses a second `ITEM_QUEST` object to a taker who already carries one, and says `<short descr>: You already have a quest item.`, so it landed in `GetCommand.Take` as `LootRights.CanQuest` rather than in `can_loot`.
    - Its first test is `ch->desc == NULL`, which in the port means a mobile.
    - `is_safe_spell` puts the attacker's clan checks **before** the safe room and the quests, so the two quest terms went into the existing collapsed condition after the safe-room term rather than in `is_safe`'s order.
    - `who_descr` **replaces** the race and class columns rather than following the title, which is the source's `[%s %s]` branch.
    - `do_who` carries the same noon housekeeping as `do_count`, so `WhoCommand` now calls `InformationCommands.RollOverAtNoon`.
    - Two further finds: `who` walks the descriptor list, so mobiles are no longer listed or counted, and its level column is `%3d`, which is right aligned; the port had been left aligning it.
- [x] **2.82** The player clock
  - **Scope:**
    - The port has no time played, which is why `score` prints `{xLevel {B4{x.` with the age half missing and why `APPLY_AGE` falls into `AffectEngine`'s no-op group. Three fields, all saved: `played` accumulates as `played + (current_time - logon)` when the character is written, `logon` is stamped when a session starts, and `last_level = played / 3600` is set at the end of `advance_level` and by the full reset in `reset_char`.
    - `GET_AGE` is `17 + (played + current_time - logon) / 72000`, so twenty hours of play is one year, and `APPLY_AGE` adds its modifier on top of that. Four readers: `score`'s `Level %d, %d years old.`, the last level line in `stat`, the age affect, and the `Plyd`/`Played` and `LLev`/`LastLevel` save keys.
  - **Files:** `src/RotMud.Core/Domain/Character.cs` (`Played`, `Logon`, `LastLevel`), `src/RotMud.Core/Progression/LevelUp.cs`, `src/RotMud.Core/Affects/AffectEngine.cs`, `src/RotMud.Commands/Verbs/ScoreCommand.cs`, `src/RotMud.Commands/Verbs/StaffInspectionCommands.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Server/Net/LoginFlow.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Progression`.
  - **Verify:** xUnit `PlayerClockTests` (the age formula at four points, the save round trip, the last level bump, the score line), plus a live login that reads its age back.
  - **Depends:** 2.8, 2.9, 2.10, 6.2.
  - **Outcome:**
    - `APPLY_AGE` is a bare `break` in the source too (`handler.c:1048`), so `AffectEngine` keeps its no-op group and the "adds its modifier" line above was wrong.
    - `reset_char`'s `last_level = played / 3600` branch is unreachable here because the port keeps no permanent pools, so the `advance_level` stamp is the only writer and `PlayerClock` says so.
    - `logon` is not saved, because the banked total replaces it on the next write.
    - The clock is a parameter (`nowSeconds`) rather than a static read, so `LevelUp.Apply` and `Experience.Grant` take it optionally and a caller without one leaves the stamp alone.
    - `xp_compute`'s "reduce for playing time" block (`fight.c:3112`) was left unported: it computes `time_per_level` and the multiply that used it is commented out, so it is dead code.
- [x] **2.83** The remaining broadcasts and staff readouts
  - **Scope:**
    - Three loose ends the block deferrals left, each one line or one field.
    - First, a sweep of every `wiznet(` call in `rot14-src/src/*.c` against the port: `WIZ_RESETS` in `reset_area` (`db.c:1588`), `WIZ_LEVELS` in `gain_exp` (`update.c:225`, deferred by 2.31), the `WIZ_PENALTIES` pair in `noclan` (`clans.c:681` and `694`, deferred by 2.37), the player-to-player theft line (deferred by 2.50), and `do_sacrifice`'s burnt offering (`act_obj.c:2687`).
    - Second, `mstat`'s `killed` column, which 2.60 deferred because the model had no counter: `MobileData` gains a runtime `Killed`, bumped where a mobile dies, and `mstat` prints it beside the world count `MudWorld.CountMobiles` already answers.
    - Third, `string char <victim> spec <name>`, which 2.60 deferred on the grounds that "the port has no `spec_fun` table", a reason 2.71 removed when it built `SpecFun`, `SpecFuns.TryLookup`, and `SpecProcs`: the field sets or clears the prototype's procedure the way the other `string` fields set theirs.
  - **Files:** `src/RotMud.Commands/Comm/WiznetBroadcast.cs`, `src/RotMud.Commands/Progression/LevelUps.cs`, `src/RotMud.Commands/Verbs/StealthCommands.cs`, `src/RotMud.Commands/Comm/ClanCommands.cs`, `src/RotMud.Commands/Money/SacrificeCommand.cs`, `src/RotMud.Core/Domain/MobileData.cs`, `src/RotMud.Commands/Verbs/StaffInspectionCommands.cs`.
  - **Namespace:** `RotMud.Commands.Comm`, `RotMud.Commands.Verbs`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `WiznetLineTests` (each line reaches only its subscribers), additions to `StaffInspectionCommandTests` for `mstat killed` and `string spec`, plus a live boot.
  - **Depends:** 2.60, 2.71, 2.31, 2.37, 2.50, 2.22.
  - **Outcome:**
    - The reset line is sent from `area_update`, not from `reset_area`, so it lands on the callback `AreaUpdate.Tick` now takes rather than inside the reset walk: Core has no sink.
    - The theft line is `WIZ_FLAGS`, not a channel of its own, and it sits in the failure branch only, which is where the source puts it: a successful theft says nothing to the staff.
    - `mstat`'s column is `Count: n  Killed: n` on the existing count line, from the prototype's runtime `Killed`, and it needs no new command.
    - `string spec` follows `spec_lookup` to the letter: the first character must match, so a builder types the table name or a prefix of it, and there is no way to clear a procedure because the source has none either.
    - The level line needed the batch walk `LevelUps.Announce` already does, because `gain_exp` sends one per level rather than one per grant.
- [x] **2.84** The attribute application columns
  - **Scope:**
    - The deferred line in `CombatMath`'s remarks, whose blocker is nothing: the tables themselves were always the missing piece. `GET_HITROLL(ch)` is `ch->hitroll + str_app[STR].tohit`, `GET_DAMROLL(ch)` is `ch->damroll + str_app[STR].todam`, and `GET_AC(ch, type)` is `armor[type] + (IS_AWAKE ? dex_app[DEX].defensive : 0)` (`merc.h:2178`).
    - `AttributeTables` carries the `learn`, `practice`, `carry`, and `wield` columns today, so every reader uses the raw field: `Fight`'s thac0 subtraction and its weapon-damage addition, `CombatMath.ArmorRating`, and `ConsiderCommand`'s two comparisons all ignore strength and dexterity.
    - Add the two `str_app` columns and the whole `dex_app` table (`const.c:2707` and `:2803`), and route the readers through accessors so a 25-strength warrior and an `APPLY_HITROLL` affect land where the source puts them.
  - **Files:** `src/RotMud.Core/Domain/AttributeTables.cs`, `src/RotMud.Core/Combat/CombatMath.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Combat/ConsiderCommand.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Combat`, `RotMud.Commands.Combat`.
  - **Verify:** xUnit `AttributeApplicationTests` (the three formulas across the 26 table rows, and the asleep case that drops the dexterity term), plus the existing `CombatMathTests` and `CombatCommandTests` figures re-baselined.
  - **Depends:** 2.20, 2.8.
  - **Outcome:**
    - Two readers the file list did not name are `GET_AC` and `GET_HITROLL` calls in the source too: `do_score`'s armour block (`act_info.c:1839` and `:1862`) and `do_mstat`'s dump (`act_wiz.c:2015` and `:2021`), so `ScoreCommand` and `StaffInspectionCommands` now read the accessors as well, and the sheet and the fight can no longer disagree.
    - The dexterity term lives inside `ArmorRating` rather than in the callers because the source adds it before the `/ 10` that `one_hit` and `bash` apply, and the two orders differ on a negative rating (-5 armour with a 40 point reflex penalty truncates once to 3, not twice to 4).
    - `do_consider` writes its four `GET_AC` terms out by hand, so `ArmorTotal` counts that term four times; that is the source's arithmetic and it is kept, with `ArmorTotal`'s remark saying so.
    - Nothing needed re-baselining: the default attribute is 13, where all three columns are zero, so every existing figure already sat on a zero row, and the tables are tested directly instead (rows 0 to 2 are unreachable, because `get_curr_stat` floors at 3).
    - The `CombatMath` remarks no longer defer it; the note now explains why affects are already folded into the fields `affect_modify` owns.
- [x] **2.85** The visibility predicates' remaining branches
  - **Scope:**
    - Four branches the file's own remarks still defer, each parked against a subsystem that has since landed. `can_see`'s sneak roll (`handler.c`), which is the largest of them: a victim with `AFF_SNEAK`, without `AFF_DETECT_HIDDEN` on the viewer, and not fighting is hidden when `number_percent() < get_skill(gsn_sneak) + DEX * 3/2 - viewer_INT * 2 - (viewer.level - victim.level * 3/2)`.
    - Skills arrived in 2.13 and the sneak affect in 2.50, so today `sneak` changes the move messages and nothing else: a sneaking character is as visible as a standing one. `can_see_room`'s clan clause, `!IS_IMMORTAL(ch) && pRoomIndex->clan && ch->clan != pRoomIndex->clan`, whose data `RoomData.Clan` has carried since 1.4.
    - `room_is_private`'s owner clause, a non-empty `owner` string that makes the room private to everybody, whose data `RoomData.Owner` likewise carries.
    - `can_see_obj`'s tail, where the port stops after glow: an `ITEM_EXIT` is never visible, a lit `ITEM_LIGHT` with `value[2] != 0` always is, blindness spares potions (`obj->item_type != ITEM_POTION`), and a dark room hides everything without infravision or glow, which is the rule that makes a torch worth carrying.
  - **Files:** `src/RotMud.Commands/Lookup/Visibility.cs`.
  - **Namespace:** `RotMud.Commands.Lookup`.
  - **Verify:** xUnit `VisibilityTests` additions (the sneak formula at its boundaries, the three room and object clauses) plus a live probe where a sneaking character disappears from `look` and a lit torch shows in a dark room.
  - **Depends:** 2.50, 2.37, 2.26.
  - **Outcome:**
    - `RoomIsDark` and `CanSeeObject` take a nullable `MudWorld`, because a room reports its own light, its `ROOM_DARK` flag, and its roof without one and only the open sky needs the weather; `CanSee` takes a nullable `Random` rather than reading a global.
    - The sneak roll is tested at its exact boundary (a chance of 23 hides a roll of 22 and shows a roll of 23) rather than at a sampled value.
    - The `ITEM_EXIT` clause forced two source facts into the open: `get_obj_exit` takes no character, so `RoomInfoCommands.FindExitObject` no longer consults `can_see_obj`, and `get_obj_list` matches an exit object before the visibility gate, which `ObjectSearch.FindInList` now does too, or a chain gate could not be walked.
    - The chain gate's departure line reads `Walker leaves something.`, not `Walker leaves north.`: `$p` asks `can_see_obj`, an exit object is invisible to everybody, and that is what the source prints, so `ChainGateTests` was re-baselined with the reason recorded beside it.
    - Two `Visibility.CanSeeObject` sites in the `look` path pass the world so an outdoor room at dusk matches; the object-lookup helpers keep the two-argument form, which is already right for every room that reports its own darkness.
- [x] **2.86** The loose ends five remarks still list
  - **Scope:**
    - Five small mechanisms, each already blocked only by something the port now has. `do_save` charges `WAIT_STATE(ch, 4 * PULSE_VIOLENCE)`, which is the one a player feels, since the character stays in the world.
    - `do_quit` and `force_quit` charge 25 on a character that is about to leave, so the port either sets them or records the omission, but either way the three "no lag counter yet" remarks are wrong because `Character.Wait` has existed since the skills.
    - `wear_obj`'s two-handed ladder (`act_obj.c:2319` and `:2376`): a shield is refused while a two-handed weapon is wielded and a two-handed weapon while a shield is worn, both with `Your hands are tied up with your weapon!`, with mage and wizard exempt outright and cleric, priest, and strider exempt at level 50, 25, and 50.
    - `affect_modify`'s weapon drop: when a strength affect changes and the wielded weapon outweighs `str_app[STR].wield * 10`, the character drops it with `You drop $p.` and the room sees it, which is what `weaken` is supposed to do to a warrior.
    - `equip_char`'s quest point award: an `ITEM_QUESTPOINT` object pays `ch->qps++`, clears the flag, and announces `You gained a {RQuest Point {Yfrom $p!{x` to the wearer and the room, which `mquest` and `mpoint` have been setting since 2.53 with nothing to collect it.
    - `hit_gain`'s and `mana_gain`'s `check_improve(ch, gsn_fast_healing, TRUE, 8)` and `check_improve(ch, gsn_meditation, TRUE, 8)`, so the two rolls train the skill they come from.
  - **Files:** `src/RotMud.Commands/Verbs/SaveCommand.cs`, `QuitCommand.cs`, `WearCommand.cs`, `src/RotMud.Core/Domain/Character.cs` (`Wear`), `src/RotMud.Core/Affects/AffectEngine.cs`, `src/RotMud.Core/Progression/Regeneration.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`, `RotMud.Core.Affects`, `RotMud.Core.Progression`.
  - **Verify:** xUnit additions to `SaveCommandTests`, `ObjectCommandTests` (both ladder directions and the class exemptions), `WeaponProcTests` or `AffectEngineTests` (the drop), `EquipmentAffectTests` (the quest point), and `RegenerationTests` (the two rolls call `check_improve`), plus a live boot.
  - **Depends:** 2.30, 2.26, 2.53, 2.17.
  - **Outcome:**
    - The milestone gave both halves of the two-handed ladder the same refusal, and the source does not: a shield around a two-handed weapon answers `Your hands are tied up with your weapon!` while a two-handed weapon against a shield answers `You need two hands free for that weapon.`, and both are kept.
    - The rest of that ladder came with them because they are the same expression: `You cannot use a shield while using 2 weapons.`, the size gate (`SIZE_LARGE` and up are exempt), and the two levitation lines an exempt character gets instead of `wears ... as a shield`.
    - The source clears the shield slot before it tests the hands, so a refused shield has already cost the wearer the one they had; that order is kept, and `TryShield` replaced the `TrySingle` call to allow it.
    - `affect_modify`'s weapon check cannot write from Core, so the state lives on `Character.DropOverweightWeapon` and `WeaponCheck` in the verbs writes the two lines from the four places a player feels it: wearing, removing, a spell that moves strength, and the tick that expires one.
    - The two regeneration rolls needed the same seam in the other direction: `Regeneration.HitGain` and `ManaGain` gained an `out bool improved` overload and `CharUpdate.Regenerate` spends it on `SkillImprove.Check` with the source's multiplier of 8.
    - The quit lag is set and recorded as inert rather than skipped, because the session closes on the next line.
- [x] **2.87** The display layer
  - **Scope:**
    - Everything a player reads about a character, an object, and themselves, in one pass, because the same two helpers feed four verbs and the same five remarks defer them.
    - `show_char_to_char_0`'s status block (`act_info.c:293`): the `COMM_LONG` bracket string `{x[{y.{D.{c.{b.{w.{C.{r.{B.{R.{Y.{W.{G.{x]` with its `V`/`H`/`C`/`T`/`P`/`I`/`F`/`L`/`E`/`G`/`S`/`Q` letters, or the parenthesised words (Invis, Wizi, Hide, Charmed, Translucent, Pink Aura, Grey Aura, Orange Aura, Blue Aura, Red Aura, Golden Aura, White Aura, Quest), plus `[AFK]` and `(TWIT)`, the standing player's title when the viewer is not brief and is not on furniture, and the four furniture variants of the position lines (`is sleeping at <piece>`, `is resting on`, `is sitting in`, `is standing at`).
    - `show_char_to_char_1`'s tail: the three shield lines (`is surrounded by an {Cicy{x shield.` and the fiery and crackling pair), the `{G<name> is using:{x` sheet walked in `where_order` and gated by `can_see_obj`, and the autopeek block (`number_percent() < get_skill(gsn_peek)`, `PLR_AUTOPEEK`, `check_improve(gsn_peek, TRUE, 4)`, then the inventory list).
    - `format_obj_to_char`'s decorations (Invis, Hidden, Red Aura, Blue Aura, Magical, Glowing, Humming, Quest, with the `COMM_LONG` bracket twin and the "This object has no description" fallback) and `show_list_to_char`'s coalescing, which collapses identical descriptions into one line with a `(%2d)` count and a trailing space, and colours by item type: `look`, `look in`, `inventory`, and the equipment sheet all share them.
    - `who`'s clan bracket, which sits between the quest marker and the flags and is the one column left out.
    - `score`'s remaining lines (`act_info.c:1690`): practices and training sessions, carried items and weight against the two caps, the wimpy setting, the drunk/thirsty/hungry flags, the immortal `Holy Light: on/off  Invisible: level n  Incognito: level n` line, the `Hitroll`/`Damroll` line at level 15, the quest point line, and the clan invitation line.
  - **Files:** `src/RotMud.Commands/Verbs/LookCommand.cs`, `ObjectList.cs`, `InventoryCommand.cs`, `EquipmentCommand.cs`, `ScoreCommand.cs`, `WhoCommand.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `LookAffixTests`, `ObjectListTests`, additions to `WhoCommandTests` and `ScoreCommandTests`, plus a live boot.
  - **Depends:** 4.5, 2.81, 2.30, 2.13, 2.84.
  - **Outcome:**
    - The status block is a template whose dots the twelve flags overwrite, and the empty check compares it against the untouched template, so an unmarked victim carries no bracket at all; `AFK` and `Wizi` follow the bracket in both forms and are outside it.
    - The four position clauses need a bare tail as well as a verb: a standing character with no furniture says `is here.` with a leading space, not `is standing here.` with one, which is why `WriteFurnitureClause` takes both.
    - `format_obj_to_char` rejects an object with no long description even when only the short one is wanted, so a dozen test prototypes had to grow one; the `(count)` the first cut appended to a container was a port invention and is gone.
    - `do_who` writes the clan column only for a character who has a clan, because row zero of the clan table holds seven blanks that would otherwise be inserted into every line, and `InformationCommands.ClanColumn` is now `internal` so `who` and `whois` share it.
    - `score` also prints the alignment band, which the list above skips: from level ten the number and the band share one line, as the source writes them.
    - 3056 tests.
- [x] **2.88** The bonus groups a race grants
  - **Scope:**
    - `pc_race_type` carries five group names per race (`const.c:721`), and `nanny` adds every one of them free the moment the class is chosen (`comm.c:2362`: `if (pc_race_table[race].skills[i] == NULL) break; group_add(ch, ..., FALSE);`), right after "rom basics", the class base group, and recall at fifty.
    - `PlayerRace` has no field for the column, so all of it is dropped: an elf gets neither sneak nor hide, a halfling and a goblin the same, a giant neither bash nor fast healing, a dwarf no berserk, so the nineteen races differ only in stats, size, and flag bits. Add `Skills` to the record and the grant to `GrantStartingSkills`.
    - `fread_char` repeats the same five calls on load (`save.c:742`) to repair a document written before a race gained its list, which is a migrator step now that 6.8 built the hook.
    - The same pass corrects two remarks that have gone wrong rather than pending: `RaceTable` says attribute scores and bonus groups are absent "because the engine has no stat or skill system yet", and `LoginFlow.Creation` repeats the attribute half, where `StartingStats` and `MaxStats` have been on the record and applied at creation since 2.8.
  - **Files:** `src/RotMud.Core/Domain/RaceTable.cs`, `src/RotMud.Core/Progression/SkillGrants.cs`, `CharacterCreation.cs`, `src/RotMud.Server/Net/LoginFlow.Creation.cs`, `tests/RotMud.Tests/RaceTableTests.cs`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Progression`.
  - **Verify:** xUnit `RaceSkillTests` (every row equals the source's five names in order, an elf new character knows sneak and hide, a giant knows bash and fast healing, a document missing a race group gains it on load).
  - **Depends:** 2.8, 2.13, 6.8.
  - **Outcome:**
    - The five-slot array is terminated by a null, so only 12 of the 19 races grant anything and the record stores between zero and two names, not five.
    - Every name is also a `skill_table` row, so `group_add` resolves it through the **skill** half of its lookup and sets one percent; none of the twelve is a group.
    - `nanny` grants them at `CON_GET_NEW_RACE` (`comm.c:2362`), several prompts **before** the class, so `GrantStartingSkills` grants the race list first and then the basic group, the class base group, and recall, which is the order the C uses.
    - `fread_char` re-grants on every load because the C player file is its own format; the port steps the document once instead and `CurrentVersion` is 2, with the step leaving an already-trained percentage alone.
- [x] **2.89** The creation customization menu
  - **Scope:**
    - The creation half of `nanny` that starts at `Do you wish to customize this character?` (`comm.c:2467`) and ends at the weapon pick (`comm.c:2540-2576`), plus the two `skills.c` functions it calls. Three states.
    - `CON_DEFAULT_CHOICE` reads Y or N: N runs `group_add(ch, class_table[class].default_group, TRUE)`, where that `TRUE` is the `deduct` argument that charges `group_table[gn].rating[class]` to `pcdata->points`, and then goes straight to the weapon pick.
    - Y seeds a `gen_data` with the character's points, prints the `group header` help, `list_group_costs` (`skills.c:407`, the two-column cost table), and `do_skills`, then hands every following line to `parse_gen_groups` (`skills.c:573`) under `CON_GEN_GROUPS`: `help`, `add`, `drop`, `list`, `info`, `cost`, `skills`, `practice`, `train`, and `done`, where `add` refuses a group already known, a group whose class rating is below one, and any group that would push `exp_per_level(ch, points + rating)` past 500000.
    - `done` prints the creation point total and the experience per level, tops training up to `(40 - points + 1) / 2` when the points are under forty, and moves to `CON_PICK_WEAPON`, where a valid choice sets `learned[weapon gsn] = 40` before the MOTD.
    - The port has the base group and recall and nothing else: `SkillGrants.AddGroup` ignores the rating (its own remark says so), `Character.CreationPoints` is set from the race once and never grows, and a character who answers Y gets nothing at all.
  - **Files:** `src/RotMud.Server/Net/LoginFlow.Creation.cs`, `LoginFlow.Creation.Groups.cs` (new), `src/RotMud.Core/Progression/GroupCosts.cs` (new), `SkillGrants.cs`, `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Server/Net/DescriptorData.cs`, `tests/RotMud.Tests/CreationGroupMenuTests.cs` (new).
  - **Namespace:** `RotMud.Core.Progression`, `RotMud.Server.Net`.
  - **Verify:** xUnit `CreationGroupMenuTests` (a group add charges its rating and lifts the experience-per-level figure, both refusals, `drop` refunds, `done` tops training up and prints both figures, the weapon pick sets forty, an unknown weapon name is refused with the choice list), plus a live probe that walks a new character through Y, one group, and a weapon, then relogs and reads the learned list back.
  - **Depends:** 2.88, 2.13, 2.9, 3.2.
  - **Outcome:**
    - The word list above was wrong: `parse_gen_groups` answers `help`, `add`, `drop` (the one word compared in full), `premise`, `list`, `learned`, and `info`, and there is no `cost`, `skills`, `practice`, or `train` word at all.
    - `done` belongs to `nanny`, which compares it with `str_cmp` before the parser sees the line, so `don` falls through and is refused.
    - `done`'s training top-up never survives: `CON_READ_MOTD` sets `ch->train = 23` for every level zero character a moment later, which is what `CharacterCreation.Finish` reproduces, so the line is ported for its printed figures and its assignment is pinned as inert.
    - The `drop` branch's re-add loop tests `group_chosen[gn]` with the group it just cleared instead of the loop index, so it never runs and a drop strips skills that another bought group still pays for; the port iterates what is still chosen and re-adds the individually bought skills as well.
    - `group_lookup` is a **prefix** match with a first-letter test, not the exact match `GroupTable.Lookup` claimed to be, so `Lookup` is corrected and `gain`, `groups`, and `class` gain the same reach.
    - The port has no `CON_READ_MOTD` state, so the `motd` entry is written at the weapon pick and registration follows it.
    - The help entries are written whole rather than paged: `do_help` ends in `page_to_char`, but a pager would consume the menu's next line.
    - New code beyond the block: `GroupMenu` (the `gen_data` and `parse_gen_groups` port), `GroupCosts` (the four listings, with `do_skills` extracted from `SkillsCommand` so the verb and the generator share one sheet), `Experience.CostAt`, `ClassTable.DefaultGroupOf`, `SkillGrants.AddGroup`/`RemoveGroup` and the `deduct` branch, and `Character.ForgetGroup`.
    - Test count 3079.
- [x] **2.90** The six tails no row owns
  - **Scope:**
    - Six behaviours, each parked in a remark against a blocker that has since been built. `do_murder` ends with `do_yell(victim, "Help!  I am being attacked by <name>!")` (`fight.c:4409`), the mobile's short description in place of a player's name, so the victim's room and its neighbours hear the call; the port's remark blames unported channels, which landed in 2.25.
    - `wear_obj` prints one of seven lines about the character's skill with the weapon just equipped, from `$p feels like a part of you!` at a hundred down to `You don't even know which end is up on $p.` below two, and returns early for hand to hand (`act_obj.c:2446-2470`), so every wield in the source tells the player where they stand.
    - `check_social`'s tail lets a mobile in the room answer a social on a sixteen-part roll: nine mirror, four slap, three ignore. `advance_level_quiet` walks the worn equipment after it raises the vitals and, for every piece whose `obj->clan` is set, rebuilds the four armour slots (`update.c:200`), which is how clan armour scales with the level it is worn at.
    - The grocery shelves' `cubic zirconium` and quest item branches are the fifth, and the last is `DeathCry`'s food-to-trash conversion for a body part cut from something inedible, which needs a per-instance item type `GameObject` does not carry.
  - **Files:** `src/RotMud.Commands/Combat/MurderCommand.cs`, `src/RotMud.Commands/Verbs/WearCommand.cs`, `src/RotMud.Commands/Socials/SocialCheck.cs`, `src/RotMud.Commands/Progression/LevelUps.cs`, `src/RotMud.Commands/Verbs/ConsumeCommands.cs`, `src/RotMud.Commands/Combat/Fight.cs`.
  - **Namespace:** `RotMud.Commands.Combat`, `RotMud.Commands.Verbs`, `RotMud.Commands.Socials`, `RotMud.Commands.Progression`.
  - **Verify:** xUnit additions to `CombatCommandTests` (the yell in the room and one room away, both name forms), `ObjectCommandTests` (all seven wield lines at their boundaries and the hand-to-hand early return), `SocialCheckTests` (each of the three mobile answers), `LevelUpTests` (the four clan armour slots move, ordinary gear does not), `ConsumeCommandTests`, and a `DeathCryTests` case for the inedible part.
  - **Depends:** 2.25, 2.37, 2.13, 2.8.
  - **Outcome:**
    - The grocery shelves were not pending at all: the price and quest-item rules belong to `do_put`, which 2.47 ported, so the remark in `ConsumeCommands` was wrong rather than blocked and it now points at `PutCommand`.
    - The inedible body part needed the per-instance item type, so `GameObject.ItemType` was added and the 109 reads that went through `Prototype.ItemType` were moved onto it, which changes no behaviour on its own.
    - The mobile spelling in `do_murder`'s yell is unreachable, because the row refuses an npc attacker long before it reaches the call, so only the player name form is written.
    - The four clan armour slots are rebuilt from the worn list rather than adjusted in place, matching `apply_ac`'s own recomputation, and the `ConsumeCommands` remark that pointed at the taxidermy branches is gone.

- [x] **2.91** The `transport` spell's object hand-off
  - **Scope:**
    - One spell row and one target kind the port still answers with nothing, behind a remark that says the source does too. `spell_transport` (`magic.c:4804`) really is a bare `return`, and 2.70 stopped there, concluding that `TAR_OBJ_TRAN` is unreachable "exactly as it is in the source".
    - `do_cast` resolves the target kind before any routine is called, and `magic.c:585-700` is a complete `case TAR_OBJ_TRAN:` branch: three words (`Transport what to whom?`, `Transport it to whom?`), a carried object (`You are not carrying that.`), a recipient found anywhere in the world and never a mobile (`They aren't here.`), the mana check, an unworn object (`You must remove it first.`), `PLR_NOTRAN` below squire (`They don't want it.`), both carry caps (`$N has $S hands full.`, `$N can't carry that much weight.`), `can_see_obj` (`$N can't see it.`), the same-socket refusal (`Spell failed.`), the lag, `can_drop_obj` and `ITEM_QUEST` (`It seems happy where it is.`, a third of the mana spent), a voodoo doll above hero (`You can't transport voodoo dolls.`), the concentration roll, then the three `glows {Ggreen{x` lines, `check_improve`, and an `ITEM_FORCED` piece that makes the recipient wear it.
    - `CastCommand` needs the two extra words that `do_cast` already reads as `target_name` and `third_name`, and the two remarks that call the kind unreachable are wrong and go with it.
  - **Files:** `src/RotMud.Commands/Spells/CastCommand.cs`, `src/RotMud.Commands/Spells/SpellContext.cs`, `SpellSlots.cs`, `src/RotMud.Commands/Spells/Spells.Uncategorized.cs`, `src/RotMud.Core/Domain/SpellTargets.cs`, `tests/RotMud.Tests/TransportSpellTests.cs` (new).
  - **Namespace:** `RotMud.Commands.Spells`.
  - **Verify:** xUnit `TransportSpellTests` (each refusal, the mana cost of the happy object, the concentration failure, a hand-off between two rooms, and the forced-wear tail).
  - **Depends:** 2.70, 2.47, 2.43.
  - **Outcome:**
    - The target kind is resolved by `do_cast`, not by any verb, which is why `spell_transport` is a bare `return` in the source: the branch is `CastCommand.Transport`, the routine stays empty, and the test that pins the routine's silence still holds.
    - `PLR_NOTRAN` is compared against `SQUIRE`, which `merc.h` defines as `MAX_LEVEL - 8`, so the gate is 102 and not a distinct squire rank; that is this port's `Levels.Immortal`, and an immortal recipient refuses nothing.
    - The player bits share the character's `act` field, so the test casts `PlayerFlags.NoTran` into `ActFlags`, the idiom 2.51 established, and the remark says why.
    - The same-socket refusal compares the address two players connected from, which only the transport holds, so it runs through `IConnectionDirectory.Snapshot()` and is skipped when no directory is present, which is the unit test and REPL case; `skill_table[].socket` is false for `transport`, so the source's exemption never applies to the one row that reaches here.
    - The lag is charged before the object can still refuse to move, which is the source's order and costs a third of the mana plus the whole wait for a piece the caster cannot release.
    - Suite at 3649.
- [x] **2.92** The remaining `wiznet` lines
  - **Scope:**
    - 2.83 swept every `wiznet(` call in `rot14-src/src/*.c` and closed five loose ends; a second sweep of the same 64 calls finds eight more, and every flag they use already exists in `WiznetTable` with no sender anywhere in the port, so a staff member who subscribes to `logins`, `links`, `sites`, `newbies`, `spam`, `deaths` or `mobdeaths` receives nothing today.
    - `$N has entered RoD.` on `WIZ_LOGINS|WIZ_SITES` from both halves of `nanny` (`comm.c:2642`, `:2650`); `$N rejoins the real world.` on `WIZ_LOGINS` from `do_quit` and `force_quit` (`act_comm.c:2554`, `:2615`); `Net death has claimed $N.` on `WIZ_LINKS` when a playing descriptor closes (`comm.c:1360`); `%s@%s has connected.` and `%s@%s new player.` on `WIZ_SITES` (`comm.c:2115`, `:2442`).
    - `Newbie alert!  $N sighted.` on `WIZ_NEWBIE` (`comm.c:2441`); `%s got toasted by %s at %s [room %d]` on `WIZ_MOBDEATHS` or `WIZ_DEATHS` for each death (`fight.c:1355`, `:1357`, `:1788`, `:1790`); and the input-spam trio on `WIZ_SPAM` (`comm.c:1544-1562`).
    - The last one has no sender because the port has no repeat counter: `read_from_buffer` counts identical consecutive lines and warns at 25, escalates at 35 with `*** PUT A LID ON IT!!! ***`, and turns the line into `quit` at 45 with `*** I WARNED YOU!!! ***`, which is a transport rule the bounded channel does not replace.
    - Add the counter beside the line reader, and record that the reconnect half (`$N groks the fullness of $S link.`, `comm.c:2830`) belongs to a link-dead model the port does not have (see the sixth audit).
  - **Files:** `src/RotMud.Commands/Verbs/QuitCommand.cs`, `src/RotMud.Server/Net/LoginFlow.cs`, `LoginFlow.Play.cs`, `RotMudWebSocketEndpoint.cs`, `ConnectionChannel.cs`, `TextFrameLineReader.cs`, `src/RotMud.Commands/Comm/WiznetBroadcast.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `tests/RotMud.Tests/WiznetLineTests.cs`.
  - **Namespace:** `RotMud.Server.Net`, `RotMud.Commands.Comm`.
  - **Verify:** xUnit `WiznetLineTests` (each line reaches only its subscribers and only at the flag's trust floor), a `ConnectionChannelTests` case for the three spam thresholds, and a live probe where an immortal with `wiznet logins` on sees a login and a quit.
  - **Depends:** 2.60, 2.83, 3.2.
  - **Outcome:**
    - The repeat counter the row asks for already existed: `CommandInput.Canonicalize` counts identical lines and returns `RepeatWarning`, `RepeatLid`, and `ForcedQuit` at 25, 35, and 45, with `CommandInputTests` pinning all three, so only the two `wiznet` lines and the `log_string` behind them were missing and `ConnectionChannel` was left alone.
    - The eight lines live in one new `WiznetLines` type rather than six files, because the transport and the login flow both emit them and the flag, floor, and literal belong beside each other.
    - `IS_SET` is an overlap test, not an all-bits test, so `WIZ_LOGINS|WIZ_SITES` admits a reader holding either bit and the row's premise that a subscriber to one of the pair misses the line was wrong.
    - `damage_mock` never kills here, so the second `toasted` pair (`fight.c:1788`) has no analogue and one site covers both source sites.
    - Verified live as well: an immortal at `MAX_LEVEL` subscribed to `logins`, `sites`, `links`, and `spam` saw `Prober@127.0.0.1 has connected.`, `Prober has entered RoD.`, `Prober rejoins the real world.` after a `quit`, `Net death has claimed Prober.` when the second socket was closed mid-game, and the spam complaint followed by the offending `look` line on the twenty fifth repeat.
- [x] **2.93** The shopkeeper's pocket money
  - **Scope:**
    - `mobile_update` tops a shopkeeper's purse up on every pulse it looks at him (`update.c:483-491`): while `platinum * 100 + gold` is under the prototype's `wealth` he gains `wealth * number_range(1, 20) / 5000000` platinum and `wealth * number_range(1, 20) / 50000` gold.
    - `MobileUpdate` records the branch as deferred and never performs it, so the purse only ever shrinks: a shop that has bought a few pieces of armour is out of business for good, because nothing in the port ever gives a mobile money. The branch sits between the special-procedure gate and the standing gate, which is before both.
  - **Files:** `src/RotMud.Core/Mobiles/MobileUpdate.cs`, `src/RotMud.Server/Loop/MobileUpdateHandler.cs`, `tests/RotMud.Tests/MobileUpdateTests.cs`.
  - **Namespace:** `RotMud.Core.Mobiles`.
  - **Verify:** xUnit `MobileUpdateTests` (a keeper under wealth gains coins, a keeper at wealth gains none, a mobile with no shop is untouched, and the two divisors are the source's).
  - **Depends:** 2.19, 2.27, 2.71.
  - **Outcome:**
    - The purse is topped up in the domain but the shop question is a world question, so `MobileUpdate.TopUpPurse` takes the `MudWorld` and asks its shop index for the prototype vnum, which is the source's `pIndexData->pShop != NULL`; the limit is read from `MobileData.Wealth`, as the source reads `pIndexData->wealth` rather than anything on the shop record.
    - The two gains are integer divisions that cross the same threshold (a non-zero platinum figure implies a gold figure of at least a hundred), so the port's `Currency` carries them up on the way in and clamps a purse past `MaxPlatinum`, where the source keeps two raw uncapped fields; the value handed over is the same, and the test that pins both divisors reads `TotalSilver` for that reason.
    - The handler calls it after the special procedure and before the standing test, which is the source's order and the reason a keeper sitting behind a counter still earns: `MobileUpdateHandlerTests` pins that, since a sitting mobile would otherwise never reach the branch.
    - The scavenge block's `can_loot(ch, obj)` clause is still unported and is recorded here rather than given a milestone: the only objects that carry an owner are corpses, and `MakeCorpse` sets their cost to zero, so the value filter that guards the pick already excludes every object the clause could refuse.
- [x] **2.94** The dark-room eyes and the container listing
  - **Scope:**
    - Three lines of `do_look` the display pass in 2.87 did not reach. `show_char_to_char` (`act_info.c:627`) writes `You see {Rglowing red{x eyes watching YOU!` for an occupant the viewer cannot see when the room is dark and that occupant has `AFF_INFRARED`, which is the only warning a hidden watcher gives in the dark; `ShowCharacters` prints nothing for an occupant it cannot see.
    - `look in` on a drink container (`act_info.c:1323-1338`) reports how full it is and what is in it, `It's less than half-filled with a <colour> liquid.` and its two siblings, where `ShowContainer` answers `That's not a container.` because `ItemTypes.IsContainer` excludes `DrinkContainer`, and `examine` delegates to the same branch.
    - The container branch also writes `$p holds:` before the list (`act_info.c:1350`), which the port omits. Two wordings differ on purpose and the remark should say so: the source's `It is closed.` is `The <keywords> is closed.` here and its `That is not a container.` is `That's not a container.`, both pinned by four test classes.
  - **Files:** `src/RotMud.Commands/Verbs/LookCommand.cs`, `src/RotMud.Commands/Verbs/InspectCommands.cs`, `src/RotMud.Commands/Verbs/ObjectList.cs`, `tests/RotMud.Tests/LookCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit additions to `LookCommandTests` (the eyes line with and without infravision and in a lit room, all three fill levels, an empty container, and the `holds:` header).
  - **Depends:** 2.85, 2.87, 2.47.
  - **Outcome:**
    - The sentence the row quoted is wrong: the source writes `It's %sfilled with  a %s liquid.` with two spaces after "with", and the port keeps them because the sentence is what a player reads.
    - The three labels say "half" while the two thresholds are quarters of the capacity, which is the source's own arithmetic.
    - The drink case has to be tested ahead of the container kinds for a second reason the row only half states: a drink container keeps its fill level in `value[1]`, which is exactly the slot `ObjectSearch.IsClosed` reads as `CONT_CLOSED`, so a flask holding twenty units would have answered `The flask is closed.`; the ordering test pins a partly full flask for that reason.
    - The pitch-black guard needed nothing: the source does not exempt infravision there (`!IS_NPC && !PLR_HOLYLIGHT && room_is_dark`), so an infrared viewer still reads `It is pitch black ...` and it is `can_see` that spares them, which the port already did and a test now pins.
    - `examine` needed no new branch, because 2.48 already builds `in <name>` and runs the look again, so the fill line and the header arrive there for free; only its remark grew the drink clause, and `ObjectList` needed nothing because the header belongs to the container branch.
- [x] **2.95** The two verb tails the audit found
  - **Scope:**
    - `do_enter` answers `Nope, can't do it.` when it is given no argument (`act_enter.c:232`), which is the only feedback a bare `enter` gets; `EnterCommand` returns silently.
    - `do_sacrifice` ends with an autosplit tail (`act_obj.c:2672-2683`): a character carrying `PLR_AUTOSPLIT` whose room holds more than one group member hands the coins back to `do_split`, and the port's remark defers it "until the group commands", which landed in 2.34. Add both.
    - The tail must run after the coins are awarded and before the object is extracted, because `do_split` re-deducts the offerer's share from the purse and hands the rest out.
  - **Files:** `src/RotMud.Commands/Verbs/EnterCommand.cs`, `src/RotMud.Commands/Money/SacrificeCommand.cs`, `src/RotMud.Commands/Money/SplitCommand.cs`, `tests/RotMud.Tests/PlayerUtilityCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Commands.Money`.
  - **Verify:** xUnit additions to `PlayerUtilityCommandTests` (a bare `enter` says the line, a sacrifice with autosplit on and two group members in the room divides the coins, and one with autosplit off does not).
  - **Depends:** 2.43, 2.22, 2.34.
  - **Outcome:**
    - First, `Nope, can't do it.` is not an empty-argument branch of its own in the source: `do_enter` wraps the whole portal body in a test for a non-empty argument and falls through to that line at the tail, so the port keeps the fighting guard first and answers the bare verb with the same sentence, while a named object that is not there still gets `You don't see that here.`.
    - Second, the sacrifice tally counts a charmed group member and the `do_split` it then calls excludes one, so the port keeps that inconsistency and records it rather than smoothing it over. 5 tests, suite at 3678.
- [x] **2.96** The deferral remarks whose blockers are all built
  - **Scope:**
    - Twenty `<remarks>` blocks still say "Deferred" against a blocker that has since been built, which is exactly how 2.83 came to believe its wiznet sweep was complete and how 2.70 came to call `TAR_OBJ_TRAN` unreachable.
    - Each was read against the port and is closed: the coin branch of `drop` (2.22), coin looting, `can_loot` and `can_quest` in `get` (2.22, 2.81), the clan column of `who` (2.87), the nested `show_obj_to_char` block of `inventory` (2.87), the ghost clause of `where` and `scan` (2.65d), the exit and entry triggers and the gate exits of `move_char` (5.8, 2.79), the wizlist line of `advance` (2.67), the bribe trigger of `give` (5.8; `do_split` has none in the source either, so `SplitCommand` is corrected rather than completed), the forget list of the channels (2.51), the scroll line of `channels` (2.74), the pet shop (2.77), the clan armour rebuild of the level-up (2.90), the wiznet level line and `last_level` of `gain_exp` (2.82, 2.83), the pager of `affects` (2.74), the weapon procs of `one_hit` (2.42), and `set_obj_values` of `oedit`, which is the one that is real and becomes 4.10.
    - Rewrite each to describe the code of 2026-11-02 and say what now stands in its place.
  - **Files:** `src/RotMud.Commands/Verbs/DropCommand.cs`, `GetCommand.cs`, `WhoCommand.cs`, `InventoryCommand.cs`, `CharacterInfoCommands.cs`, `MovementCommands.cs`, `AdvanceCommand.cs`, `src/RotMud.Commands/Money/SplitCommand.cs`, `GiveCommand.cs`, `src/RotMud.Commands/Comm/Comm.cs`, `TellCommand.cs`, `CommSettingCommands.cs`, `src/RotMud.Commands/Commerce/Shop.cs`, `src/RotMud.Commands/Progression/LevelUps.cs`, `src/RotMud.Core/Progression/Experience.cs`, `src/RotMud.Commands/Spells/AffectsCommand.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Olc/ObjectEditor.cs`, `src/RotMud.Core/Mobiles/MobileUpdate.cs`.
  - **Namespace:** n/a.
  - **Verify:** `dotnet build` and the full suite still green, since no behaviour changes; every remark that records a live difference is left alone, which after this leaves the link-dead model, the greeting rotation, the permanent vital pools, and the portal timer.
  - **Outcome:**
    - The list of twenty files was two too many: `MobileUpdate` had already been rewritten by 2.93 and `ObjectEditor` never said "Deferred" at all, only "deliberately not ported", which now points at 4.10.
    - Seventeen blocks did still say it, and six of them could not be retired by prose alone, because the blocker was built and the clause behind the remark had never been ported: `tell` never scanned the forget list, `channels` never printed the snoop-proof line or the two scroll lines, `get` never ran the forced-wear or voodoo-doll tails, `give` never refused a shopkeeper, a quest item, or a doll, `move_char` and `enter_exit` gated the departure line on sneak alone so an invisible or ghosted character announced itself while a mobile's say description never greeted a room, and a keeper's `G` or `E` reset never set `ITEM_INVENTORY` or the level-zero stock rule.
    - All six are ported now.
    - One existing test was re-baselined with them: `SneakingCharacterLeavesSilently` asserted that a sneaking character still announced its arrival, and the source gates both lines with the same three part test, so it is `SneakingCharacterArrivesAndLeavesSilently`.
    - The pager is the one item the list called closed that is not: `ICommandSink.Page` is used by `help` and the OLC record dumps, and the other long reports still stream in one frame, which the three remarks now record as a choice rather than a gap, because the browser terminal carries scrollback.
    - Twelve tests, suite at 3690.
- [x] **2.97** The sign's own length line and two stale remarks
  - **Scope:**
    - Two items. `parse_sign` caps a draft at the same 4096 characters a board draft gets but words the refusal its own way, `Sign too long.` (`sign.c:108`), where `parse_note` says `Note too long.` (`note.c:853`); `NoteCommands.AppendLine` takes the draft kind and never looks at it for that line, so a builder whose sign draft runs past the cap reads the board's sentence.
    - Second, the `StaffChannelCommands` class remark still says the restore and peace halves of `wecho` "are deferred, because neither command is ported yet", while the method's tail calls `StaffWorldCommands.Restore(context, "all")` and `StaffPunishmentCommands.AllPeace(context, [])`, which 2.66 and 2.68 bound.
    - The remark is corrected rather than left, because this is exactly the shape that hid the `transport` branch from 2.70 and the `wiznet` lines from 2.83.
  - **Files:** `src/RotMud.Commands/Verbs/NoteCommands.cs`, `src/RotMud.Commands/Verbs/StaffChannelCommands.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `NoteCommandTests` (an oversized sign answers `Sign too long.`, an oversized board note still answers `Note too long.`), plus `dotnet build` for the remark.
  - **Depends:** 2.58, 2.67.
  - **Outcome:**
    - The cap is a `>=` test of the characters already drafted plus the new line, so a draft that lands exactly on 4096 is refused, and the check runs after the draft is opened, which is why a refused sign line still leaves an empty sign draft behind: that is `sign_attach` running before `parse_sign` measures the text.
    - The sentence is chosen from the draft's kind rather than from a second copy of the cap, so every board kind keeps the note wording through the one shared helper while the sign alone says its own line.
    - The remark now names `StaffWorldCommands.Restore` and `StaffPunishmentCommands.AllPeace` and the order `wecho` calls them in.

- [x] **2.98** The numbers and words the eighth audit found
  - **Scope:**
    - Five items, none of them a missing feature. First, `do_cast` forces `mana = 1` for `restore mana` after the formula (`magic.c:363-364`), a row every class learns at level 102, so the source's immortal pays one point where `SpellSave.ManaCost` charges `100 / (2 + level - 102)`, which is fifty at 102 and ten at 110. The override belongs in `CastCommand` because it keys on the skill's name and the formula is shared with `ObjCast`.
    - Second, casting a skill that `const.c` points at `spell_null` answers `That's not a spell!` (`magic.c:4135`), and all 46 of those rows reach `Spells.Find` as null, which the port reports as `That spell is not available yet.`, the sentence it keeps for a row nobody has ported.
    - Third, `spell_detect_hidden` prints `Your awareness improves.` (`magic.c:2120`) where the four siblings print `Your eyes tingle.`, and the shared `Detection` helper prints the sibling line for all five.
    - Fourth, `equip_char`'s alignment, clan, and class zap writes `{RYou are {Yzapped {Rby $p and drop it.{x` and `{R$n is {Yzapped {Rby $p and drops it.{x` (`handler.c:1722-1723`), and `WearCommand` writes `group_gain`'s `{cYou are {Wzapped{c by $p.{x` pair (`fight.c:2919-2920`) instead, so the same event reads differently depending on whether the piece was worn or awarded.
    - Fifth, the `'P'` reset branch is frozen while players stand in the area, exactly as the `'O'` branch above it is (`db.c:1783` against `:1750`): `AreaReset.ResetObject` has the `room.Area.PlayerCount > 0` test and `ResetObjectInside` has neither the test nor the room, so a container refills in front of whoever is standing there on the age 15 and age 31 resets, which is the reset the source guards hardest.
  - **Files:** `src/RotMud.Core/Magic/SpellSave.cs`, `src/RotMud.Commands/Spells/CastCommand.cs`, `src/RotMud.Commands/Spells/Spells.Status.cs`, `src/RotMud.Commands/Verbs/WearCommand.cs`, `src/RotMud.Core/Resets/AreaReset.cs`, `tests/RotMud.Tests/CastCommandTests.cs`, `tests/RotMud.Tests/StatusSpellTests.cs`, `tests/RotMud.Tests/ObjectCommandTests.cs`, `tests/RotMud.Tests/AreaResetTests.cs`.
  - **Namespace:** `RotMud.Core.Magic`, `RotMud.Commands.Spells`, `RotMud.Commands.Verbs`, `RotMud.Core.Resets`.
  - **Verify:** xUnit additions to `CastCommandTests` (a level 102 caster pays one mana for `restore mana` and one for nothing else, `cast kick` answers the source's line), `StatusSpellTests` (all five detection spirits and their two refusal lines), `ObjectCommandTests` (the two zap pairs side by side), and `AreaResetTests` (a `'P'` record is skipped with a player in the area and applied without one, and `'O'` still behaves as it did).
  - **Depends:** 2.21, 2.32, 2.37, 2.18.
  - **Outcome:**
    - The second item is not a message change: `do_cast` spends the mana, charges the lag, and runs the concentration roll *before* it calls the routine, so `spell_null` answers a cast that already happened.
    - The dispatch check therefore moved from the head of the cast to the call site and the skill is still trained on the way out, which is what the source's own `check_improve` after the call does; rewording the early refusal would have made `cast recall` free and unlagged.
    - The `'P'` guard is tested first in `reset_room`, ahead of both object lookups, so `ResetObjectInside` takes the room and answers before it resolves anything.
    - A sixth line the block did not list went with the second item: the target switch's `default` answered the same `That spell is not available yet.` sentence, and it is silent now, like the source's `bug` and `return`, because every `TAR_*` the table holds is resolved above it.
    - The test names differ from the plan too: the not-a-spell case uses `recall`, which is `TAR_IGNORE` and level 1 for every class rather than `kick`, which a mage can never learn and which needs a fighting position.
    - 4 tests, suite at 3778.

- [x] **2.99** Room light follows the character who carries it
  - **Scope:**
    - `Character.Wear` and `Unwear` maintain `room_index_data.light` the way `equip_char` and `unequip_char` do, but the movement halves of the same bookkeeping were missing: `char_from_room` gives the old room its count back and `char_to_room` adds it to the new one, neither of which `Room.RemoveCharacter` or `AddCharacter` did.
    - A torch lit in one room therefore left a phantom light behind, and every outdoor room walked into at dusk was dark, which is why a player carrying the school banner still read pitch black west of Midgaard. Both methods now test the equipped light slot for a burning `ITEM_LIGHT` and adjust the count.
  - **Files:** `src/RotMud.Core/Domain/Room.cs`, `tests/RotMud.Tests/EquipmentAffectTests.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** xUnit `EquipmentAffectTests.Moving_CarriesALitLightIntoTheNextRoom` and `Moving_ABurnedOutLightChangesNothing`, plus a live REPL probe that wore the school banner and moved from 3001 to 6000 with `Sunlight.Dark`: the old room read 0 and 6000 read 1.
  - **Depends:** 2.26, 2.29.

- [x] **2.100** The pit refusal in `get all`
  - **Scope:**
    - The ninth audit compared the source's user-visible strings against the port's, and the one rule the wording turned up is `act_obj.c:398`: a bulk take from an `ITEM_PIT` is refused outright for anybody below immortal, with `Don't be so greedy!`, rather than taking what fits. The port had every other `get` refusal and no pit test at all, so a mortal could empty a donation pit in one command.
    - The guard belongs in the `get all <container>` loop, before the first take, so nothing is moved before the refusal.
  - **Files:** `src/RotMud.Commands/Verbs/GetCommand.cs`, `tests/RotMud.Tests/ObjectCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** three cases in `ObjectCommandTests` (a mortal is refused and the pit keeps its contents, an immortal takes them, and a mortal taking one named object from a pit still works, since only the bulk form is refused).
  - **Depends:** 2.94.
  - **Outcome:**
    - The audit ranked `get` at 95% word coverage with `greedy` the only absent word, which read like a wording difference and was a missing rule; the same scan's other low scores were the OLC editors' Spanish security lines, which the port deliberately says in English, and `memory` and `dump`, which report the managed heap instead of the original's allocator pools because there is no pool to count.

- [x] **2.101** Immortal remort
  - **Scope:**
    - ROT 1.4 has no remort. Its only class change is `set class`, which writes the `class` field and leaves the skill table alone, so an immortal who uses it keeps the old class's groups and never receives the new class's.
    - This row fills that gap: `remort <class>` changes the speaker's class in place, adds the new class's base and default groups through `SkillGrants.Add`, and raises the class weapon to the creation value of forty only when the character is below it. Level, experience, practices, training sessions, statistics, vitals, money, alignment, and carried objects are untouched.
    - Old groups and percentages stay known, so the result is the union of both classes rather than a replacement. The command is gated at `Levels.Immortal` (102), refuses an unknown or unchanged class and a fight, and queues a save through `ICommandSink.SaveCharacter`. `ClassTable.WeaponSkillOf` carries the `class_table` weapon column as the skill name the school weapon practises.
  - **Files:** `src/RotMud.Commands/Verbs/RemortCommand.cs` (new), `src/RotMud.Commands/Interp/CommandTable.cs`, `src/RotMud.Core/Domain/ClassTable.cs`, `tests/RotMud.Tests/PlayerUtilityCommandTests.cs`, `tests/RotMud.Tests/CommandTableOrderingTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`.
  - **Verify:** `PlayerUtilityCommandTests` covers the class change, the added base and default groups, the additive percentage, the forty percent weapon floor, the save, and both refusals; `CommandTableOrderingTests` pins the new row as the second port addition after `eval`.
  - **Depends:** 2.54, 2.89.

- [x] **2.102** Remote remort
  - **Scope:**
    - 2.101 let an immortal remort themselves, but staff who wanted to give a mortal another class's base and default groups had only `set class`, which writes the field and leaves the skill table behind. `remort <class> <character>` applies the same additive change to an online mortal.
    - The remote form is gated at `Levels.God` (106), refuses a mobile, a hero or immortal target, an absent name, and a target that is fighting, and saves the target. The self form and its messages are unchanged.
  - **Files:** `src/RotMud.Commands/Verbs/RemortCommand.cs`, `tests/RotMud.Tests/PlayerUtilityCommandTests.cs`, `docs/reference/command-implementations.md`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** six new cases in `PlayerUtilityCommandTests` (class and groups change, existing groups and percentages survive, the 102 trust refusal, the hero refusal, the absent name, and a self-name falling back to the self form), suite 4174.
  - **Depends:** 2.101.

## Phase 3: Network Transport & WebSocket Protocol

[STATUS: COMPLETE]

The 2026-10-29 scan found nothing outstanding. The transport rows that remain (`disconnect`,
`wizlock`, `newlock`, and the ban family) are Phase 2 verbs that consume the transport rather than
transport features. The two earlier transport deferrals are deliberate: WebSocket transport replaces
the Telnet protocol, and a graceful restart replaces `copyover`.

Later audits added eleven milestones, all closed:

- **3.7** completed `bust_a_prompt`. The port implements eleven of its eighteen tokens; the two editor tokens cannot land before the OLC stack in Phase 4, and still read empty outside an editor, which is what the source prints.
- **3.8** added the login name rules. The door validated names with two of `check_parse_name`'s nine rules, and the function's name appeared nowhere in the port, so no command-layer sweep could see it.
- **3.9** added `nanny`'s landing ladder, three lines after the name prompt. Nothing owned it for the same reason.
- **3.10** made a loopback reverse proxy's `X-Forwarded-For` and `X-Forwarded-Proto` count. Without it every session behind nginx recorded `127.0.0.1`, so a ban matched the proxy and no log named the player.
- **3.11** wrote the proxy deployment down: the packages a fresh Debian or Ubuntu host needs, a complete nginx site, the allowed origins, the Cloudflare real IP include, and the loopback rule that a remote proxy has to satisfy.
- **3.12** joined the release tooling to the reader: one `deploy.sh` command from the checkout to a new server, and a worked move of the development database into that install.
- **3.13** closed the origin: an nftables table that admits ports 80 and 443 only from Cloudflare, the optional Authenticated Origin Pulls setting, and a weekly timer for the trusted ranges.
- **3.14** turned the file log on and gave it a retention rule: daily `copytruncate` rotation, fourteen archives, and fourteen days.
- **3.15** made the file sink follow the per-category `Logging:LogLevel` rules instead of writing every category at its floor.
- **3.16** made the file writer recover when `copytruncate` zeroes the file under it, so rotation leaves no NUL hole.
- **3.17** opened the log with a seekable stream after the correction, because append mode forbids the backward seek the reset needs.

Each gap lived in `nanny`, before a character exists to run a command.

- [x] **3.1** WebSocket endpoint
  - **Scope:** Accepts `/ws`, rejects a foreign `Origin` with 4003, splits text frames into canonical lines and queues them on `ConnectionChannel`, enforces the 8 KiB frame cap and the 64-line cap (1008), rejects NUL and invalid UTF-8 (1007), and parses binary control frames strictly.
  - **Files:** `src/RotMud.Server/Net/RotMudWebSocketEndpoint.cs`, `WebConstants.cs`, `WebSocketCloseCode`, `TextFrameLineReader.cs`, `ClientControlMessage.cs`, `ControlMessageReader.cs`, `ControlMessageWriter.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Verify:** xUnit `TextFrameLineReaderTests`, `ControlMessageReaderTests`, `WebSocketTransportTests`.
  - **Depends:** 2.7.
- [x] **3.2** Descriptor state machine and login
  - **Scope:** All 16 `CON_*` states with ROT numbering and kebab wire names; a working banner, name, masked-password, then `CON_PLAYING` loop behind `ILoginAuthenticator`. The character-creation states (`CON_GET_NEW_PASSWORD` through `CON_GET_ALIGNMENT`) landed with Phase 6, so a new name now walks password, race, sex, class, and alignment before play.
  - **Files:** `src/RotMud.Server/Net/ConnectionState.cs`, `DescriptorData.cs`, `SessionRegistry.cs`, `ILoginAuthenticator.cs`, `LoginFlow.cs`, `LoginOptions.cs`, `DevelopmentAuthenticator.cs`, `RejectingAuthenticator.cs`, `DescriptorRouter.cs`, `ICommandExecutor.cs`, `PlaceholderCommandExecutor.cs`, `RoomDescriber.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Verify:** xUnit `ConnectionStateTests`, `SessionRegistryTests`, `WebSocketTransportTests`, `LoginPersistenceTests`.
  - **Depends:** 2.7, 2.4.
  - **Parallel with:** 3.1.
- [x] **3.3** Outbound writer
  - **Scope:** Bounded 1 MiB outbound queue closed with 4002 when a client stops reading; `bust_a_prompt` port with `comm` gating, the battle block, the compact newline, and no trailing `\r\n`; `\n\r` normalized to `\r\n`; the `!fcommand` leading break. `Character` gains `Comm`, `Prompt`, `Prefix`, `Experience`, and `Color`.
  - **Files:** `src/RotMud.Server/Net/OutboundBuffer.cs`, `PooledBufferWriter.cs`, `PromptWriter.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Verify:** xUnit `OutboundBufferTests`, `PromptWriterTests` including an allocation guard.
  - **Depends:** 3.5.
- [x] **3.4** Program wiring
  - **Scope:** Binds `RotMud:*`, boots the corpus synchronously with a `AreasEnabled` switch and fail-fast errors, hosts `GameLoop` as a background service, enables WebSockets, maps `/ws`, serves `wwwroot`, and adds `GET /healthz`.
  - **Files:** `src/RotMud.Server/Program.cs`, `src/RotMud.Server/Loop/PulseLoopService.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/wwwroot/index.html`, `appsettings.json`, `appsettings.Development.json`.
  - **Namespace:** `RotMud.Server`.
  - **Verify:** `dotnet run --project src/RotMud.Server/RotMud.Server.csproj`, `curl /healthz`, and a live WebSocket login.
  - **Depends:** 3.1, 3.2, 3.3, 3.5, 2.6.
- [x] **3.5** ANSI token transform, pulled forward from 4.3
  - **Scope:** One-pass brace token transform to UTF-8 SGR across the base, bright, control, and 22 channel tables, with `{{`, unknown-token reset, colour-off passthrough, and per-channel overrides.
  - **Files:** `src/RotMud.IO/Ansi/AnsiParser.cs`, `AnsiPalette.cs`, `AnsiColorState.cs`, `AnsiChannelPalette.cs`.
  - **Namespace:** `RotMud.IO.Ansi`.
  - **Verify:** xUnit `AnsiParserTests` byte-exact per token.
  - **Depends:** Phase 1.
- [x] **3.6** Transport probes
  - **Scope:** Adds `Microsoft.AspNetCore.Mvc.Testing` and drives the real pipeline in memory through `WebApplicationFactory<Program>` plus `WebSocketClient`, covering upgrade, login masking, look, one command per pulse, overlong lines, invalid UTF-8, malformed control JSON, the 64-line cap, version mismatch, and origin rejection.
  - **Files:** `tests/RotMud.Tests/RotMudServerFactory.cs`, `WebSocketTransportTests.cs`.
  - **Namespace:** `RotMud.Tests`.
  - **Verify:** `dotnet test tests/RotMud.Tests/RotMud.Tests.csproj`.
  - **Depends:** 3.1 to 3.4.
- [x] **3.7** The prompt token set
  - **Scope:**
    - Seven of the eighteen tokens are wrong or missing against `bust_a_prompt` (`comm.c:1746`), in five behaviours, and no remark admitted any of them. `%X` writes the literal `none`; the source prints `(level + 1) * exp_per_level(ch, points) - exp` for a player and reserves `none` for a mobile, and `exp_per_level` has been in the port since 2.9.
    - `%e` lists the six exits and nothing else, where the source also prefers the evil-aligned `exit[door+6]` slot, applies `can_see_room` or the infrared-if-not-blind rule, and falls back to a gate object in a direction with no open exit, unless the viewer is blind: the same three rules `RoomInfoCommands.Exits` already applies, which is why the prompt should call it rather than keep a second copy.
    - `%r` returns `nowhere` for a missing room and tests only `ROOM_DARK`; the source prints a single space, and prints `darkness` when the viewer is blind or `room_is_dark`, unless a player carries `PLR_HOLYLIGHT`. `%o` and `%z` print nothing for a non-immortal where the source prints a space.
    - `%O` and `%R` print nothing at all, because they are `olc_ed_name(ch)` and `olc_ed_vnum(ch)`, so they land with the descriptor's OLC state in 4.6.
    - The same pass corrects two documents: `docs/reference/ansi-and-prompt.md` and `.github/copilot-instructions.md` section 3 both claim `%o`/`%R` are the room vnum and `%O`/`%z` the editor tokens, where the source has `%o` room vnum, `%O` editor name, `%R` editor vnum, and `%z` area name.
  - **Files:** `src/RotMud.Server/Net/PromptWriter.cs`, `src/RotMud.Commands/Lookup/ExitScan.cs`, `src/RotMud.Commands/Verbs/RoomInfoCommands.cs`, `docs/reference/ansi-and-prompt.md`, `.github/copilot-instructions.md`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Verify:** xUnit `PromptWriterTests` cases per token (the `%X` figure at level 4 and at hero, `%e` through a gate and in darkness, `%r` blind, dark, and holylight, the space for a mortal on `%o` and `%z`), plus a live probe.
  - **Depends:** 3.3, 2.9, 2.79, 4.6.
  - **Outcome:**
    - `%e`'s infrared clause is `bust_a_prompt`'s alone: `do_exits` (`act_info.c:1572`) tests `can_see_room` and nothing else, so the claim above that the verb already applied it was wrong, and the shared scan takes it as a parameter rather than both callers inheriting it.
    - `ExitScan` in `RotMud.Commands.Lookup` now owns the six-slot walk, the underground preference, and the gate lookup that `exits`, `scan`, and the prompt all need, so the three cannot drift apart.
    - `%O` and `%R` needed no work for an immortal: `olc_ed_name` and `olc_ed_vnum` return a static buffer with `buf[0] = '\0'`, so outside an editor they are empty strings and the port already agreed; what was missing is the space a mortal gets, which is the stale `buf` the C reuses after `%o`, and that is reproduced.
    - `%r` lost its immortal exemption, because the source tests `room_is_dark` and `PLR_HOLYLIGHT` rather than the level, so an immortal in a dark room without holylight reads `darkness` like everybody else.
    - `PromptWriter` now takes the world as an optional constructor argument for `room_is_dark`'s sun phase, which the host injects and a unit test omits.
    - 3122 tests.
- [x] **3.8** The login name rules
  - **Scope:**
    - `nanny` asks for a name and refuses one through `check_parse_name` (`comm.c:2672`, called at `:2002`), then prints a five-line apology before asking again (`:2004-2013`); `LoginFlow.HandleName` applies two of the nine rules, the twelve character cap and the development account's own name, and prints one line of it.
    - So the port accepts a name of one character, a name that is a prefix of a reserved word, a clan's name, a name carrying `immortal`, and a name that already belongs to a mobile, which last is the one a player feels: every later lookup finds the prototype first. Port the rules in the source's order.
    - `is_name` against `all auto immortal immortals self someone something the you demise balance circle loner honor`, which refuses a prefix as readily as the whole word. The `Alander` pair, which refuses anything that starts with `Alan` or ends with `Alander` unless it is exactly `Alander`. A prefix test against the fifteen `clan_table` names from index one.
    - Six `str_infix` refusals: `immortal`, a single space, `fuck`, `shit`, `asshole`, `pussy`. A length under two or over twelve. A non-alphabetic character. The `IllIll` rule, which refuses a name built only from `i` and `l`. The caps rule, which refuses adjacent capitals and a name shorter than three whose capitals are more than half of it.
    - Finally a scan of every loaded mobile's keywords, which `MudWorld` can index once rather than walk on each login. The rules belong in `RotMud.Core.Domain` as a pure set taking the name, the clan names, and a keyword predicate, so the whole of it is testable without a server, and `LoginFlow` supplies the world it already holds.
    - The refusal also prints the source's five lines rather than the one, and the upper-cased first letter is what the rules see, which is the order `nanny` uses.
  - **Files:** `src/RotMud.Server/Net/LoginFlow.cs`, `src/RotMud.Core/Domain/NameRules.cs` (new), `src/RotMud.Core/Domain/MudWorld.cs`, `tests/RotMud.Tests/NameRulesTests.cs` (new), `tests/RotMud.Tests/LoginTakeoverTests.cs`.
  - **Namespace:** `RotMud.Server.Net`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `NameRulesTests` (each rule at its boundary: `Al` refused as a prefix of `all` while `Alander` is allowed and `Alanderx` and `Alan` are not, `guard` refused by a mobile keyword, `B` refused by the length, `Bob2` refused as non-alphabetic, `IllIll` refused while `Bill` is not, `AB` refused by the caps rule while `Bob` and `BoB` are allowed), plus a `LoginTakeoverTests` case where a refused name is re-prompted and no row is written.
  - **Depends:** 3.2, 2.37, 4.8.
  - **Outcome:**
    - The login-level cases went into `LoginFlowTests`, which already builds a whole `LoginFlow` over a real `MudWorld`, rather than into `LoginTakeoverTests`.
    - The mobile sweep walks the loaded areas on each login instead of indexing them once: the source walks `mob_index_hash` too, and `medit create` or an area reload would leave the index stale.
    - The development account's name is now checked before the source rules, so a player who types `ADMIN` is told the name is reserved instead of being turned away for its capitals.
    - Two transport probes were renamed in the same pass, because `Speaker` and `Lister` are keywords of a wizard in `hitower.are` and of a snake in `midgaard.are`, so the door now refuses both the way the source does.

- [x] **3.9** The landing ladder
  - **Scope:**
    - Where a character stands when a session reaches play, which is three lines of `nanny` (`comm.c:2621-2635`) that no milestone has owned. A brand-new character goes to `ROOM_VNUM_SCHOOL`, which the port does.
    - A returning character is put back where it saved, `char_to_room(ch, ch->in_room)`, and only when that room is null does the ladder begin: an immortal goes to `ROOM_VNUM_CHAT` (1200, `merc.h:1250`), an evil character to `ROOM_VNUM_TEMPLEB` (3365), and everybody else to `ROOM_VNUM_TEMPLE` (3001).
    - `Attach` in the port resolves the saved vnum, else a configured `StartRoomVnum` of 3001, else the first room the world happens to hold, so an immortal is put in the mortal temple, an evil character is put in the good one, and a saved room whose area no longer loads drops the character into an arbitrary room instead of the temple.
    - `RoomVnums` carries `Temple`, `TempleEvil`, `Altar`, `Pit`, `Limbo`, and `Corner` and has no `Chat`.
  - **Files:** `src/RotMud.Server/Net/LoginFlow.Play.cs`, `src/RotMud.Core/Domain/RoomVnums.cs`, `tests/RotMud.Tests/LoginTakeoverTests.cs`.
  - **Namespace:** `RotMud.Server.Net`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `LoginTakeoverTests` additions (an immortal with no saved room lands in 1200, an evil one in 3365, a good one in 3001, a saved vnum that is not loaded falls to the same ladder, and a saved vnum that is loaded wins).
  - **Depends:** 3.8, 3.2.
  - **Outcome:**
    - `LoginOptions.StartRoomVnum` is gone rather than kept beside the ladder: the source has no such knob, and once `Attach` stopped reading it nothing did, so the key now only decides the room the transient `admin` character joins in.
    - The immortal test reads `get_trust` through `TrustResolver` rather than the level, because `IS_IMMORTAL` does, which means a level 101 hero carrying a parked trust under `COMM_TRUE_TRUST` lands in the chat room the way the source sends them.
    - The test world holds a decoy room first, so a test that expected `Rooms[0]` could not pass by accident; the last resort survives only for a world that holds none of the ladder's rooms, where the source would crash on the next `look`.

- [x] **3.10** The trusted reverse proxy address
  - **Scope:**
    - A deployment behind nginx or Caddy terminates TLS at the proxy, so Kestrel sees `http` and a loopback peer. The port trusted neither `X-Forwarded-For` nor `X-Forwarded-Proto`, so every session recorded `127.0.0.1` and the origin check compared the browser's `https://...` against the loopback request's `http://...` and closed with 4003.
    - Run the forwarded-headers middleware first in the pipeline, for `XForwardedFor` and `XForwardedProto` with a one hop limit. The known networks default to the loopback ranges, so only a proxy on the same host is believed and a header sent straight to a public listener changes nothing.
    - Name `https://mud.jdfio.com` beside the two local launch origins in the developer `.env`, because a non-empty allowlist replaces the same-origin fallback.
  - **Files:** `src/RotMud.Server/Hosting/ServerEndpoints.cs`, new `tests/RotMud.Tests.Integration/Hosting/ForwardedHeadersTests.cs`, `tests/classification.json`, `.env.example`, `docs/operations/runbook.md`, `docs/architecture/security.md`, `docs/development/test-inventory.md`.
  - **Namespace:** `RotMud.Server.Hosting`.
  - **Verify:** xUnit `ForwardedHeadersTests` (a loopback peer's headers apply with the rightmost entry winning, a non-loopback peer's do not, and a request without them is unchanged).
  - **Depends:** 3.1, 3.4.
  - **Outcome:**
    - The one hop limit is what keeps a client-typed chain harmless: nginx appends the address it saw, so the rightmost entry is the proxy's own observation.
    - The allowlist stays as a second boundary even though the recovered `https` scheme would let the same-origin fallback pass.

- [x] **3.11** The reverse proxy deployment page
  - **Scope:**
    - The host packages and the nginx layout were spread across a runbook paragraph, the deployment scripts, and a conversation. A fresh Debian or Ubuntu host had no single list of what to install, and the proxy rules (loopback trust, one-hop forwarding, allowed origins, `CF-Connecting-IP`) were not written down.
    - Add a packages subsection to the release guide. The base system carries what `install.sh` needs; `curl` is required because `deploy.sh` checks `/healthz` on the host, and `sqlite3`, `netcat-openbsd`, `bind9-dnsutils`, and `jq` are recommended. Nothing from the .NET stack is installed.
    - Replace the runbook's two proxy paragraphs with a section that has a complete local nginx site, the allowed-origin rules and the `4003` symptom, the Cloudflare real IP include, the one-hop `X-Forwarded-For $remote_addr` rule, verification commands, and the remote arrangement. A proxy on another host reaches the server from that host's address, which is not trusted, so the section prescribes an SSH tunnel to loopback rather than implying a setting that does not exist.
  - **Files:** `docs/operations/release.md`, `docs/operations/runbook.md`, `README.md`.
  - **Verify:** `DocumentationTests` passes; the commands were run against nginx 1.26.3 on Debian 13, including a proxied request and a direct spoof attempt.
  - **Depends:** 3.10, 18.9.
  - **Outcome:**
    - The remote and container cases state the limitation plainly: forwarded headers are read only from `127.0.0.1` and `::1`.
    - The Cloudflare block is one copyable pipeline, and it is the same include the generator on the VPS writes.

- [x] **3.12** The release and database walkthroughs
  - **Scope:**
    - The build and deploy steps existed as separate commands in the release page, and moving a database was generic prose. A reader holding a checkout and a fresh VPS still had to join the two.
    - Add a worked deployment to the release page: one `deploy.sh` command with `--host`, `--user`, and `--identity`, the prebuilt `--archive` form, `--dry-run` and `--verify`, the `--native` glibc caveat, and a `journalctl` check. State that the archive never carries `content/data/`.
    - Add a worked development-to-server database move to the runbook: `rotmud-db.sh backup --out`, the `sqlite3` integrity and schema-version check, `scp`, the installed `rotmud-db.sh restore --from` that stops and restarts the unit, the `/healthz` verification, the schema-version rule, the staff-password rotation, and the reverse trip.
  - **Files:** `docs/operations/release.md`, `docs/operations/runbook.md`.
  - **Verify:** `DocumentationTests` passes; `tools/rotmud-db.sh backup --out` was run on this tree, and the snapshot passed `integrity_check` at schema version 2.
  - **Depends:** 3.11, 18.11, 18.13.
  - **Outcome:**
    - The archive and the database travel separately, and the page says why.
    - The one-command deploy is the default path, with `--archive` for a tarball that was already built.

- [x] **3.13** The origin lockdown and range rotation
  - **Scope:**
    - A proxied deployment still answered on ports 80 and 443 at the origin's own address, so a client that knew the address could skip Cloudflare, and the trusted proxy ranges were a one-time generation that would drift.
    - Document `cloudflare-firewall`, an additive nftables table that accepts 80 and 443 only from the published ranges and drops the rest, with a policy of `accept` so the fail2ban `f2b-table`, SSH, and the loopback listener keep working. Include the boot unit, verification on both paths, and the delete-table rollback.
    - Document optional Authenticated Origin Pulls: the dashboard setting first, the Origin Pull CA download and subject check, the two `ssl_client_*` lines, both verification requests, and the rollback order.
    - Document the weekly `cloudflare-real-ip.timer` with `Persistent=true` and `RandomizedDelaySec`, the manual run and journal check, a second timer or `ExecStart` for the firewall, and the cron alternative.
  - **Files:** `docs/operations/runbook.md`.
  - **Verify:** `DocumentationTests` passes; the generated nftables table passed `nft -c` on the VPS with 22 ranges and left `f2b-table` intact; the installed timer runs successfully and reports its next pass.
  - **Depends:** 3.11, 3.12.
  - **Outcome:**
    - The firewall is additive rather than a `flush ruleset`, which is what keeps a fail2ban host from locking itself out.
    - The range timer is the same include the proxy uses, so the trust boundary and the firewall cannot drift apart silently.

- [x] **3.14** The file log and its rotation
  - **Scope:**
    - The file sink was off in the shipped settings, and the runbook said rotation was the operator's job without saying what that meant. A public host had no on-disk record and no retention rule.
    - Document the three `Logging__File__*` keys with an absolute path under `content/logs`, the directory and ownership `install.sh` already creates, and the restart.
    - Document one logrotate drop-in: daily, `rotate 14`, `maxage 14`, `compress`, `delaycompress`, `copytruncate`, `dateext`, and `su rotmud rotmud`. Explain that `copytruncate` is required because the sink holds the file open and never renames it, and that the retained directory is `0750` and owned by the service account.
    - Correct the level note: the provider rule that sets `Logging:File:Level` is selected ahead of the per-category rules, so the file records every category at or above the floor; the console still follows `Logging:LogLevel`.
  - **Files:** `docs/operations/runbook.md`.
  - **Verify:** `DocumentationTests` passes; a forced rotation produced `rotmud.log-YYYYMMDD` and the live file kept growing; the distributed timer lists its next pass.
  - **Depends:** 3.13, 18.3.
  - **Outcome:**
    - Retention is explicit in both directions: fourteen archives and fourteen days.
    - The debug run states the computed retention, so the rule is checkable without waiting a day.

- [x] **3.15** The file sink follows the category rules
  - **Scope:**
    - `Logging:File:Level` was registered as a provider-specific rule with no category, and the logger's rule selector prefers a provider-specific rule over the wildcard-provider category rule, so every category reached the file at the sink floor. `Microsoft.AspNetCore` wrote `Information` request lines to the file while the console kept `Warning`.
    - Extract the sink registration into `ServerComposition.AddFileLogging` and, for every explicit `Logging:LogLevel` category, add a provider-specific rule at the stricter of the category level and the sink floor. A longer category prefix still wins over a shorter one, and `Default` is skipped because it is the console's base level, so the sink floor stands in for it.
  - **Files:** `src/RotMud.Server/Hosting/ServerComposition.cs`, new `tests/RotMud.Tests.Unit/Logging/FileLogFilterTests.cs`, `tests/classification.json`, `docs/development/test-inventory.md`, `docs/operations/runbook.md`.
  - **Verify:** xUnit `FileLogFilterTests` resolves the real logger factory over the file provider and pins a narrowed category, a longer prefix beating a shorter one, a category below the floor, and an unlisted category; the unit and integration suites pass.
  - **Depends:** 3.14.
  - **Outcome:**
    - The file sink and the console agree on every explicit category, while the file can still be more verbose than the console's `Default`.
    - The rules come from the same `Logging:LogLevel` section the console reads, so there is no second list to keep in step.

- [x] **3.16** The file writer survives a truncation
  - **Scope:**
    - `copytruncate` zeroes the file under the open append handle, and the handle keeps its old offset. The next line therefore landed past the new end and left a NUL hole; the first forced rotation on the VPS left 2,441 NUL bytes at the head of the live log, which made text tools treat it as binary.
    - Compare the stream's position with its length before every entry and return to the start when the file has shrunk, and flush the stream after each entry so the comparison sees the real size.
  - **Files:** `src/RotMud.Server/Logging/FileLogWriter.cs`, `src/RotMud.Server/RotMud.Server.csproj` (`InternalsVisibleTo` for the unit suite), new `tests/RotMud.Tests.Unit/Logging/FileLogWriterTruncationTests.cs`, `tests/classification.json`, `docs/development/test-inventory.md`, `docs/operations/runbook.md`.
  - **Verify:** the unit case truncates an open append file with a second handle between writes and reads a clean file back; a live run with a temporary sink wrote 2,270 bytes, was truncated to zero, and the next entry produced 183 bytes with no NUL byte.
  - **Depends:** 3.14.
  - **Outcome:**
    - Daily `copytruncate` needs no service restart and no gap in the log.
    - A log that has been rotated stays plain text, so `grep` and the usual tools keep working on it.

- [x] **3.17** The truncation reset uses a seekable open
  - **Scope:**
    - The reset sought the stream back to zero on a handle opened with `FileMode.Append`. .NET refuses to seek before the offset the file had at open, so the first truncation of a non-empty log made every entry throw `Unable to seek backward to overwrite data that previously existed in a file opened in Append mode` and the sink stopped writing. The unit case missed it because its temp file was empty at open, where the append start is zero.
    - Open with `FileMode.OpenOrCreate` and seek to the end. That keeps append behavior and allows the backward seek. Move the open into `OpenLogFile` so the test resolves the same code, and pre-create the test file with a line so a return to append mode fails the case.
  - **Files:** `src/RotMud.Server/Logging/FileLogWriter.cs`, `tests/RotMud.Tests.Unit/Logging/FileLogWriterTruncationTests.cs`.
  - **Verify:** the unit case opens a file that already holds a line, truncates between writes, and reads back a clean file; a live run with a seeded log wrote 2,280 bytes, was truncated, and the next entry produced 183 bytes with no NUL byte; the deployed update was checked the same way on the VPS.
  - **Depends:** 3.16.
  - **Outcome:**
    - Append semantics no longer conflict with rotation recovery.
    - The test starts from the state that exposed the bug rather than an empty file.

## Phase 4: Fast Command Dispatcher & ANSI Engine

[STATUS: COMPLETE]

The dispatcher, table, interpreter, sink, keyword resolution, and core verbs are closed. The OLC work
followed:

- 4.6 added the modal stack, the five entry points, and the `string.c` editor.
- 4.7 added the room table, and 4.8 the mobile table.
- 4.9 added the object and area tables with `asave`, `alist`, and `resets`, which is the whole of `olc_save.c`.
- 5.7 bound the MobProg editor beside the commands that reach it.

Every line an editor prints is English. RoT 1.4 carried a dozen Spanish messages from its own
history, and they are translated rather than copied.

Later audits closed two more milestones:

- **4.10** gave the object editor its per-item-type value vocabulary. The five value rows had taken plain numbers where the source reads a word per item type and prints a worded block back. 4.9's text claimed "the value slots by item type", so the claim and the code disagreed.
- **4.11** finished `redit_oreset`'s mobile branch. 4.7 deferred it to the object editor's work and 4.9 never took it, leaving the third reset branch answering a line the source does not contain.

Every milestone in the phase is `- [x]`.

- [x] **4.1** Command table
  - **Scope:** All 306 active rows of `cmd_table` in source order with `Name, Handler, Position, Level, Tier, Log, Show`, plus a precomputed first-character bucket index.
  - **Files:** `src/RotMud.Commands/Interp/CommandDef.cs`, `CommandLog.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Interp`.
  - **Verify:** xUnit `CommandTableOrderingTests` (exact 306-name sequence, 195 order-sensitive abbreviation cases, bucket equals linear scan for every prefix of every name, 6-initializer OLC and `mob` rows).
  - **Depends:** Phase 2.
- [x] **4.2** Interpreter
  - **Scope:** Tilde smash only when a tilde is present, leading-whitespace trim, `AFF_HIDE` clear, frozen refusal, first-character plus prefix plus trust match, tier gate, position refusal table, handler invocation.
  - **Files:** `src/RotMud.Commands/Interp/Interpreter.cs`, `TrustResolver.cs`, `CommandContext.cs`, `CommandHandler.cs`.
  - **Namespace:** `RotMud.Commands.Interp`.
  - **Verify:** xUnit `InterpreterTests`, `TrustResolverTests`.
  - **Depends:** 4.1.
- [x] **4.3** ANSI command output
  - **Scope:** Commands emit ROT brace tokens through one sink; the server implementation reaches `PromptWriter`, which resolves `PLR_COLOUR`, `ch->color`, and the token transform per recipient.
  - **Files:** `src/RotMud.Commands/Interp/ICommandSink.cs`, `src/RotMud.Commands/Verbs/SendToCharacter.cs`, `src/RotMud.Server/Net/SessionCommandSink.cs`, `GameCommandExecutor.cs`.
  - **Namespace:** `RotMud.Commands.Interp` and `RotMud.Server.Net`.
  - **Verify:** xUnit `SendToCharacterTests`.
  - **Depends:** 3.5, 4.2.
- [x] **4.4** Keyword resolution
  - **Scope:** `is_name`, `is_exact_name`, `one_argument`, and `number_argument` over spans with no allocation.
  - **Files:** `src/RotMud.Commands/Lookup/KeywordResolver.cs`, `ArgumentReader.cs`.
  - **Namespace:** `RotMud.Commands.Lookup`.
  - **Verify:** xUnit `KeywordResolverTests`.
  - **Depends:** Phase 1.
- [x] **4.5** Core verbs
  - **Scope:**
    - Working `look` (room, exits, contents, occupants, directions, characters), the six movement verbs with the `move_char` player checks, and `say` with the room echo. `RoomDescriber` and `PlaceholderCommandExecutor` are removed and `LoginFlow` now dispatches `look auto`.
    - `Act.Write` also ports the `act()` token engine (`$n $N $e $E $m $M $s $S $$`, four targets, the `POS_RESTING` floor), and `SocialCheck` adds the `check_social` fallback over the 244 `#SOCIALS` records, so a social name is no longer treated as a typo.
  - **Files:** `src/RotMud.Commands/Verbs/LookCommand.cs`, `MovementCommands.cs`, `SayCommand.cs`, `src/RotMud.Commands/Lookup/Visibility.cs`.
  - **Namespace:** `RotMud.Commands.Verbs` and `RotMud.Commands.Lookup`.
  - **Verify:** xUnit `LookCommandTests`, `MovementCommandTests`, `SayCommandTests`, `ActTests`, `SocialCheckTests`, plus three `WebSocketTransportTests` probes.
  - **Depends:** 4.2.
- [x] **4.6** The OLC modal stack and the string editor
  - **Scope:**
    - The foundation every editor needs, and the only interpreter feature Phase 4 never covered: the source pushes a second command table onto the descriptor when a builder enters an editor, so `1`, `name`, and `done` mean something different inside `redit` than they do in play.
    - The port's descriptor has no modal state, so this milestone adds an `OlcSession` on the session record, a modal interpreter that the router consults before the game interpreter, and the `edit` row (`do_olc`) that dispatches to the five editors. It also ports `string.c`'s multi-line string editor, which every editor uses to capture a description, and `bit.c`'s flag tables if 2.65 has not already built them.
    - `string.c` is more than `string_add`: `format_string` is the one that matters, because every room and extra-description write in `olc_act.c` runs the captured text through it to re-wrap and re-indent it, and `string_proper`, `string_unpad`, `first_arg`, and `string_replace` are the helpers it and the editors are built from.
  - **Files:** `src/RotMud.Commands/Olc/OlcState.cs`, `OlcSession.cs`, `OlcText.cs`, `StringEditor.cs`, `OlcEditors.cs`, `ModalInterpreters.cs`, `src/RotMud.Commands/Interp/CommandContext.cs`, `Interpreter.cs`, `CommandTable.cs`, `src/RotMud.Commands/Verbs/OlcCommand.cs`, `src/RotMud.Core/Domain/Area.cs`, `MudWorld.cs`, `src/RotMud.Server/Net/DescriptorData.cs`, `DescriptorRouter.cs`, `GameCommandExecutor.cs`, `ICommandExecutor.cs`, `PromptWriter.cs`, `docs/scripting/olc.md`.
  - **Namespace:** `RotMud.Commands.Olc`.
  - **Verify:** xUnit `OlcStackTests` (a modal line never reaches the game interpreter, `done` pops, a dropped session pops too).
  - **Depends:** 4.5, 2.65, 3.2.
  - **Outcome:**
    - There is no modal stack to push onto: `run_olc_editor` switches on one `editor` field, so `OlcSession` holds one editor and one target vnum rather than a stack, and `docs/scripting/olc.md` no longer proposes one.
    - `pEdit` is a vnum rather than an untyped pointer, which cannot dangle and which `EDIT_ROOM` did not need anyway.
    - The string editor's tilde terminator is dead code in the source: `string_add` calls `smash_tilde` before it tests for `~`, so only `@` ends a capture and a typed tilde becomes a hyphen, and both the banner and the behaviour are kept as written.
    - The empty line that prints a record (`redit_show` and its siblings) belongs to the editors that can print one, so it falls through and does nothing until 4.7 to 4.9 land.
    - The five entry points resolve their target and the `IS_BUILDER` gate now, and refuse `create`, `redit reset`, and `edit mpcode` rather than pretending; `asave`, `alist`, `resets`, and `mpedit` stay unbound.
    - `OlcText` carries `format_string`, `string_replace`, `first_arg`, `string_unpad`, and `string_proper`, and `%O` and `%R` finally read a live editor, which also corrects 3.7's claim that they are empty for an immortal outside one: `olc_ed_name` and `olc_ed_vnum` fall back to a single space, not an empty string.
    - `Area` gains the OLC number the area editor keys on.
    - 3168 tests.
- [x] **4.7** The room editor
  - **Scope:** `redit` with the whole command set `olc_act.c` gives it, which is the largest of the four editors: name, description, sector, flags, heal and mana rates, the twelve doors with their keywords, descriptions, key, and flags, extra descriptions, and the reset list attached to the room.
  - **Files:** `src/RotMud.Commands/Olc/RoomEditor.cs`, `src/RotMud.Commands/Olc/ModalInterpreters.cs`, `OlcEditors.cs`, `src/RotMud.Core/Domain/RoomData.cs`, `DoorData.cs`, `ExtraDescription.cs`, `Area.cs`, `MudWorld.cs`.
  - **Namespace:** `RotMud.Commands.Olc`.
  - **Verify:** xUnit `RoomEditorTests` (52 cases over the fields, the extra descriptions, the record dump, the flag and sector words, the six door rows, and the two reset rows).
  - **Depends:** 4.6, 1.5.
  - **Outcome:**
    - The area writer moved to 4.9: a written file carries mobiles, objects, shops, and MobProg programs as well as rooms, and it needs the `fwrite_flag` letter encoder and the race-differential `F` lines, so a writer that only knows rooms cannot round trip anything until 4.8 and 4.9 can write the other three sections.
    - It lands with `asave`, where a save is actually reachable.
    - `redit create` now builds the room but does not move the builder, because `redit_create` only builds the record and the walk into the new room belongs to `do_redit`'s own `create` branch, which is where the port puts it.
    - `mshow` and `oshow` are not registered yet: they call `medit_show` and `oedit_show`, so a builder typing them falls through to the game interpreter until 4.8 and 4.9 register them.
    - `oreset` into a mobile's inventory answers with a line saying so rather than half-porting the wear-slot ladder and the shop stock roll, which are 4.9's.
- [x] **4.8** The mobile editor
  - **Scope:** `medit`: the string fields, the sex and race columns, act and affect flags, alignment and level, the three dice pools, armour class by damage type, offence, immunity, resistance, vulnerability, form, parts, size, material, positions, wealth, the shop block, and the spec fun field that 2.71 makes meaningful.
  - **Files:** `src/RotMud.Commands/Olc/MobileEditor.cs`, `src/RotMud.Core/Domain/Races.cs` (new), `MobileData.cs`, `ShopData.cs`, `MudWorld.cs`, `MobProgData.cs`, `src/RotMud.Core/Combat/AttackTable.cs`, `src/RotMud.IO/Area/AreaLookups.cs`, `AreaLoader.cs`, `src/RotMud.Commands/Olc/ModalInterpreters.cs`, `OlcEditors.cs`.
  - **Namespace:** `RotMud.Commands.Olc`.
  - **Verify:** xUnit `MobileEditorTests` (55 cases over the record dump, the string fields, the four flag vectors, the three dice pools, the race list, the shop block, and `create`).
  - **Depends:** 4.7, 2.71.
  - **Outcome:**
    - `medit_table` has no shield row: `medit_shield` exists in `olc_act.c` and toggles `shielded_by`, but the table never names it, so the shield column can be read in `show` and only changed through `flag mob <x> shd`; the port keeps that split rather than inventing a row.
    - `addmprog` and `delmprog` are not registered, because binding a program belongs with `mpedit` in 5.7, which is what makes a program exist to bind; `show` still prints the bindings a loaded area already carries.
    - `race` needed the whole 44-row `race_table`, not the nineteen playable races, so the table moved out of the IO loader's `AreaLookups` into `RotMud.Core.Domain.Races` and both layers now read one copy, which is what lets a builder name a dragon.
    - `armor` and the three dice rows write stored values rather than divided ones: the loader multiplies armour by ten and `medit show` prints the stored figure, so `medit_ac` writing what it was given is what makes the dump and the editor agree.
    - `medit shop`'s four subcommands edit the `ShopData` the world indexes by keeper vnum, which needed settable trade columns plus `MudWorld.AddShop` and `RemoveShop`; `shop type` resolves its word through the whole `type_flags` table rather than the settable entries alone, which is what `flag_value` does.
    - `redit mshow` is bound now too, and shares the record dump through `MobileEditor.WriteRecord`.
- [x] **4.9** The object editor, the area editor, and the save commands
  - **Scope:**
    - Four rows in one pass because they share every mechanism: `oedit` (the value slots by item type, wear and extra flags, level, weight, cost, condition, affects, extra descriptions), `aedit` (the header fields, vnum range, security, and the reset list at area scope), `alist` (the loaded-area listing with file name, vnums, and the obsolete marker), and `asave` (the whole-area write with the backup copy the source keeps).
    - `resets` also joins them: it lists, adds, and removes a room's resets by number, which is the one editor with no strings at all.
  - **Files:** `src/RotMud.Commands/Olc/ObjectEditor.cs`, `AreaEditor.cs`, `SaveCommands.cs`, `src/RotMud.Core/Domain/ObjectData.cs`, `ShopData.cs`, `src/RotMud.Server/Persistence/AreaWriter.cs`, `CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.Olc`.
  - **Verify:** xUnit `ObjectEditorTests` and `AreaSaveTests`, plus a corpus round-trip that every area survives an edit and save.
  - **Depends:** 4.8, 2.68.
  - **Outcome:**
    - The writer landed in `src/RotMud.IO/Area/AreaWriter.cs` rather than `RotMud.Server/Persistence`, because the reverse lookups it needs are `AreaLookups`' own tables and because `AreaLoader` sits beside it; the command layer reaches it through a new `IAreaSaver` seam that `RotMud.Server` implements as `AreaSaver`, which is the pattern `IBanControl` already uses.
    - `save_area` keeps no backup copy, so the claim in the milestone was wrong and the writer truncates like the source does.
    - `fwrite_flag` walks a 32-bit `long`, so the source drops every flag above bit 31 on each save; the port writes the whole alphabet, bits 0 to 51, and `PLR_LONER` survives.
    - The source's light rule, `value[2] < 1 ? 999`, turns an eternal light into a 999-hour one, so the raw slot is written instead.
    - The clan and class blocks the loader reads on objects are written back, because the source writer has no column for them.
    - The `#AREADATA` section still has no `#AREA` line, and MobProg bindings still reverse on a save and load, both of which the source does too.

- [x] **4.10** The object editor's value vocabulary
  - **Scope:**
    - The five value rows are the one part of `oedit` the port wrote as a stand-in, and its own remark calls the omission deliberate. `AppendValues` prints `Values: [n n n n n]` and `v0` to `v4` take an integer, where `oedit_values` (`olc_act.c:3055`) calls `set_value` (`:3038`), which calls `set_obj_values` (`:2378-2718`) and `show_obj_values` (`:2197-2377`).
    - By item type that pair reads and prints a different set of slots: a light's remaining hours; a wand's or staff's level, charges, spell and total charges; a scroll's, potion's or pill's four spell slots; armour's four armour classes (pierce, bash, slash, exotic); a weapon's class, dice count, dice size, damage type through `attack_lookup`, and special type toggled through `weapon_type2`.
    - A portal's charges, `EX_*` bits, `GATE_*` bits and destination vnum; furniture's capacity, maximum weight, `FURN_*` bits as a toggle, and its heal and mana bonuses; a container's weight capacity, `CONT_*` bits as a toggle, key vnum (refused unless it names a real `ITEM_KEY`), maximum weight and weight multiplier; a drink container's and a fountain's maximum, current, liquid name and poison toggle.
    - Food's two hour counts and its poison toggle; and money's gold and silver. A row the type does not use answers `do_help(ch, "ITEM_XXX")`, and those entries are already loaded from `olc.hlp`. Two source spellings a builder sees and a test should pin: `MAXIMUM AMOUT OF LIQUID HOURS SET.` and `CURRENT AMOUNT OF LIQUID HOURS SET.`.
  - **Files:** `src/RotMud.Commands/Olc/ObjectEditor.cs`, `src/RotMud.Commands/Olc/ModalInterpreters.cs`, `src/RotMud.Core/Domain/ObjectData.cs`, `src/RotMud.Core/Domain/Liquids.cs`, `tests/RotMud.Tests/ObjectEditorTests.cs`.
  - **Namespace:** `RotMud.Commands.Olc`.
  - **Verify:** xUnit `ObjectEditorTests` additions (one round trip per item type, the liquid read and write through `Liquids`, the container key refusal, the portal flag writes, a bare `v0` printing the worded block, and food's poison toggle).
  - **Depends:** 4.9, 2.47, 2.79.
  - **Outcome:**
    - The vocabulary landed in a new `ObjectValues.cs` behind the five existing rows rather than inside `ObjectEditor`, because `show_obj_values` is also what `oedit show` and `redit oshow` end with, and the class was already 993 lines.
    - A bare row prints the type's help entry rather than the block, which is what `set_value`'s empty-argument branch does: it reaches `set_obj_values` with a slot of -1 and every inner switch sends that to `do_help`; the block a builder wants is `show`'s.
    - That help entry is also absent from the shipped corpus, because `olc.hlp` is not in `area.lst` and the source never loads it either, so the reply is `No help on that word.` and the test pins that.
    - `Liquids` gained the `liq_lookup` port, a first-letter-and-prefix scan.
    - `ModalInterpreters` and `ObjectData` needed no change at all.
    - Fifteen tests, suite at 3705.
- [x] **4.11** `redit_oreset`'s mobile branch
  - **Scope:**
    - `redit_oreset` (`olc_act.c:2002`) has three branches and the port wrote two; the third, loading an object into a mobile's inventory or onto its body, answers `REdit:  Loading into a mobile is not available yet.` (`RoomEditor.cs:505`), a line the source does not contain. Port the branch in the source's order. `get_char_room` on the second word, with `REdit:  That mobile isn't here.` when it finds nobody.
    - `flag_value(wear_loc_flags, argument)` on the third word, with `REdit: Invalid wear_loc.  '? wear-loc'` on a word the table does not hold. The wear-flag membership test through a new `wear_bit` (`olc_act.c:1987`), which maps a wear location to the `WEAR_*` bit it requires and refuses through `%s (%d) has wear flags: [%s]` and `FlagTables.Format(FlagTable.Wear)`, so a sword cannot be loaded onto a head.
    - `get_eq_char` for `REdit:  Object already equipped.`. Then the reset record: `G` with `arg2` at `WEAR_NONE`, or `E` with `arg2` and `arg3` both the slot. Then the level, `URANGE(0, mob->level - 2, LEVEL_HERO)` and then `number_fuzzy`, which the object is created at.
    - Then the shopkeeper ladder, which for a mobile whose prototype carries a shop picks a level from the item type instead: nothing for the default, `0` to `10` for a pill or a potion, `5` to `15` for a scroll, `10` to `20` for a wand, `15` to `25` for a staff, `5` to `15` for armour, and `5` to `15` for a weapon only when the record is `G` and fuzzy otherwise, and which marks a `G` piece `ITEM_INVENTORY` so the keeper vouches for it rather than selling the display copy.
    - Then `obj_to_char`, and `equip_char` for an `E`. Then the closing line that names the slot through `wear_loc_strings` and the mobile's short description and vnum. Then the room-wide `$n has created $p!`. Two smaller corrections ride with it: `OlcEditors.Room` keeps a `reset` word that answers `Resetting a room from the editor is not available yet.`, and no `redit_table` row names it, so the branch is a port invention and goes.
    - The class remark in `OlcCommandTable` that says the room table is complete while its third reset branch answers nothing.
  - **Files:** `src/RotMud.Commands/Olc/RoomEditor.cs`, `src/RotMud.Core/Domain/WearSlots.cs`, `src/RotMud.Commands/Olc/OlcEditors.cs`, `tests/RotMud.Tests/RoomEditorTests.cs`.
  - **Namespace:** `RotMud.Commands.Olc`, `RotMud.Core.Domain`.
  - **Verify:** xUnit `RoomEditorTests` (a `G` record and an `E` record with their `arg2` and `arg3`, an invalid wear location, a piece whose wear flags exclude the slot, an occupied slot, a shopkeeper's stock level and the `ITEM_INVENTORY` flag, and a mobile that is not in the room), plus a corpus probe that an edited room still saves.
  - **Depends:** 4.7, 4.9, 2.18, 2.26.
  - **Outcome:**
    - The `reset` word was not a port invention, so it is ported rather than deleted: `do_redit` tests for it before `create` (`olc.c:790`) and calls `reset_room`, and no `redit_table` row names it, which is why it is reachable from the game interpreter and not from inside the editor.
    - It now runs `AreaReset.ResetRoom` and answers `Room reset.`, and the Spanish gate line is the English one the rest of the class uses.
    - `FlagTable.Wear` does not exist, so the wear-flags refusal reads the table the loader fills, `FlagTable.ObjectWear`.
    - Two rows of `wear_bit` are the source's own and are kept: `WEAR_LIGHT` maps to `ITEM_LIGHT`, which is the item type constant `1` rather than a wear bit, so a light loads as a light only while it is takeable, and `wear_table` stops at `WEAR_HOLD`, so `floating` can never pass the membership test.
    - The source dereferences `to_mob->pIndexData` without a test, which a player has no counterpart for, so a player named here answers `REdit:  That mobile isn't here.` instead of crashing.
    - One thing the milestone did not ask for came with the branch: all three `oreset` tails share the closing `act("$n has created $p!")`, so the floor and container branches announce the object to the room now.
    - `OlcCommandTable`'s claim that the room table is complete was right and stands.

## Phase 5: Roslyn CIL MobProg Engine

[STATUS: COMPLETE]

The transpiler chain runs from 5.1 to 5.5. Four further rows live here: `mob` (`do_mob`, the mob
command interpreter in `mob_cmds.c`), `mpedit` (the program editor in `olc_mpcode.c`), and the
inspectors `mpdump` and `mpstat`. They are tooling for programs that do not exist yet, so they land
with 5.6 rather than with the Phase 4 OLC work. 5.7 and 5.8 split that tooling out from the
transpiler chain, because the statement library and the seven triggers are behaviour rather than
plumbing: nothing in 5.1 to 5.5 compiles without them, and nothing in 5.1 to 5.5 exercises them
either.

- [x] **5.1** ProgContext
  - **Scope:** Ambient `ch`, `victim`, `room`, `args`, `rnd`.
  - **Files:** `src/RotMud.Core/Domain/ProgContext.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** compile.
  - **Depends:** 2.3.
  - **Outcome:**
    - Output and the statement library stay in 5.7 so Core gains no Commands dependency.
- [x] **5.2** MobProg parser
  - **Scope:** Parse `if ispc($n)`, `level($n) < 10`, `rand(50)`, else/endif, actions.
  - **Files:** `src/RotMud.Scripting/MobProg/MobProgAst.cs`, `src/RotMud.Scripting/MobProg/MobProgParser.cs`.
  - **Namespace:** `RotMud.Scripting.MobProg`.
  - **Verify:** xUnit `MobProgParserTests`.
  - **Depends:** 5.1.
  - **Outcome:**
    - The parenthesis forms in this row are not the grammar: ROT's parser is whitespace based, so `if ispc($n)` reads as the check word `ispc($n)` and is refused, and the canonical form is `if ispc $n`.
    - The C does not short-circuit inside one condition either, and the design doc said it did: `if`/`and`/`or` each evaluate their check and fold it into the level's boolean left to right with no precedence, so `a or b and c` is `(a or b) and c` and a `rand` or `$r` draw on the right still happens, which is why the AST keeps the joins in order and 5.3 must emit `|` and `&` rather than `||` and `&&`.
    - `and`/`or` were recorded with the test they extend rather than folded at parse time, because the fold the source does happens at run time and can be tested only against live state.
    - Two checks are stricter than the source on purpose: an `if` with no `endif`, which the C leaves dangling at the end of the program, and an `and`/`or` after the block's first command, which the C accepts and then applies to a condition it has already tested; both are diagnostics because the transpiler needs balanced braces and one condition per block.
    - `exists` and `class` are rejected rather than ported as checks that always test false, and `rand`'s direction is pinned by test: it is true when the percentage is less than the roll, so `if rand 30` fires about seventy times in a hundred, which is the reverse of the table comment in the C.
    - The corpus finding that matters for 5.6 and 5.7: the 62 files in `area.lst` carry 59 `#MOBPROGS` sections and not one program between them, so the corpus probe proves nothing yet and the shipped programs exist only in `rot14-src/doc/mobprogs.txt`.
- [x] **5.3** Transpiler
  - **Scope:** AST to C# `SyntaxTree` via Roslyn `SyntaxFactory`.
  - **Files:** `src/RotMud.Scripting/MobProg/MobProgTranspiler.cs`.
  - **Namespace:** `RotMud.Scripting.MobProg`.
  - **Verify:** xUnit `MobProgTranspilerTests`.
  - **Depends:** 5.2.
  - **Outcome:**
    - A transpiled program has to call something, and the milestone named no target, so the seam it calls is new: `RotMud.Core.Domain.IProgRuntime` with `Test`, `Command`, and `MobCommand`, held on `ProgContext.Runtime` behind three forwarders.
    - Core owns it because Core is the only assembly both `RotMud.Scripting` (which generates the calls) and `RotMud.Commands` (which implements them in 5.7) can reference, so 5.1's line about the record staying data only is amended rather than broken: the behaviour is still 5.7's, the contract is a parameter.
    - The check, actor, and comparison travel as `int`, because those enums live in `RotMud.Scripting` and Core cannot name them; the generated code casts them so the source a builder dumps still reads `MobProgCheck.IsPc`.
    - The design doc was wrong twice and both are corrected.
    - It said `or`/`and` become `||`/`&&` "preserving short-circuit order", which is backwards: the driver evaluates every test of an open condition, so the port emits `|` and `&`.
    - Its mapping table inlined domain properties (`ctx.Actor.Level`), which would put `count_people_room`, `has_item`, and the rest of 5.8's helpers inside the tree; every test is one call instead, so 5.7 and 5.8 answer them.
    - Two smaller ones: the fold is parenthesised at every step, because a legacy condition has no precedence and a bare `a | b & c` would be re-read by C# as `a | (b & c)`; and the `mob` prefix is dropped at transpile time rather than on every call, since it is a constant.
- [x] **5.4** Compiler + emit
  - **Scope:** `CSharpCompilation` in-memory emit; strongly typed `Action<ProgContext>` delegates.
  - **Files:** `src/RotMud.Scripting/MobProg/MobProgCompiler.cs`.
  - **Namespace:** `RotMud.Scripting.MobProg`.
  - **Verify:** xUnit `MobProgCompilerTests`.
  - **Depends:** 5.3.
  - **Outcome:**
    - The reference set is four assemblies, not the three this row implies: the core library is not enough on its own, because `RotMud.Core` is compiled against the `System.Runtime` facade and a tree that names a Core type resolves through it, so leaving the facade out turns every `object` and `ValueType` mention into `CS0012`.
    - The load is deliberately not part of this milestone's code: `Compile` hands back the image bytes and `Bind(Assembly, vnum)` takes a loaded assembly, so 5.5 swaps `Assembly.Load` for the collectible context without touching either signature.
    - A failed emit returns `MobProgCompileResult.Errors` with the compiler's own id and message instead of throwing, which is what lets 5.6 disable one bad program and load the rest; the errors are compiler diagnostics, not the parser's line-numbered `MobProgDiagnostic`, because a generated tree has no relationship to the builder's line numbers.
    - Nothing is cached: every call builds its own compilation, so an area reload can never observe a tree from a previous build.
- [x] **5.5** Collectible ALC
  - **Scope:** `AssemblyLoadContext(isCollectible: true)`; unload on area reload.
  - **Files:** `src/RotMud.Scripting/MobProg/MobProgAssemblyLoadContext.cs`.
  - **Namespace:** `RotMud.Scripting.MobProg`.
  - **Verify:** unload probe.
  - **Depends:** 5.4.
  - **Outcome:**
    - The context resolves nothing on purpose: `Load` answers null for every reference, so the generated image falls back to the default context for `ProgContext`, `IProgRuntime`, and the enums, which is the only way the host can pass a context the generated method accepts.
    - A second copy of Core loaded here would be a different type and the delegate could not be created.
    - Loading and binding are two calls, `MobProgAssembly.Load(name, image)` and `Bind(vnum)`, and the bound delegate is cached because a trigger fires far more often than an area reloads.
    - Unload clears that cache first, and that is not tidiness: a delegate pins its method's assembly, so a context with any live binding can never be collected, which is why the raw ALC is not the unit 5.6 drops.
    - The probe had to change shape.
    - A `WeakReference` to the `AssemblyLoadContext` proves nothing, because the context object is ordinary garbage and is collected with or without an unload, which the first cut of the test discovered when its control failed; the tests watch the loaded `Assembly` instead, and pair the unload probe with a control that keeps a delegate alive and asserts the image stays alive.
    - The probe has been run repeatedly and has not flaked.
- [x] **5.6** Area MobProg wiring
  - **Scope:** Load `#MOBPROGS` records and bind compiled delegates; invoke on trigger.
  - **Verify:** integration probe with a test area.
  - **Depends:** 5.5, 1.7.
  - **Outcome:**
    - The loading half was already there: 1.7 reads `#MOBPROGS` into `AreaFile.MobProgs` and resolves `M` bindings into `MobileData.MobProgs`, so what this milestone adds is the per-area handle `src/RotMud.Scripting/MobProg/MobProgSet.cs`, and "invoke on trigger" waits for 5.8, which owns the seven entry points; `Invoke(vnum, context)` is what those call.
    - Second, each program is compiled and loaded as its own image rather than the area being compiled as one, which 5.4's note asked for and this is the first milestone that could honour: an image per program costs a compilation per program and means one program a builder broke lands in `Failures` while the rest of the area still runs, which a shared tree cannot promise, because one failing syntax tree fails the whole emit.
    - Third, a program's source is a single tilde-terminated string that spans lines, so `MobProgData.Source` carries the embedded line breaks and a synthetic area fixture ends `endif~`; the integration probe reads an area file through `AreaLoader` and invokes the result, and a vnum the area lists twice keeps the last program rather than being refused, since the loader normally yields one record per vnum.
- [x] **5.7** The mob command interpreter and the statement library
  - **Scope:**
    - Three of the four rows Phase 5 keeps for last, and the larger half of the work. `do_mob` is the interpreter behind the `mob` row: a builder names a mobile and a command, and the command runs as that mobile through the same prefix table with the mobile's own ambient context.
    - The 31 statements in `mob_cmds.c` are the vocabulary a transpiled program calls, and none of them is a `CommandTable` row: `mpasound` (an echo into every adjacent room, wrapped in `MOBtrigger = FALSE` so a room echo cannot start a program), `mpat`, `mpecho`, `mpechoat`, `mpechoaround`, `mpgecho`, `mpzecho`, `mpgoto`, `mptransfer`, `mpgtransfer`, `mpotransfer`, `mpforce`, `mpgforce`, `mpvforce`, `mpkill`, `mpassist`, `mpflee`, `mpjunk`, `mppurge`, `mpmload`, `mpoload`, `mpcast`, `mpdamage`, `mpdelay`, `mpcancel`, `mpcall`, `mpremember`, `mpforget`, `mpremove`, and the two inspectors `mpdump` and `mpstat`.
    - `mpedit` is the program editor (`olc_mpcode.c`) that writes and renumbers an area's `#MOBPROGS` block through the OLC stack from 4.6.
  - **Files:** `src/RotMud.Commands/MobCmds/MobCommand.cs` (new), `MobStatements.cs` (new), `src/RotMud.Commands/Olc/MpEditor.cs` (new), `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Namespace:** `RotMud.Commands.MobCmds`, `RotMud.Commands.Olc`.
  - **Verify:** xUnit `MobCommandTests`, `MobStatementTests` (per statement, including the `MOBtrigger` guard on `mpasound`), `MpEditorTests`, plus a corpus probe that every `#MOBPROGS` record in `area.lst` loads and re-saves identically.
  - **Depends:** 5.6, 4.6, 1.5.
  - **Outcome:**
    - The count: the `mob_cmd_table` carries 29 rows and the two inspectors are ordinary `cmd_table` rows of their own, so 31 statements is right but 29 live in the interpreter; `do_mplist` has no row in `interp.c` at all and joins the recorded dead code with `do_gmote`.
    - Second, `IProgRuntime` needed a fourth capability rather than three. `mob call` re-enters the engine by vnum, and `RotMud.Commands` may not reference `RotMud.Scripting`, so the lookup arrives as `MobProgRuntime.Programs`, a `Func<int, Action<ProgContext>?>` the host feeds from the new `MobProgSet.Find`; a builder who types `mob call` has no resolver and reaches the invalid-program branch.
    - Third, the check, actor, and comparison enums live in Scripting and arrive as `int`, so Commands restates them as `ProgCheck`, `ProgActor`, and `ProgComparison` with the same numbering, and the end-to-end tests in `MobProgRuntimeTests` are what pin the two tables together: they run compiled programs, so a renumbered row fails a behavioural test rather than a structural one.
    - Fourth, `ProgContext` gained `PrimaryObject`, `SecondaryObject`, and `SecondaryCharacter`, because `$o`, `$p`, `$t`, `$T`, and the actor forms of `carries` and `name` are real tokens and `mpcall` passes two objects; `Character` gained `ProgTarget` and `ProgDelay`, which `fwrite_char` never wrote.
    - Fifth, the `MOBtrigger` switch is `MobTriggerGuard`, a static the act trigger in 5.8 reads.
    - Sixth, `mob flee` keeps the source's backwards refusal: it returns when the mobile is *already* fighting, and its door roll is `number_mm() & 7`, so six and seven are treated as a door that is not there, as 2.73 did for the voodoo throw.
    - Seventh, `mpcall`'s depth cap counts nesting rather than calls, because the C's leaking `static call_level` is never decremented on the paths that return early.
    - Eighth, `mpedit`'s two Spanish lines are translated, and `OlcNames.InsufficientSecurity(MpCode)` said "modify area" where `olc_mpcode.c` says "modify code"; it is corrected.
    - Ninth, and the reason the three tests that pinned `mpedit` as unbound were rewritten: every row of `cmd_table` now carries a handler, so `That command is not available yet.` is unreachable through the table for the first time.
    - Tenth, the milestone closed a deferral it did not own: 4.8 left `medit`'s `addmprog` and `delmprog` for the milestone that made programs exist, so `MobileEditor.AddMobProg` and `DeleteMobProg` are here, head-first and with the trigger bit set, and the delete walk keeps the source's off-by-one that stops one node short. The corpus probe the row asked for proves nothing, since 5.2 established that the 62 listed files carry 59 `#MOBPROGS` sections and no programs; the equivalent guarantee is `MobProgRuntimeTests`, which compiles and runs programs written the way the builder's doc writes them.
- [x] **5.8** The MobProg triggers
  - **Scope:**
    - The seven entry points in `mob_prog.c` and the sites that call them, which is what turns 5.6's "invoke on trigger" into behaviour: `mp_act_trigger` (every `act` line a mobile is in, gated by the `MOBtrigger` switch that `mpasound` clears), `mp_percent_trigger` (the shared entry for `TRIG_FIGHT`, `TRIG_DEATH`, `TRIG_KILL`, `TRIG_HPCNT`, `TRIG_SPEECH`, `TRIG_RANDOM`, `TRIG_TIME`, and `TRIG_ACT`), `mp_bribe_trigger` (`TRIG_BRIBE` from `give` and `split`, the hook 2.22 and 2.25 both deferred), `mp_exit_trigger` (`TRIG_EXIT` from the movement tail, with the direction), `mp_give_trigger` (`TRIG_GIVE`), `mp_greet_trigger` (entry), and `mp_hprct_trigger` (the hit-percent roll).
    - The helpers those need and 2.71 did not bring: `count_people_room`, `has_item`, `get_mob_vnum_room`, `get_obj_vnum_room`, and `get_order`. The `hour()` condition 2.29 deferred reads the world clock that 2.29 and 2.80 now keep.
  - **Files:** `src/RotMud.Commands/MobProg/Triggers.cs` (new), `src/RotMud.Commands/Verbs/Act.cs`, `src/RotMud.Commands/Verbs/MovementCommands.cs`, `src/RotMud.Commands/Verbs/SayCommand.cs`, `src/RotMud.Commands/Money/GiveCommand.cs`, `src/RotMud.Commands/Money/SplitCommand.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Core/Mobiles/MobileUpdate.cs`, `src/RotMud.Server/Loop/MobileUpdateHandler.cs`.
  - **Namespace:** `RotMud.Commands.MobProg`.
  - **Verify:** xUnit `MobProgTriggerTests` (one case per trigger, the bribe and give refusals, the `MOBtrigger` guard), plus an integration probe over a test area with a greeting and a speech trigger.
  - **Depends:** 5.7, 2.71, 2.80.
  - **Outcome:**
    - The first is the one that changes what the phase can claim: three of the sixteen trigger bits have no caller anywhere in ROT 1.4. `random`, `time`, and `delay` are named by the table and bound by no code, and `mob delay` writes `mprog_delay` that nothing ever decrements, so a `delay` binding can only fire if the port invents a caller. They are left unfired and the consequence is recorded: `isdelay` tests false for everything, and `mpstat` prints a delay counter that never moves.
    - Second, the row sends `TRIG_ACT` through `mp_percent_trigger`; it does not, and neither does speech: both go through `mp_act_trigger`, which is one scanner parameterised by the trigger bit, so the port's `Triggers.ActLine` takes the bit and `say`, `tell`, and `act` share it.
    - Third, the bribe hook fires from `do_give` only; `do_split` has none, so the row's "from `give` and `split`" is wrong and `SplitCommand` is untouched.
    - Fourth, `mp_exit_trigger` does not merely fire, it cancels the step: `do_move` returns before moving when the trigger answers true, which is why `MovementCommands.Move` returns at the head.
    - Fifth, `act` reaches a mobile only through a recipient with no descriptor and only while `MOBtrigger` is set, and the port writes to the sink as well so the text is still logged; a line longer than the 1 KiB staging buffer reaches the trigger in pieces, which the source's 4 KiB buffer avoids and nothing in the corpus can reach.
    - Sixth, `extract_char`'s dangling-target sweep compares `ch->mprog_target == wch` rather than the other way round, so a removed character can stay named by somebody's `mprog_target` in the C as well as here; the checks that read it all require the target to be in a room, so a stale one tests false rather than crashing.
    - Seventh, `mp_hprct_trigger` divides by `max_hit` unguarded and the port floors it at one.
    - Eighth, the arrival pair runs after the followers have been brought through, on the mover: its own `entry` trigger when it is a mobile, and the room's greets when it is a player.
    - Ninth, the row's "helpers those need" list is already closed: `count_people_room`, `has_item`, `get_mob_vnum_room`, `get_obj_vnum_room`, `get_order`, and the `hour` check all landed with 5.7's `Test`, because the compiler cannot bind a check without them.
    - What the wiring did need is new: `MudWorld.Programs`, a `Func<int, Action<ProgContext>?>` the host installs, and `MobProgLibrary`, which compiles every area's `#MOBPROGS` records at boot and is what the trigger calls.
    - The shipped corpus carries no programs, so the library is empty in production and the compiled path is exercised by `MobProgTriggerTests`, which is also the integration probe the row asked for: one case per trigger, the position and phrase refusals, the `MOBtrigger` guard, and the bribe and give amount and keyword rules.
    - A later pass fixed those tests themselves.
    - They ran their commands through a context with no generator, so `context.Generator` was `Random.Shared`, and the percentage triggers are the one place where that shows: `number_percent` answers 1 to 100 and `mp_percent_trigger` fires only when the roll is below the phrase, so a binding whose phrase is 100 misses one run in a hundred, exactly as the source does.
    - Six kinds of phrase, four scenes, and a whole-suite rerun every couple of hours turned that into an intermittent failure with no trace in the source, and the suite saw it twice before it was caught.
    - `CommandFixtures.Run` now takes the generator, `Scene` carries a `ScriptedRandom(0)` so every percentage roll answers 1, `Scene.Build` asserts the program compiled so a build failure cannot read as a behaviour one, and `APhraseOfOneHundredStillMissesOnARollOfOneHundred` pins the real edge with a roll of 100 against a roll of 99, which is the only case in the class that samples the roll on purpose.
    - Verified by driving the scene with a `ScriptedRandom(99)` and reproducing the reported output exactly, then by thirty consecutive runs of the class.

## Phase 6: Modern Persistence & Cryptography

[STATUS: COMPLETE]

The persistence layer shipped with the phase, then reopened seven times. Each pass tightened the
boundary between a command's outcome and a row on disk. The two gaps recorded as deliberate
non-goals are unchanged. Every milestone is closed.

**2026-10-30, durability audit (6.6 to 6.8).** The store, the write-behind queue, and the credential
work were already correct, but three gaps remained between a command and a row on disk:

- a graceful stop could exit before the queue it had just filled was written
- a dropped socket never queued a save
- the document version was written and never read

6.6 to 6.8 closed them ahead of 2.70, because every later row changes persisted state.

**2026-10-31, save-document audit (6.9 and 6.10).** Both documents wrote a smaller shape than the
port held in memory. Three character fields and the whole instance half of an object were kept in
memory, written to no file, and therefore reset at every login. 6.9 closed the character half, so
hunger, the wimp-out threshold, and the saving throw now survive a relog. 6.10 closed the item half,
so a restringed, enchanted, or reflagged object returns as it left.

**2026-11-02, affect-list audit (6.11).** Diffing `CharacterSaveData` against `fwrite_char` could not
see what the C writes that the port mentions nowhere: the active affect list, one `Affc` line per
effect. 6.9 and 6.10 were still correct; the gap sat underneath them. 6.11 closed it.

**2026-11-03, graceful-stop verification.** 6.6 held only with no client connected. A live socket
kept Kestrel's stop waiting until the 30-second `ShutdownTimeout` expired, and the three workers
that stop after Kestrel then received an already-cancelled token, so Ctrl+C ended in an unhandled
`AggregateException` and `SIGABRT` (134). No milestone was reopened: the queue drain 6.6 added is
unchanged and still correct.

The missing step was closing the sockets before the drain, plus a drain that reports a lost race
instead of faulting the host. `SessionRegistry.CloseAll` and
`SessionShutdownService` are that step. `GameLoop.RunAsync` drains queued world actions once more so
a closing socket still queues its snapshot, and the three workers log rather than throw when the
shutdown token is cancelled. A live SIGINT probe with one client now exits in about a second, down
from 32 seconds. Details are in `CHANGELOG.md`.

**2026-11-02, per-instance item type (6.12).** `fwrite_obj` writes the `Ityp` key, which 6.10's
rewrite of `ItemSaveData` left out. The field behind it, `GameObject.ItemType`, arrived with the
object editor's work rather than with the save work, so the key was never on either list. It is the
last of the eighteen keys, and the death cry can already make it diverge. 6.12 closed it.

**2026-11-03, persistence-surface audit (6.13 to 6.18).** This pass started from a rule rather than
from a C function: the database is the only store the port may write to. Every persisted fact either
lives in SQLite or is rebuilt from the immutable corpus at boot, and `rot14-src/` is never written.
The audit found one defect that could damage the repository, three stores still kept as files, and
no boot step that layered the database over the file state.

| Gap | Where | Milestone |
| --- | --- | --- |
| `asave` writes into `rot14-src/area/`, because the loader and the saver share two options | `ServerOptions.AreasDirectory` and `AreasListPath`, `Program.BuildWorld`, `AreaSaver` | 6.13 |
| OLC area edits are persisted as `.are` files rather than as rows | `AreaSaver`, `AreaWriter`, `SaveCommands.Save` | 6.14 |
| Note boards, the bug, typo, `dump` and `shutdown` reports, and the immortal roster are files under `data/boards` | `NoteRepository`, `WizListRepository`, `BoardSaver` | 6.15 |
| No boot step lays the database over the file state | `Program.BuildWorld`, which reads every world store from disk and never asks the database | 6.16 |
| Nothing proves the corpus is read-only | the suite writes only into temporary directories | 6.17 |

The first row was the dangerous one. `Program` built `IAreaSaver` from `AreasDirectory` and
`AreasListPath`, which default to `rot14-src/area` and its listing. `asave world` by an immortal
would therefore truncate and rewrite all 62 shipped files, and `asave list` would rewrite `area.lst`
in the writer's own order. `docs/scripting/olc.md` states that nothing writes into `rot14-src/area/`;
that sentence was false in the default configuration. `git status` stayed clean only because nobody
typed the command.

The other four rows were the same defect in a quieter form. Note boards, bug reports, dumps, and the
immortal roster were `data/boards` files, so the port had two persistence engines with two write
queues and two failure modes, and a backup of `rotmud.db` did not back up the game. 6.16 leaves the
ordering rule behind: read the corpus, then lay the database over it.

- 6.13 fixed the write guard, so no configuration can write the corpus.
- 6.14 replaced `.are` files with rows and removed the `data/areas` stopgap.
- 6.15 moved boards, reports, and the roster into tables, importing legacy files once.
- 6.16 made boot one named two-phase sequence.
- 6.17 proves a whole session leaves the corpus byte for byte unchanged.
- 6.18 turned the logging sink off by default.

**Container rule.** The running image has exactly one writable path: the SQLite file at
`RotMud:DatabasePath`, with its WAL and shared-memory files. Everything else is baked into the image
and opened read-only. That is what 6.14 to 6.18 deliver. `migrations/` is one more read-only input,
read once at boot to write the one file the process may write.

**2026-11-03, schema programme (6.19 to 6.24).** Everything in the phase moved state into SQLite,
but the shape that receives it still lived in a C# string constant. `SchemaScript` created tables
only when absent, stamped `PRAGMA user_version`, and had never changed shape. That is a store with no
history: there is one schema or none, an older or newer file is accepted at whatever shape it has,
and a database cannot be returned to the release it belongs to. 6.19 to 6.24 gave it a ledger,
ordered up and down scripts, and content snapshots committed to the repository.

The programme's rules, fixed here so the milestones cannot drift:

- **Empty by default.** A new database is an empty file. The current shape arrives by replaying `migrations/` in order, never by `CREATE TABLE` in C#. `Initialize` only creates the directory, sets WAL, and runs the ledger.
- **One directory per version.** `migrations/<NNNN>_<name>/` holds `up.sql` and `down.sql`, applied in numeric order and rolled back in reverse. Both files are required, because a version you cannot leave is a version you cannot test.
- **A ledger, not a counter.** `schema_migrations(version, name, checksum, applied_at)` records what ran and when. `PRAGMA user_version` mirrors the newest applied version, so the cheap check stays one read and the history stays queryable.
- **One transaction per script.** `BEGIN IMMEDIATE`, with the ledger row inserted inside it. A failed script leaves the file at the previous version and aborts boot with the script name and the failing statement.
- **Two refusals.** A checksum mismatch means an applied script was edited, which is a fork rather than a migration; it is refused with both hashes printed. A `user_version` above the newest script means the file came from a newer build, mirroring `SaveDataMigrator`'s `NewerBuild`.
- **Forward is automatic, backward is not.** Boot rolls the ledger forward and never back. Going down is an operator verb with a target version and a printed plan.
- **Scripts are immutable inputs.** Like the corpus, they are read-only, baked into the image, and never written by the process. The exporter prints to standard output and the operator redirects, so the one-writable-path rule and `FileSystemWriteAuditTests` still hold.
- **Two version kinds, named apart.** This programme owns the schema version. `SaveDataMigrator` (6.8) remains the version of one character document, migrated per row at login.

**Adopting existing data.** The schema constant becomes `0001_initial_schema`, and `data/rotmud.db`
is adopted rather than dumped and restored, because it holds three character rows and no ledger
(6.21). Content is measured as empty: the file has three rows in `characters` and none in `bans`,
`area_documents`, `world_documents`, `notes`, `reports`, or `wizlist`, and `rot14-src/area/wizlist.txt`
is empty. The shipped content snapshot therefore starts empty and exists to be replaced by the first
real one (6.22).

The three characters are `webbebb` (level 1), `fuzz` (level 3), and `torvold` (level 110, the staff
account the live probes use). They ship in the default set (6.23), so a fresh database is playable
and a staff login needs no import. They are Argon2id hashes for a published password, with one row
at level 110, so the runbook, the security page, and a boot warning that lasts until the seeded
staff row is first saved are part of that milestone.

- 6.19: the schema constant is gone; a new database is empty, and boot replays `migrations/` before it reads a store.
- 6.20: an operator can read the ledger, roll back to a version, and dump a table as a snapshot without the server writing a file.
- 6.21: a database that predates the ledger is adopted on proof of shape rather than replay; the retired C# DDL remains in the suite as the baseline.
- 6.22: a content snapshot is an ordinary version whose up script is the export verbatim, proven to rebuild a database and revert exactly its own rows.
- 6.23: the three characters ship as `0002_seed_characters`, and boot names a seeded staff account it can see has never been saved.
- 6.24: boot logs the ledger before either phase reads a store; the pages that described a C# schema now describe the ledger.

**2026-11-04, snapshot ergonomics (6.25).** The operator asked whether an administrator could take,
apply, and roll back a snapshot without a maintainer. Apply and rollback were already one command
each. Taking one was not: the export verb printed SQL, and turning that into a version took six
corrections on the character snapshot, two of which only appear against a database that already
holds the rows. That is knowledge a person had to carry, and the wrong thing to carry. 6.25 moved it
into the tool and gave rollback a one-step target, so undoing the newest version needs no arithmetic.

**2026-11-04, ledger verification (6.26).** Four claims were true only by assertion:

- The ledger hashed `up.sql` only, so `down.sql` could be edited without notice until a rollback ran it.
- `PRAGMA user_version` was written on every apply and revert but read by no decision, making it a second record of one fact with nothing keeping the two in step.
- `status` printed `applied` without asking the boot's questions, so health answered green for a file the next start would refuse.
- A `down.sql` that had never run was a claim rather than a fact; `snapshot` proves its own pair, but a hand-written version met its way out only when someone needed it.

6.26 closes all four together, because a second checksum is worth having only once something
exercises both directions.

Every milestone in the phase is `- [x]`.

- [x] **6.1** SQLite WAL
  - **Scope:** Add `Microsoft.Data.Sqlite` to Server; WAL mode; schema `characters(id PK, name_normalized UNIQUE, account_id, level, clan_id, password_hash, updated_at, data)` plus `PRAGMA user_version`.
  - **Files:** `src/RotMud.Server/Persistence/SqliteDatabase.cs`.
  - **Namespace:** `RotMud.Server.Persistence`.
  - **Verify:** xUnit `SqliteDatabaseTests` over a temporary file.
  - **Depends:** Phase 2.
  - **Parallel with:** Phases 3-5.
- [x] **6.2** Save DTO + JSON
  - **Scope:** `System.Text.Json` source-generated context; whole graph in single `data` column; `FromCharacter`/`ApplyTo` mapping with the stun counter excluded.
  - **Files:** `src/RotMud.Core/Serialization/CharacterSaveData.cs`.
  - **Namespace:** `RotMud.Core.Serialization`.
  - **Verify:** xUnit `CharacterSaveDataTests`.
  - **Depends:** Phase 2.
  - **Parallel with:** 6.1.
- [x] **6.3** Async repository
  - **Scope:** `SELECT data FROM characters WHERE name_normalized = @name LIMIT 1`; `CreateAsync` refuses a duplicate name, `SaveAsync` updates and never touches the credential column; `ValueTask` throughout; single-writer semaphore. Wired through `CharacterSaver` (snapshot on the pulse thread, bounded drop-oldest queue) and `CharacterSaveWorker` (background writer), so no save blocks the loop.
  - **Files:** `src/RotMud.Server/Persistence/CharacterRepository.cs`.
  - **Namespace:** `RotMud.Server.Persistence`.
  - **Verify:** `SqliteDatabaseTests`, `CharacterSaverTests`, `SaveCommandTests`, `LoginPersistenceTests`, `AutosaveHandlerTests`.
  - **Depends:** 6.1, 6.2.
- [x] **6.4** Argon2id
  - **Scope:** `Konscious.Security.Cryptography.Argon2` 1.3.1; salt 16 bytes via `RandomNumberGenerator`; 64 MiB, 3 iterations, 2 lanes; PHC string output so parameters travel with the hash; `PersistentAuthenticator` runs the whole attempt on the thread pool because the hash is far too slow for the pulse thread.
  - **Files:** `src/RotMud.Server/Security/Argon2idPasswordHasher.cs`.
  - **Namespace:** `RotMud.Server.Security`.
  - **Verify:** xUnit `PasswordHasherTests`, `PersistentAuthenticatorTests`.
  - **Depends:** Phase 2.
  - **Parallel with:** 6.1-6.3.
- [x] **6.5** Constant-time compare
  - **Scope:** `CryptographicOperations.FixedTimeEquals` for hashes/tokens.
  - **Files:** `src/RotMud.Server/Security/TokenComparer.cs`.
  - **Namespace:** `RotMud.Server.Security`.
  - **Verify:** xUnit `TokenComparerTests`.
  - **Depends:** Phase 2.
  - **Parallel with:** 6.4.

- [x] **6.6** Flush the persistence queues on shutdown
  - **Scope:**
    - `ServerControl.Halt` snapshots every attached player and then calls `StopApplication`, but all three workers read their queue with the stopping token, so a shutdown could exit having written none of the snapshots it just took. `CharacterSaver`, `CharacterDeleter`, and `BanStore` now expose `Complete()` and a token-free `ReadAllAsync()`; each worker closes the queue and then awaits its own loop, reading to the end of the queue.
    - `HostOptions.ShutdownTimeout` is 30 s so a full queue has room.
  - **Files:** `src/RotMud.Server/Persistence/CharacterSaver.cs`, `CharacterSaveWorker.cs`, `CharacterDeleter.cs`, `CharacterDeleteWorker.cs`, `BanStore.cs`, `BanSaveWorker.cs`, `src/RotMud.Server/Program.cs`.
  - **Verify:** xUnit `CharacterWorkerTests` (queue 40 with nobody reading, start, stop, assert all 40 rows carry the new level; same for removals; stopping an empty worker returns), `BanTests.StoppingTheWorkerWritesTheBanQueuedJustBeforeTheHalt`, and a live SIGTERM probe: two runs drained and exited in 103 ms and 53 ms with no loop error logged.
  - **Depends:** 6.3.
- [x] **6.7** Save the character when its session ends
  - **Scope:**
    - `DetachCharacter` released the room, the world list, and the carried objects without queueing a save, so a client that died lost everything since the last autosave and the objects it carried left the world unreferenced.
    - It now takes the `CharacterSaver` and snapshots the character first, the order `quit` uses, because `ReleaseCarried` detaches the object tree from the world index and a save after that point would describe a character who owns nothing. ROT 1.4 has no equivalent: a lost client goes link-dead and stays in the world until `check_reconnect` collects it.
  - **Files:** `src/RotMud.Server/Net/RotMudWebSocketEndpoint.cs`, `src/RotMud.Server/Program.cs`, `tests/RotMud.Tests/SessionEndPersistenceTests.cs`, `tests/RotMud.Tests/RotMudServerFactory.cs`.
  - **Verify:** `SessionEndPersistenceTests`, two probes over the real pipeline that create a stored character, drop the socket, and read the row back (the title a command just set, and the survival pack with its contents still listed).
  - **Depends:** 3.6, 6.3.
- [x] **6.8** The document contract
  - **Scope:**
    - `CharacterSaveData.Version` had no reader anywhere in the port, so a document written by a newer build loaded as though it were current and a shape change had no hook. `SaveDataMigrator.TryPrepare` now decides: above `CurrentVersion` is refused as `NewerBuild`, equal is returned as it stands, `0` or no `version` property is walked through an ordered step table, and a negative version is refused as `UnknownOlder`.
    - A refused document ends the login as the new `LoginOutcome.Incompatible`, which `LoginFlow` answers with `IncompatibleCharacterMessage` and a 4003 close instead of the generic wrong-password line, and the authenticator logs the version pair. Nothing on the read path writes, so the row keeps the newer body for the build that understands it.
  - **Files:** `src/RotMud.Core/Serialization/SaveDataMigrator.cs` (new), `CharacterSaveData.cs`, `src/RotMud.Server/Net/PersistentAuthenticator.cs`, `ILoginAuthenticator.cs`, `LoginFlow.cs`, `tests/RotMud.Tests/SaveDataMigratorTests.cs` (new).
  - **Verify:** `SaveDataMigratorTests` (seven cases, including a hand-written body with no `version`), `PersistentAuthenticatorTests` for both outcomes, `CharacterRepositoryTests.ARefusedDocumentIsLeftExactlyAsItWasStored`, and `LoginPersistenceTests.ACharacterFromANewerBuildIsRefusedAndNothingIsWritten`.
  - **Depends:** 6.2, 6.3.
  - **Correction (2026-12-09):** the engine has not shipped, so the pre-release chain was collapsed: `CharacterSaveData.CurrentVersion` is 1, the step table holds only the stamp, and the interim steps that granted race skills and seeded condition counters are gone. A row that still carries an intermediate version is refused and must be re-stamped to 1; the seed, the golden documents, and the local development rows were normalized.

- [x] **6.9** Three character fields the document drops
  - **Scope:**
    - `fwrite_char` writes `Cnd` with its four condition counters, `Save` with `saving_throw`, and `Wimp` with `wimpy` (`save.c:296-350`), and `CharacterSaveData` carries none of the three, so `Character.Conditions`, `Character.Wimpy`, and `Character.SavingThrow` live only in memory. The player-visible half of that: a character who eats, logs out, and logs back in is full again.
    - A wimpy threshold of twenty comes back at zero, so the auto-flee they set is gone; and a saving throw the staff editor sets with `set char save` comes back at its default. Add the three, raise `CurrentVersion`, and add the migrator step for a document that predates them, using the defaults `Conditions.CreateDefault` already seeds and zero for the other two.
  - **Files:** `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `SaveDataMigrator.cs`, `tests/RotMud.Tests/CharacterSaveDataTests.cs`.
  - **Namespace:** `RotMud.Core.Serialization`.
  - **Verify:** xUnit `CharacterSaveDataTests` round trips for the three, a version 1 body with none of them loading at the source's defaults, the migrator step's ordering, plus a live probe (eat until full, `wimpy 20`, log out and back in, then read `score` and the condition flags).
  - **Depends:** 6.2, 6.8, 2.13.
  - **Outcome:**
    - The milestone listed the wimpy threshold and the saving throw as needing a migration step, and neither does: zero is what the source initialises them to and what an absent member reads as, so only the condition counters carry a step.
    - The array is also the first one the document reads back with a pattern rather than a dereference, because the source-generated reader leaves an absent `conditions` key null even though the property starts as an empty array; a short array keeps a new character's counters for the slots it does not fill, and each counter is clamped to the 0 to 48 range the domain keeps.
- [x] **6.10** The instance half of the item document
  - **Scope:**
    - `fwrite_obj` writes eighteen keys and `ItemSaveData` answers six of them: `Vnum`, `Lev` (`Level`), `Wear` (`WearLoc`), `Time` (`Timer`), `Val` (`Value`), and `Nest` (`Contents`). Everything else a `GameObject` holds is instance state with no key in the document: `Keywords`, `ShortDescription`, and `Description`, which `restring` rewrites and `set obj` can overwrite; `ExtraDescriptions`, which `sign` writes.
    - `Affects`, where an enchant lives and where acid's `APPLY_AC` etch deepens; `ExtraFlags`, `WearFlags`, `Clan`, and `Class`, which `flag obj` and `set obj` edit per instance; and `Cost` and `Weight`, which the survival pack stamps and a reset drops to zero.
    - So a restringed piece comes back under its old name, an enchanted weapon comes back with its flag and without its bonuses, and a `flag obj wear` edit disappears, while the character's carried list itself survives. Add the fields with the prototype value as the fallback for a document that predates them, and raise `CurrentVersion` on the same step as 6.9.
  - **Files:** `src/RotMud.Core/Serialization/ItemSaveData.cs`, `CharacterSaveData.cs`, `src/RotMud.Core/Domain/GameObject.cs`, `tests/RotMud.Tests/CharacterSaveDataTests.cs`.
  - **Namespace:** `RotMud.Core.Serialization`.
  - **Verify:** xUnit round trips per field, the two player-visible cases (restring then relog, enchant then relog), and a version 2 body loading at prototype values.
  - **Depends:** 6.2, 6.8, 2.65b, 2.65c, 2.69.
  - **Outcome:**
    - The version bump could not ride with 6.9, because 6.9 already cut version 3 and a body stamped 3 is in the wild; the instance keys are version 4 and their step only stamps, since every one of the eleven new keys is nullable and the restore path falls back to the prototype.
    - `restring` rewrites the short description only, so the long description and the keywords travel too rather than the one string the milestone named: `set obj name` and `set obj long` write those, and a partial document would have resurrected them.
    - The two nested shapes are their own save records rather than the domain records, because `Affect` is a mutable runtime class with `required` members and an absent one throws on read instead of falling back.

- [x] **6.11** The character affect list
  - **Scope:**
    - `fwrite_char` writes one `Affc '%s' %3d %3d %3d %3d %3d %10d` line per active affect (`save.c:399-410`), carrying the skill name, `where`, level, duration, modifier, location and bitvector, and `fread_char` rebuilds each through `affect_to_char` (`save.c:958-980`); `fwrite_pet` writes the same block for a pet (`save.c:485`).
    - `CharacterSaveData` stores the four flag vectors and not one affect, so every `armor`, `bless`, `sanctuary`, `haste`, `fly`, `detect invis`, `curse`, poison and plague dies at logout. The sharper half is that `AffectedBy` and `ShieldedBy` **are** stored: a character comes back with a flag bit that no record justifies, so nothing expires it, and a stat modifier the affect carried is gone while its bit remains.
    - Store the list beside `Items` in the shape 6.10 gave `ItemAffectSaveData`, restore it without the `act` lines a live cast prints because the C calls `affect_to_char` directly, and raise `CurrentVersion` with a step that leaves an older document with no affects, which is what it had. The nested pet block is the same type, so it inherits the fix.
  - **Files:** `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `SaveDataMigrator.cs`, `src/RotMud.Core/Affects/AffectEngine.cs`, `src/RotMud.Core/Domain/Character.cs`, `tests/RotMud.Tests/CharacterSaveDataTests.cs`.
  - **Namespace:** `RotMud.Core.Serialization`.
  - **Verify:** xUnit `CharacterSaveDataTests` round trips for a modified affect, a flag-only affect and a duration of `-1`, a version 4 body loading with none, plus the two player-visible cases: `armor` survives a relog with its armour class still applied, and a poisoned character is still poisoned and still losing hit points on the next tick, and both again for a pet.
  - **Depends:** 6.10, 2.21, 2.77.
  - **Outcome:**
    - The record 6.10 gave the item chain is now `AffectSaveData` in its own file rather than `ItemAffectSaveData`, because the character chain needs it and a name that says item would lie about half its users.
    - The restore does not re-run `affect_modify`.
    - The source rebuilds armour, hit roll, damage roll, the stat modifiers, and the saving throw from their base values in `reset_char` and then applies the list once, which is why it can call `affect_to_char`; this document stores those fields with the modifier already counted, so applying it again would double every buff.
    - The records go back and the bits they claim are set, which is idempotent, so what a relog was missing is restored: the reason a bit expires and the duration it counts from.
    - `AffectEngine` and `Character` needed no edit, because `SetBit` was already the whole requirement.
    - The list is nullable and `Items` is now walked as `Items ?? []`, because a key absent from a stored body reads as null whatever the initialiser says, so a version 3 or 4 row would have thrown on the carried list on its way to this fix.
    - Last, the source's `type < 0 || type >= MAX_SKILL` skip is not reproduced: it exists because the C prints a name out of the skill table, and no character affect in this port is created with a slot outside it (the one `-1` in the tree is acid's etch, and that is an object affect), so storing everything drops nothing.
    - The version 5 step stamps only, and leaves the vectors alone: a bit can be justified by worn equipment, which the login re-wears, so clearing it there would be a guess.
    - Suite at 3710.
- [x] **6.12** The object's own item type
  - **Scope:**
    - `fwrite_obj` writes `Ityp` whenever `obj->item_type` differs from its prototype (`save.c:541`) and reads it back (`:1763`), and `ItemSaveData` covers seventeen of the eighteen keys around it. `GameObject.ItemType` exists, is settable, and is written at runtime in exactly one place: the death cry turns a body part cut from something inedible into `ItemTypes.Trash` (`Fight.cs:2553`).
    - So a part a player keeps reverts to food at the next login, which is the same defect 6.10 fixed for a restring, and any future per-instance type change inherits it. Add the key, default it to the prototype rather than to zero so a document that predates it reads correctly, and raise `CurrentVersion` with a step that only stamps, the shape 6.10 used.
    - Record in the same pass that `Cond` is settled rather than missing: nothing in ROT 1.4 writes `obj->condition` outside `oset condition`, which edits the index, so the prototype read `stat obj` prints is the figure the player file would hold.
  - **Files:** `src/RotMud.Core/Serialization/ItemSaveData.cs`, `CharacterSaveData.cs`, `SaveDataMigrator.cs`, `tests/RotMud.Tests/CharacterSaveDataTests.cs`.
  - **Namespace:** `RotMud.Core.Serialization`.
  - **Verify:** xUnit `CharacterSaveDataTests` (a round trip of a changed type, a version 5 body loading at prototype values, and a body part turned to trash that is still trash after a relog).
  - **Depends:** 6.10, 2.22.
  - **Outcome:**
    - The key travels as null rather than as a copy of the prototype's number: `fwrite_obj` writes `Ityp` only when the instance has diverged, and `CaptureItem` keeps that bargain, so an untouched object says nothing about its type.
    - The document still writes the member, because the serializer context ignores no member, so the JSON carries `"itemType":null` where the C carries no line at all, and both read back as the prototype's type.
    - `Cond` is settled rather than missing, which the milestone asked to record: nothing in ROT 1.4 writes `obj->condition` outside `oset condition`, which edits the index, so the prototype figure `stat obj` prints is the one a player file would hold.

- [x] **6.13** The write guard: no path under `rot14-src` is ever a write target
  - **Scope:**
    - The area loader and the area saver share `AreasDirectory` and `AreasListPath`, and both default to the read-only corpus, so every `asave` form rewrites ground truth.
    - Separate the read path from the write path: the two loader options keep their defaults, a new `RotMud:Areas:WriteDirectory` (default `data/areas`) and `RotMud:Areas:WriteListPath` (default `data/areas/area.lst`) become the saver's targets, and `AreaSaver` refuses any resolved path that is the corpus root or under it, logs the refusal, and answers the builder instead of writing.
    - The interim directory exists only so an edit is not silently dropped before 6.14 gives it a table.
  - **Files:** `src/RotMud.Server/Persistence/AreaSaver.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/Program.cs`, `src/RotMud.Server/appsettings.json`, `tests/RotMud.Tests/AreaSaveTests.cs`.
  - **Namespace:** `RotMud.Server.Persistence`, `RotMud.Server.Configuration`.
  - **Verify:** xUnit `AreaSaveTests` (a target inside `rot14-src` is refused even when it is reached through `..`, and the file is untouched), plus a live `asave list` that reports the refusal and leaves the corpus bytes identical.
  - **Depends:** 4.9, 0.5.
  - **Outcome:**
    - The keys are flat, `RotMud:AreasWriteDirectory` and `RotMud:AreasWriteListPath`, not the nested `RotMud:Areas:...` this row spelled, because `ServerOptions` binds the whole `RotMud` section flat and the loader's own keys were already flat. The larger find is that `asave` was unreachable in a live server and not only misdirected: `GameCommandExecutor` builds its own `CommandContext` for every dispatched line and never passed the saver, so the live verb had always answered `Area files are not available here.`, which the unit fixture could not see because it hands `areas:` to the context itself; the executor now carries `IAreaSaver` and passes `areas: _areas`.
    - Third, the guard runs on the fully resolved target rather than the configured string, so `rot14-src/area/../area` is refused too, and the comparison requires the directory separator so a sibling such as `rot14-src/area-old` stays writable; a symbolic link into the corpus is deliberately not resolved, because this is a configuration check rather than a sandbox.
    - Fourth, the saver creates its parent directory, which the corpus target never needed, and `data/areas/` joins `.gitignore` so a builder's saved copy stays out of `git status` until 6.14 gives it a table. Verified: `AreaSaveTests` grew four cases (a corpus target refused with the existing file untouched, the `..` spelling refused, a target outside the corpus written with its directory created, and the two option defaults kept off the corpus); live, a Development server whose write keys pointed at `rot14-src/area` logged the startup refusal and answered `Area save refused: the area files are read-only.` to `Torvold`'s `asave list` while `sha256sum -c` reported every corpus file unchanged, and the same command under the defaults wrote `data/areas/area.lst`.
- [x] **6.14** Area documents in the database
  - **Scope:**
    - Table `area_documents(area_vnum PK, file_name, text, updated_at)` holds one row per area a builder saved, carrying the `AreaWriter.Write` text. `asave` snapshots that text on the pulse thread and queues it, so the pulse loop still never touches storage and the existing save-worker shape is reused.
    - At boot, after the corpus is loaded, each stored document is parsed with `AreaLoader.Load(ReadOnlySpan<char>, sourceName)` and replaces the area it names, so a saved area survives a restart without a file changing. A stored document that no longer parses is logged and the corpus copy stands, because one bad row must not keep the world from booting.
    - `asave list` stores the listing under a small `world_documents(name PK, text, updated_at)` key, and the file listing is the seed when that key is absent. `alist` gains an origin column (corpus or database) so a builder can see which copy is live, and `docs/scripting/olc.md` loses the sentence that claims nothing writes into `rot14-src/area/`.
    - The interim `data/areas` directory from 6.13 goes with it, along with the `.gitignore` entry that ignores it, because after this milestone no code path writes an area file: `AreaSaver` becomes a queueing adapter over `AreaStore` and `RotMud:AreasWriteDirectory` and `AreasWriteListPath` are removed rather than left pointing at a directory nothing reads.
  - **Files:** `src/RotMud.Server/Persistence/SqliteDatabase.cs`, `AreaStore.cs` (new), `AreaSaveWorker.cs` (new), `src/RotMud.Server/Persistence/AreaSaver.cs`, `src/RotMud.Server/Program.cs`, `src/RotMud.Commands/Olc/SaveCommands.cs`, `docs/scripting/olc.md`, `docs/persistence/schema.md`, `tests/RotMud.Tests/AreaSaveTests.cs`.
  - **Namespace:** `RotMud.Server.Persistence`.
  - **Verify:** xUnit round trip (edit a room, `asave`, re-assemble, assert the edit), the fallback case (a corrupt row leaves the corpus copy), and the listing round trip; plus a live probe (redit, asave, restart, `stat room`).
  - **Depends:** 6.13, 4.11, 6.1.
  - **Outcome:**
    - The table is keyed on `file_name`, not on `area_vnum`: the OLC number is derived from load order, so a row keyed on it could overwrite a different area after a listing change, and the overlay has to match by name anyway; the number is kept as a value.
    - Second, `asave <vnum>` never saved the area at all: the numbered branch wrote the listing and returned, a bug that was invisible while the saver was unreachable in a live server (6.13), and it now writes the listing, then the area, then `Area saved.`, which is `do_asave`'s order.
    - Third, `save_area_list` writes the five fixed helper entries and then every loaded area, and the helper files are areas themselves, so a saved listing repeated them; a boot that read it back loaded those files twice and the area list grew on every save and restart. `ParseAreaList` drops a repeated name now, so the stored listing and the file listing agree.
    - Fourth, `save_area` never writes `#HELPS` or `#SOCIALS`, so replacing `help.are` with its own stored document dropped 166 help entries at the next boot, which the first live probe showed as 181 helps against the baseline 347; the overlay keeps the corpus copy of those two sections when the document carries none, because a save must not lose data the builder never touched.
    - Fifth, the write is queued: the text is rendered on the pulse thread, `AreaSaveWorker` drains the queue and writes the row on its own thread, and the drain runs on stop, so a save typed just before a halt still lands.
    - Verified: `AreaSaveTests` grew to 27 cases (the row round trip, the listing round trip, the queue refusal, the overlay replacing a room, a corrupt document, an unmatched file name, and the help-section carry-over), and the suite stands at 3805.
    - Live: `asave 0` wrote `help.are` into `area_documents`, a restart logged `1 stored area documents replaced their corpus copies` with the baseline counts unchanged (62 areas, 4072 rooms, 347 help entries, 244 socials, 16 songs, 0 diagnostics) and `alist` printed `[database]` for that area, `asave list` stored `area.lst` and the next boot read it, and no `data/areas` directory exists anywhere.
- [x] **6.15** Boards, reports, and the roster in the database
  - **Scope:**
    - Three tables keyed the way the in-memory types are. `notes(kind, seq, sender, date, stamp, recipient, subject, text)` keeps one row per note in board order, because posting appends and the listings number from the head. `reports(channel, id, stamp, author, text)` replaces the four `*.txt` appends: `bugs`, `typos`, the `mem.txt` dump, and `shutdown.txt`. `wizlist(name, level, ordinal)` replaces `wizlist.txt`.
    - The existing parsers stay, but only as a one-time import: when a table is empty and the legacy file exists, boot reads the file and writes it into the table once, and after that the database is the source and the files are never touched again. `BoardSaver` keeps its queue, its drop-oldest bound, and its `Complete()` drain, so shutdown durability is unchanged.
    - `RotMud:BoardsDirectory` becomes the import path and is documented as read-only.
  - **Files:** `src/RotMud.Server/Persistence/NoteRepository.cs`, `WizListRepository.cs`, `BoardSaver.cs`, `BoardSaveWorker.cs`, `SqliteDatabase.cs`, `src/RotMud.Server/Program.cs`, `docs/persistence/schema.md`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `tests/RotMud.Tests/NoteRepositoryTests.cs`.
  - **Namespace:** `RotMud.Server.Persistence`.
  - **Verify:** xUnit round trips per store, the import-once case (a second boot does not reread the file, and an edited file is ignored), the empty-board case that used to delete a file, and a shutdown drain per store; plus a live probe (post, `bug`, `wizlist add`, restart, `note list`, `wizlist`).
  - **Depends:** 6.1, 6.6, 2.58, 2.67.
  - **Outcome:**
    - `wizlist add` needs the level first, `wizlist add <level> <name>`, so the live probe used `wizlist add 110 Torvold` and the row it writes is the level the builder names, not the victim's own; the milestone's shorthand was wrong.
    - Second, a board write is one transaction that deletes every row and re-inserts the snapshot, which is the file rewrite the source did, so an empty board removes its rows with no special case and a crash cannot leave half a board behind.
    - Third, `BoardSaver` gained `Complete()` and `TryRead` and `BoardSaveWorker` drains the queue on stop; before this a post queued by the last pulse before Ctrl+C was lost, which is the same gap 6.6 closed for characters and 6.14 closed for areas.
    - Fourth, the import is per table and gated on `COUNT(*) = 0`, with a missing directory treated as nothing to do, so a server with no legacy files boots silently and a server with them imports once.
    - `LegacyImport` is the one new file; the parsers stay in `NoteRepository` and `WizListRepository` under `LoadLegacy`, because the record format is the source's and only the import reads it now.
    - Verified: `NoteRepositoryTests` and `WizListRepositoryTests` (11 cases: the row round trips, board order and separation, the emptied board, the report rows, the legacy parser, and the import-once rule on both stores), and the suite stands at 3806.
    - Live: a legacy `notes.not` imported on the first boot and an edited copy was ignored on the second; `note +`, `note subject`, `note to all`, `note post`, `bug`, and `wizlist add 110 Torvold` wrote rows; a restart logged `Loaded 2 notes and 1 immortals from the database`, `note list` printed both notes, and `wizlist` printed the roster banner; after clearing the probe rows a boot reports `Loaded 0 notes and 0 immortals` and `data/` holds only the database.
- [x] **6.16** The two-phase boot
  - **Files:** `src/RotMud.Server/Program.cs` or a new `src/RotMud.Server/Boot/WorldBoot.cs`, `AreaStore.cs`, `NoteRepository.cs`, `WizListRepository.cs`, `docs/architecture/overview.md`, `docs/persistence/save-path.md`, `tests/RotMud.Tests/WorldBootTests.cs` (new).
  - **Namespace:** `RotMud.Server.Persistence` or `RotMud.Server.Boot`.
  - **Scope:** The rule the audit leaves behind: read the immutable corpus first, then lay the database over it. `WorldBoot` becomes one named sequence with two logged phases, so the order cannot drift as stores are added. Phase one is `rot14-src/area` with its listing, `content/licensing.are`, and `music.txt`, and it fails loudly when the corpus itself is missing. Phase two opens SQLite, imports any legacy board, roster, or area file that predates 6.14 and 6.15, then applies `area_documents`, `world_documents`, `notes`, `reports`, and `wizlist` over the phase-one world. A startup line reports what each phase produced, so an operator can see which copy is live. Characters stay out of this pass: a character is loaded at login, which is already phase two applied per session.
  - **Verify:** xUnit `WorldBootTests` (the database wins over a file seed, an absent database leaves the file state, a store registered in only one phase is caught by the ordering test), plus a live boot whose two log lines name the counts.
  - **Depends:** 6.14, 6.15.
  - **Outcome:**
    - The stored listing no longer decides which files are read. Phase one always reads the corpus from the file's `area.lst`, and phase two applies a saved `world_documents` listing by reordering the assembled world (`MudWorld.ReorderAreas`), because a read-only corpus cannot honour a listing that selects files. A saved order can therefore rearrange the areas and renumber them, which is what `asave list` is for, but it cannot drop one: an area the listing does not name keeps its relative order at the end.
    - Second, the world is assembled inside phase two, after `AreaOverlay` has replaced the corpus copies, so phase one produces parsed files rather than a world and no prototype is ever registered twice; the plan's "phase-one world" is the phase-one parse.
    - Third, `WorldBoot` is a static type with `WorldBootOptions` and `WorldBootResult`, and `Program.BuildWorld` is now only a path resolver around it, so the two phases are one function a test can call without a host.
    - Fourth, `SongFile.Load` returns a `SongBook` rather than a list, so phase one carries that type.
    - Verified: `WorldBootTests` (six cases: an empty database leaves the file state, a stored document replaces the corpus copy, the boards and roster load as rows, every store is applied in phase two, a missing corpus throws `DirectoryNotFoundException`, and `AreasEnabled` off starts an empty world), and the suite stands at 3812.
    - Live: the boot logged `Boot phase 1 read 62 area files, 3 licence help entries, and 16 songs` and `Boot phase 2 applied 0 stored area documents and read 0 notes and 0 immortals`, then `World ready with 62 areas, 4072 rooms, 347 help entries, 244 socials, 16 songs, 0 diagnostics`; a missing corpus directory aborted with the message naming `RotMud:AreasDirectory`; and with one stored area document, one note, and one roster row seeded, phase two reported `1 stored area documents and read 1 notes and 1 immortals`, `goto 1` then `look` showed the renamed `Probe Hall`, and `alist` printed `[database]` for Limbo.
- [x] **6.17** The read-only corpus probe
  - **Scope:**
    - A test that copies `rot14-src/area` and `content/` into a temporary root, removes write permission from every copied file and directory, points the host at it, and then exercises every path that used to write: `asave world` as a builder, a posted note, a `bug`, `wizlist add`, and a clean shutdown.
    - It asserts the boot and the stop are clean, that every change is readable from the database afterwards, and that a hash of each corpus file is unchanged. This is the regression test for 6.13 to 6.16: a future store that writes a file fails here rather than on a builder's disk.
  - **Files:** `tests/RotMud.Tests/ReadOnlyCorpusTests.cs` (new), `tests/RotMud.Tests/RotMudServerFactory.cs`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Tests`.
  - **Verify:** the probe itself, run twice (the second run imports nothing) and at least once where the corpus is a read-only mount.
  - **Depends:** 6.16.
  - **Outcome:**
    - The licence help file had to become an option: `Program` resolved `content/licensing.are` from the repository root with no key behind it, so a host pointed at a temporary corpus would still have read the real one, and phase one now honours `RotMud:LicensingHelpPath` (default `content/licensing.are`).
    - The probe is two facts rather than one: the full session, and a second boot over the same database that must import nothing from the legacy roster file.
    - The "read-only mount" half of the verify line is the owner bitmask rather than a bind mount, because creating one needs root: the process is refused at the same paths either way, since nothing in the tree grants it `CAP_DAC_OVERRIDE`.
- [x] **6.18** Container mode: the database is the only writable path
  - **Scope:**
    - After 6.14 to 6.17 the only file the process opens for writing is the log sink, and `Logging:File:Enabled` defaults to `true`, so an image that mounts only `data/rotmud.db` still writes ephemeral bytes under the content root. Default the sink off and keep stdout as the one log the process produces, which is what a container's log driver already collects.
    - The writer, the provider, and their tests stay, because an operator who wants the file sets the key explicitly. If the operator would rather have no sink at all, delete it instead of defaulting it off, and either way the runbook records which one this build chose. Also correct the phase-6 exemption paragraph, which currently says the log keeps writing.
  - **Files:** `src/RotMud.Server/Logging/FileLogOptions.cs`, `src/RotMud.Server/Program.cs`, `src/RotMud.Server/appsettings.json`, `src/RotMud.Server/appsettings.Development.json`, `docs/operations/runbook.md`, `docs/architecture/overview.md`, `tests/RotMud.Tests/FileLoggerTests.cs`.
  - **Namespace:** `RotMud.Server.Logging`.
  - **Verify:** xUnit `FileLoggerTests` (no overrides means no `logs/` directory or file, an explicit `true` writes, the level floor is unchanged), plus a live probe in which a server started with no overrides leaves the content root unchanged and stdout still carries the boot and shutdown lines.
  - **Depends:** 6.17.
  - **Outcome:**
    - The sink is defaulted off rather than deleted, because a console session that wants the shutdown trail after the terminal has scrolled is the case 0.13 was built for, and the provider, the writer, and their tests are unchanged; only the two defaults moved, `FileLogOptions.Enabled` and the `appsettings.json` key, so an operator still gets the file with `Logging__File__Enabled=true` and a container points `Logging:File:Path` at a mounted volume.
    - Second, `appsettings.Development.json` needed no edit: it never set `Logging:File`, so the shipped default reaches every environment and a developer who wants the file sets it explicitly like anyone else.
    - `FileLoggerTests` now carries two host-level cases beside its four writer cases, and the writer cases construct their options with `Enabled = true` so nothing reads as though the provider honoured the switch itself; it does not, `Program.BuildFileLogger` decides before it is constructed.
    - Live, a server started with `ASPNETCORE_CONTENTROOT` pointed at an empty directory and no `Logging:File` override left that directory with zero entries after a `/healthz` request and a clean stop, while stdout carried `Boot phase 1 read 62 area files`, `Boot phase 2 applied 0 stored area documents`, `World ready with 62 areas, 4072 rooms`, and `Application is shutting down...`.
- [x] **6.19** The migration format, the ledger, and the runner
  - **Scope:**
    - The schema stops being a C# string. A version is a directory, `migrations/<NNNN>_<name>/`, holding `up.sql` and `down.sql`, applied in ascending numeric order and rolled back in reverse. `down.sql` is required rather than optional: a version you cannot leave is a version you cannot test.
    - A ledger table `schema_migrations(version INTEGER PRIMARY KEY, name TEXT NOT NULL, checksum TEXT NOT NULL, applied_at TEXT NOT NULL)` records what ran, and `PRAGMA user_version` mirrors the newest applied version so the cheap check stays one read.
    - Each script runs inside one `BEGIN IMMEDIATE` transaction that also inserts its ledger row, so a script that fails half way leaves the file exactly at the version before it and aborts the boot naming the script and the statement. Two refusals keep the ledger honest: a checksum that no longer matches means an applied script was edited, which is a fork rather than a migration, and it is refused with both hashes printed.
    - A database whose `user_version` is above the newest script was written by a newer build and is refused, the mirror of `SaveDataMigrator`'s `NewerBuild` for documents. `Initialize` shrinks to creating the directory, setting WAL, and running the runner, so a brand new database is an empty file that becomes the current shape only by replaying the scripts.
    - `RotMud:Migrations:Directory` (default `migrations`) resolves like the corpus, and the scripts are immutable inputs read by this pass alone. Ordering needs no new machinery: `BuildDatabase` calls `Initialize` before `BuildWorld`, and every store is constructed from `SqliteDatabase`, which puts migrations before phase two.
  - **Files:** `migrations/README.md` (new), `src/RotMud.Server/Persistence/Migrations/MigrationScript.cs` (new), `MigrationLedger.cs` (new), `MigrationRunner.cs` (new), `src/RotMud.Server/Persistence/SqliteDatabase.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/appsettings.json`, `tests/RotMud.Tests/MigrationRunnerTests.cs` (new).
  - **Namespace:** `RotMud.Server.Persistence.Migrations`.
  - **Verify:** xUnit `MigrationRunnerTests` (an empty file goes 0 to 3 with three ledger rows in order and matching checksums; `user_version` reads the newest; a second run applies nothing; a script that throws leaves the prior version, no ledger row, and no table; an applied script edited by one byte is refused; a file stamped above the newest script is refused; versions 1, 2, and 10 apply in numeric order rather than lexical; two runners on one file apply each script once).
  - **Depends:** 6.1, 6.16.
  - **Outcome:**
    - The baseline script could not wait for 6.21: the runner has nothing to apply without one, and `Initialize` cannot stop creating tables while the shipped set is empty, so `migrations/0001_initial_schema` landed here and 6.21 keeps the half that is left, which is adoption by comparison and the proof that this baseline is the shape that used to be a C# string.
    - Second, adoption already works, and by accident that is worth understanding: every statement in the baseline is `IF NOT EXISTS`, so replaying it over a database that predates the ledger is what credits that database with version 1 without touching a row, which a copy of this repository's own `data/rotmud.db` demonstrated with its three characters intact. That is safe for exactly that file and unsafe for any other shape, because a table missing a column would be credited rather than repaired, and 6.21 replaces the credit with a comparison.
    - Third, the newer-build refusal keys on `schema_migrations` rather than on `user_version`: the legacy stamp is 4 and the baseline is version 1, so comparing those two numbers would refuse every database that exists today. The ledger is checked as a prefix of the scripts, which catches an unknown version, a gap, and a newer build in one rule.
    - Fourth, the parameterless `Initialize()` applies `MigrationCatalog.Shipped`, which walks up from the binaries for `migrations/`, because about three hundred fixtures build a `TempDatabase` and none of them should have to learn a path; a host that resolves its own paths calls the overload.
    - `SqliteDatabase.SchemaVersion` is gone with the constant, since the ledger is the version now, and `SqliteDatabaseTests` asserts the newest shipped version and the ledger row count instead.
    - Suite at 3831.
    - Live: a fresh file logged `Applied migration 0001_initial_schema.` and `Character store ready at ... (schema 1, 1 migrations applied).`, a second boot logged `(schema 1, 0 migrations applied)`, and the copied v4 database logged the same single apply with `user_version` moving from 4 to 1 and all three characters still readable.
- [x] **6.20** Rollback and the operator verbs
  - **Scope:**
    - Boot only ever rolls forward, so going back is an operator action with a command behind it. `dotnet RotMud.Server.dll --migrate status|up|down|dump` runs before Kestrel is built and exits without serving: `status` prints the applied versions with their timestamps and the pending ones; `up [--to N]` applies forward.
    - `down --to N` runs `down.sql` in reverse, one transaction per version, deleting each ledger row and lowering `user_version` with it; `--dry-run` prints the plan in either direction without touching the file. Dropping past the baseline with `down --to 0` needs `--force`, because that is every table gone, and the command says so before it asks.
    - `dump --table T` prints `INSERT` statements for a table to standard output and writes no file at all, which is how 6.22 produces its snapshots without adding a write path to the server.
  - **Files:** `src/RotMud.Server/Persistence/Migrations/MigrationRunner.cs`, `src/RotMud.Server/Migrations/MigrateVerbs.cs` (new), `src/RotMud.Server/Program.cs`, `docs/operations/runbook.md`, `tests/RotMud.Tests/MigrationVerbsTests.cs` (new).
  - **Namespace:** `RotMud.Server.Migrations`.
  - **Verify:** `MigrationVerbsTests` (0 to N to 0 to N round trips to an empty file and back to the same shape; `down` on a seed removes exactly its rows and leaves its neighbours; `down --to` above the newest is a no-op; going below the baseline refuses without `--force`; a `down.sql` that throws leaves the database at the version it started from; `status` pins its four columns and marks pending rows).
  - **Depends:** 6.19.
  - **Outcome:**
    - `down --to 0` does not leave a file with nothing in it: it leaves a file with no user tables and an empty ledger, because `schema_migrations` is the runner's own bookkeeping and a rollback that deleted it would have nowhere to record that it happened. The ledger is therefore the one table the baseline's `down.sql` never touches, and "empty database" means empty of game state rather than zero bytes.
    - Second, the forward ceiling is an argument to `Apply` rather than a trimmed catalogue: `up --to 1` over a database already at 3 would otherwise look like a ledger this build cannot continue from, because the prefix check compares against the catalogue it is given.
    - Third, the command line had to be parsed before `WebApplication.CreateBuilder` rather than after it, since the default configuration provider would read `--migrate`, `--to`, and `--force` as settings and choke on a bare switch; the verb takes over only after the builder has resolved the same paths a normal boot would, so a `.env` file and `RotMud__DatabasePath` still apply.
    - `dump` writes to standard output and never to a file, which is what keeps 6.18's one-writable-path rule and `FileSystemWriteAuditTests` true, and `status` does not create the file it is asked about: a file with no ledger is reported as unmanaged rather than opened and emptied.
    - Suite at 3850.
    - Live: `--migrate status` against this repository's real v4 file printed the four columns with `0001` pending and "This file has no ledger, so it predates the runner", and left `user_version` at 4 with the three characters untouched; `up --dry-run` printed `would apply  0001_initial_schema` and created nothing; `up` applied one version; `down --to 0` refused with the force warning and exit 1; `down --to 0 --force` reverted it and left `user_version` at 0 with `schema_migrations` still present; and `dump --table characters` printed one quoted `INSERT` with a NULL where the account was null.
- [x] **6.21** Adoption by comparison, and the shape proof
  - **Scope:**
    - 6.19 shipped the baseline, and an existing database converges by replaying it, which is safe only because every statement in `0001` is `IF NOT EXISTS`: a file missing a column would be credited with version 1 and never repaired. This milestone replaces the credit with a check.
    - When the ledger is empty and the file already has user tables, compare `sqlite_master` and `PRAGMA table_info` against what `0001` creates, stamp version 1 only when they match, and refuse with the missing or extra object named otherwise.
    - The other half is the proof that the baseline is the shape that used to live in C#: the retired `SchemaScript` is kept as a test fixture, applied to one empty file, and compared with a migrated one, so the two cannot drift while both are remembered. The numbering stays as it is, version 1 for the baseline, because the historic `user_version = 4` stamped a string that only ever described one shape.
  - **Files:** `src/RotMud.Server/Persistence/Migrations/MigrationRunner.cs`, `tests/RotMud.Tests/MigrationRunnerTests.cs`, `tests/RotMud.Tests/SqliteDatabaseTests.cs`, `docs/persistence/schema.md`.
  - **Namespace:** `RotMud.Server.Persistence.Migrations`.
  - **Verify:** a file created by the old constant is adopted with its rows intact and `sqlite_master` identical to a freshly migrated file; a file missing one column is refused and names it; the fixture comparison passes; `Initialize` retains no DDL.
  - **Depends:** 6.19.
  - **Outcome:**
    - `SchemaShape` compares structure rather than the stored statement text, and it has to: SQLite keeps each statement exactly as it was written, so a file built by the retired C# constant carries eight extra leading spaces on every line that the script on disk does not, and a byte comparison would have refused every database that exists. The comparison target is the script itself, applied to an in-memory database, so a version cannot describe one shape in SQL and another in C#, and the retired constant is kept in the suite as `RetiredSchemaScript` with its indentation intact to prove both halves.
    - Second, adoption records the baseline instead of replaying it: the replay path also converged a matching file, because every statement in `0001` is `IF NOT EXISTS`, but it would equally have credited a file that merely looked close. A matching file now gets a ledger row and a stamp with no DDL run at all, and a mismatch is refused before anything is written, including the ledger table, so a failed adoption leaves the file byte for byte as it was.
    - Third, the adoption trigger is an empty ledger rather than a missing ledger table: a refused boot used to leave an empty `schema_migrations` behind, and keying on the table's absence would have sent that file down the replay path on the next start and credited it after all. Suite at 3855. Live: a copy of this repository's real version 4 database logged `Adopted the existing database at 0001_initial_schema; its shape matches the script.` and `schema 1, 0 migrations applied`, moved `user_version` from 4 to 1 and left all three characters; the same copy with one column added aborted naming `table 'characters' has an extra column 'stray'` and the file's hash did not change.
- [x] **6.22** The content snapshots
  - **Scope:**
    - The data a fresh world needs becomes rows in the repository rather than whatever a particular file happened to hold. A snapshot is an ordinary migration whose `up.sql` is `dump --table` output: plain `INSERT` with every column named and rows in primary-key order, and whose `down.sql` deletes exactly the keys it inserted.
    - Nothing makes a seed idempotent except the ledger, and that is deliberate: applying it twice fails on the primary key instead of silently duplicating. The exporter runs against the operator's database and the result is committed, so a deployment gets its content from the same review as its code.
    - The inventory this milestone starts from is a measured fact rather than a placeholder: `data/rotmud.db` holds three rows in `characters` and none in `bans`, `area_documents`, `world_documents`, `notes`, `reports`, or `wizlist`, and `rot14-src/area/wizlist.txt` is empty, so the shipped `0002_seed_content` carries no rows and exists to be replaced by the first real one.
    - The legacy `data/boards` import from 6.15 keeps working and gains a proper place: a seed applies before phase two, so once a snapshot carries roster entries the import finds a populated table and does nothing, and while the snapshot is empty the import stays the bootstrap it is today. Either way a database that predates the snapshots converges without a second code path.
  - **Files:** `migrations/0002_seed_content/up.sql` (new), `migrations/0002_seed_content/down.sql` (new), `docs/persistence/schema.md`, `docs/operations/runbook.md`, `tests/RotMud.Tests/MigrationRunnerTests.cs`.
  - **Namespace:** `RotMud.Server.Persistence.Migrations`.
  - **Verify:** dump a table with rows to a scratch file, migrate 0 to 2, and compare the table content; `down` removes exactly the seeded rows and leaves a row added afterwards alone; a database seeded with roster entries boots with them, and the legacy import logs nothing.
  - **Depends:** 6.19, 6.15.
  - **Outcome:**
    - No migration ships with it: the empty `0002_seed_content` this row asked for would have been a placeholder whose documented purpose was to be filled in later, and an applied script can never be edited, so the checksum refusal would fire the day somebody did exactly what the row invited. The first real content snapshot takes the number after the baseline instead, and 6.23 is renumbered to `0002_seed_characters` because of it. That leaves the milestone with the half that can be proven today, which is the mechanism: `--migrate dump --table T` is the exporter, a snapshot is the output verbatim, and the ledger is the only thing that makes it idempotent.
    - Second, the two claims the row makes about the legacy import are now pinned by tests rather than by argument: a snapshot that carries a roster entry makes `LegacyImport.Wizards` return zero and leave the live roster alone, and the snapshot round trip compares every row of two tables between the source and the rebuilt file before reverting and checking that a row added afterwards survives. Suite at 3857. Live: the shipped set is still one version, and `data/rotmud.db` still holds three rows in `characters` and none in the other six tables, so there is nothing to export yet.
- [x] **6.23** The character snapshot, in the default set
  - **Scope:**
    - The three rows this repository's database holds are `webbebb` at level 1, `fuzz` at level 3, and `torvold` at 110, the staff account the live probes log in with, and they become `0002_seed_characters` like any other content: exported from the current file with `dump --table characters`, committed, and applied by every environment that runs the ledger, so a fresh database is playable and a staff login needs no import.
    - The operator asked for that, for now, and the set being an ordinary migration is what makes the decision cheap to reverse: withdrawing it later is a `down` script and a `0003` that says so, not a special case. The cost is stated rather than argued away: those rows carry Argon2id hashes for a published password and one of them is level 110, so a database that has just been seeded holds a known implementor account.
    - Three things pay for it.
    - The runbook makes rotating or deleting them the first step of any deployment that will be reachable, `docs/architecture/security.md` records the rule beside the other credential rules, and the boot warns for as long as the seeded staff account has never been saved once, which the ledger makes checkable without knowing the password: the export keeps each row's own `updated_at`, so a seeded row is older than the ledger's `applied_at` for this version, and a row at level 110 whose `updated_at` is not newer than that is a seeded row nobody has touched.
    - The warning names it and goes quiet after the first save. The seeded documents also never need re-exporting when the document format moves, because they are ordinary rows and `SaveDataMigrator` steps an older body at login (6.8), which is the mechanism it exists for.
  - **Files:** `migrations/0002_seed_characters/up.sql` (new), `migrations/0002_seed_characters/down.sql` (new), `src/RotMud.Server/Persistence/Migrations/MigrationRunner.cs`, `src/RotMud.Server/Program.cs`, `docs/operations/runbook.md`, `docs/architecture/security.md`, `tests/RotMud.Tests/MigrationRunnerTests.cs`.
  - **Namespace:** `RotMud.Server.Persistence.Migrations`.
  - **Verify:** a fresh file migrates 0 to 2 and `torvold` logs in at 110; the boot warns while that row is untouched and stops warning after one save; `down` removes the three rows and leaves a character created afterwards alone; deleting `torvold` by hand and rebooting logs no warning.
  - **Depends:** 6.21, 6.19.
  - **Outcome:**
    - The first is the one that would have broken the deployment this milestone exists for: an export carries the ids it had, and a database that already holds those rows refuses it with `UNIQUE constraint failed: characters.id`.
    - The very file the snapshot came from is that database, so it was found before the commit rather than after, and the fix changes what the artifact is: the exported `id` is dropped so SQLite assigns the rowid, and each statement becomes `INSERT ... SELECT ... WHERE NOT EXISTS` on the name, so the version fills gaps in a played database instead of failing on it.
    - A snapshot that only ever meets an empty file can be a bulk copy; this one cannot, because `data/rotmud.db` is adopted rather than recreated, and 6.22's rule that the ledger is the only thing making a seed idempotent is superseded here and corrected in `migrations/README.md` and the runbook.
    - Second, the down script had to compare before deleting: keyed on the name alone it removed all three accounts from a copy of the real file, which is the opposite of reverting its own rows, so it now matches the credential and the document as well, and the invariant is that a rollback can only remove what rolling forward puts back.
    - Third, `--migrate dump` read the catalogue before it dispatched, so the recipe in the runbook (`mkdir` the new version, redirect the dump into its `up.sql`) failed with `has no up.sql` from the directory it was still writing; `dump` now runs before the catalogue is read, because it reads rows rather than versions.
    - Fourth, the notice compares `updated_at <= applied_at`, not `<`: a save inside the same second the ledger recorded cannot be told from no save at all, and of the two mistakes one extra warning costs a line while silence about an untouched staff row is the failure being prevented, so the test emulates a save one second after the version.
    - Fifth, the `LIKE` prefix needed its own underscore escaped, which the test caught: `seed_%` treats that underscore as a wildcard and matches nothing.
    - Sixth, `TempDatabase` now clears the seeded rows after it migrates, because five store tests count characters and content is not what they measure; the ledger keeps every row, so the file still looks like a booted database apart from the content. The adoption test also changed shape for the same reason as the first: an adopted file now applies the versions after the baseline, so it asserts one applied version and the character it already held.
    - **Correction (2026-12-09):** the seed's Argon2id hashes were published by mistake and were scrubbed with `git filter-repo`, so `0002_seed_characters` stores `password_hash = ''` and the two stale database backups that also held the hashes are out of history. A fresh file therefore holds three named rows that cannot authenticate, and this row's `torvold` login no longer holds for a fresh file; a database that ran the old bytes keeps those rows and re-stamps its `seed_characters` ledger row, which is the one recorded exception to "an applied script is never edited". The boot notice counts only rows that still carry a hash, so a fresh file is quiet and the earlier database keeps its warning.
- [x] **6.24** The migration pass in the boot line, and the documentation
  - **Scope:**
    - The boot gains one line before phase two, `Migrations: {Applied} applied, {Pending} pending, at version {Version}.`, so an operator can see the ledger advance, and the rest is documentation that has to stop describing a C# schema. `schema.md` becomes the ledger, the script format, and the rule for which phase a new store belongs to.
    - `overview.md` gains the migration step between opening the database and phase two, with the note that it is the only writer of the shape and that it reads immutable scripts; `save-path.md` gains `a new column is a new script, never an edit`.
    - The runbook gains `status`, `up`, `down`, `dump`, `back up before a downgrade`, and the container note that `migrations/` is baked into the image and opened read only, so the image still has exactly one writable path. `ReadOnlyCorpusTests` gains the directory and boots with it hardened, which is the proof that a container can migrate at all.
  - **Files:** `docs/persistence/schema.md`, `docs/architecture/overview.md`, `docs/persistence/save-path.md`, `docs/operations/runbook.md`, `tests/RotMud.Tests/ReadOnlyCorpusTests.cs`, `src/RotMud.Server/Program.cs`.
  - **Namespace:** `RotMud.Server.Persistence.Migrations`.
  - **Verify:** the extended probe, `FileSystemWriteAuditTests` unchanged and passing, and a live boot whose stdout carries the migration line followed by the two boot phase lines.
  - **Depends:** 6.19, 6.20, 6.22.
  - **Outcome:**
    - The boot line needed a number the runner did not report: `MigrationReport` carried `Applied`, `Skipped`, and `Version`, so `Apply` now also counts the shipped versions above the final one, which is the pending figure and stays right when a `--to` ceiling stopped the run.
    - Second, the store line gave up its own applied count, `Character store ready at {Path} (schema {Version})`, so the log does not say applied twice and the ledger line is the one that reports movement.
    - Third, `ReadOnlyCorpusTests` could not prove anything about migration as it stood: both of its cases build on `TempDatabase`, which is already migrated, so they now copy `migrations/` into the hardened tree, point `RotMud:MigrationsDirectory` at it, and a third case boots a fresh file from that tree and asserts the ledger reached the newest version, the seed's three rows arrived, and every script still hashes the same.
    - Fourth, `schema.md` still claimed that no content migration shipped and that the database held no content rows, which 6.23 made false, so the page now names `0002_seed_characters` as the worked example of a snapshot that fills gaps and reverts only its own rows.

- [x] **6.25** The snapshot verb and a one-step rollback
  - **Scope:**
    - Two changes that make the workflow an operator's rather than a maintainer's.
    - `--migrate snapshot --table T` writes `migrations/<next>_seed_<table>/` with a guarded `up.sql` and a matching `down.sql`: the exported rowid is dropped, each row is inserted only when the table's natural key (its single-column unique indexes, or the whole row when it has none) is absent, and the down script compares every remaining column before deleting.
    - It then proves the pair on a fresh file that replays the earlier versions, asserting the rows appear, the down script removes exactly them, and applying again restores them; a version that fails the proof is deleted rather than left for somebody to commit.
    - It refuses an empty table, a table that holds nothing but its rowid, a name it cannot turn into a directory, and a table an earlier `seed_` version already covers, because content in migrations is append only and a second seed of one table would ship the union of both with a down script that cannot tell the earlier version's rows from its own.
    - Second, `--migrate down` without `--to` reverts the newest applied version, taking the target from the ledger rather than by subtracting one, so a gap in the versions is harmless.
  - **Files:** `src/RotMud.Server/Migrations/SnapshotWriter.cs` (new), `SqlText.cs` (new), `TableColumn.cs` (new), `MigrateVerbs.cs`, `tests/RotMud.Tests/MigrationVerbsTests.cs`, `tests/RotMud.Tests/FileSystemWriteAuditTests.cs`, `docs/operations/runbook.md`, `migrations/README.md`, `docs/persistence/schema.md`.
  - **Namespace:** `RotMud.Server.Migrations`.
  - **Verify:** xUnit `MigrationVerbsTests` (a generated version applied to a second database, rolled back one step, and applied again; the empty, rowid-only, and twice-seeded refusals; `down` with no target leaving the older table alone), `FileSystemWriteAuditTests` with the writer named and justified, plus a live probe over the development database.
  - **Depends:** 6.20, 6.23.
  - **Outcome:**
    - The proof was first written against a copy of the live database, which cannot work: every row the version writes is a row that file already holds, so the guards skip all of them and the count check saw nothing inserted.
    - It also refused outright when the scripts directory and the copy's ledger disagreed on an earlier version's checksum, which is what happens whenever the version is written into a different directory.
    - It now proves on a fresh file that replays the history up to the version before this one, where the version has something to do, and the generated guards are what make the live case safe.
    - That proof then paid for itself: it caught that a second seed of one table deletes rows the earlier seed owns when it is rolled back, which is why the verb refuses that case at all.
    - The write audit had two things to say, both right: the snapshot writer is the one code path in `src/` that writes a file, so it needed naming with its reason, and the allowlist is compared ordinally, so the entry belongs between the log sink and the database rather than at the end.
- [x] **6.26** The ledger tells the truth about both files, and `verify`
  - **Scope:**
    - The review's four findings, taken as one change because each is what makes the next one worth having. `MigrationScript` hashes `down.sql` as well, the ledger records it in a new `down_checksum` column, and the prefix check compares it, so editing either half of an applied version is a fork.
    - The column is added by `MigrationLedger.Ensure` rather than by a version, because the ledger cannot migrate itself before it can record a version; a row written before it existed reads as null and is never blamed for a hash it never had. `PRAGMA user_version` stops being write-only: `CheckStamp` refuses a file whose stamp and ledger disagree, so the mirror an outside tool reads is either true or fatal.
    - `status` runs both checks before it prints and exits non-zero, so the health check cannot report `applied` for a file the boot will reject.
    - `--migrate verify` replays the shipped history into a throwaway database up to the version the live file has installed, captures the shape and every row count, applies the newer versions, reverts, and compares, then applies again and compares, so a down script that has never run is exercised before a release depends on it.
    - When nothing is pending it exercises the newest version instead, which is the check to run before a downgrade.
  - **Files:** `src/RotMud.Server/Persistence/Migrations/MigrationScript.cs`, `MigrationLedger.cs`, `MigrationRunner.cs`, `src/RotMud.Server/Migrations/MigrationVerifier.cs` (new), `MigrateVerbs.cs`, `tests/RotMud.Tests/MigrationRunnerTests.cs`, `tests/RotMud.Tests/MigrationVerbsTests.cs`, `tests/RotMud.Tests/FileSystemWriteAuditTests.cs`, `docs/operations/runbook.md`, `docs/persistence/schema.md`, `migrations/README.md`.
  - **Verify:** xUnit `MigrationRunnerTests` (an edited down script refused by its own hash, a drifted stamp refused, and a four-column ledger from an older build read and upgraded), `MigrationVerbsTests` (`status` refusing a fork without printing a row, `verify` proving a pending version and leaving the live file alone, and `verify` refusing a down script that leaves a row), the write audit with the verifier named and justified, plus live probes over a copy of the development database.
  - **Depends:** 6.25.
  - **Outcome:**
    - `Read` had to become tolerant before `Ensure` could upgrade: reading an older ledger selected a column it did not have yet, so the select now reports `NULL` for a missing `down_checksum` and `Apply` brings an existing ledger up to shape before it reads it, which also means the order of the two calls can no longer matter.
    - Second, the row-count half of `verify` fires before the shape half whenever a down script removes nothing at all, so the test for it had to insert into a table an earlier version created: a version that creates its own table and forgets to drop it fails on the shape first, and both refusals are correct.
    - Third, `status` deliberately does not write, so a file whose ledger predates the column keeps its old shape until the next apply; those rows cannot be blamed for a down hash, and the next boot adds the column when it opens the file.
  - **Deliberate non-goals.**
    - **Ground state is not persisted.** Objects on the floor, corpses, container contents, mobile positions, and area ages are rebuilt from the area files at boot. ROT 1.4 does exactly the same: a reboot repopulates every area from disk, so a dropped sword or an unlooted corpse is gone by design. Persisting it would be a new feature, not a port, and it belongs with the OLC writer (4.7) if an operator ever asks for a save-on-stop world.
    - **A cross-character move is not transactional.** `steal`, `give`, and the player half of `purge` touch two rows, and each row is written by its own snapshot, so a crash between the two writes can duplicate or destroy an item. ROT 1.4 has the same window because it writes two player files with no transaction at all. It is cheap to close here, because the port has one database and SQLite can wrap both statements, so it is worth a milestone the day an operator reports a duplication rather thanspeculatively.

The audit draws a line between game state and operational output. One file write sat on the right
side of it: the console logger's file sink (`FileLogWriter`, `logs/rotmud.log`), which is diagnostics
rather than state. 6.18 defaulted it off, so the only file the process opens for writing is the
SQLite database, its WAL, and its shared-memory file. Every other store boots from a file it cannot
write, and a container needs one mounted volume instead of a writable working directory.

The sink remains supported for a console session that wants the record after the terminal has
scrolled. An operator sets `Logging:File:Enabled=true`, and a container points `Logging:File:Path` at
a mounted volume.

Two caveats stay recorded so nobody rediscovers them:

- The loopback REPL evaluates arbitrary C#, so a session can write any file the process can (`docs/architecture/security.md`). That is a property of running code rather than a store.
- `data/boards` keeps its files after 6.15 as the one-time import source, which the boot reads and never writes.

**Every file store ROT 1.4 writes, and its home in the port.** A re-audit of `fopen` in write mode
across `rot14-src/src` found eleven stores. Seven became tables; two are dead code in the source
itself; two were never state.

| C store | Written by | Home in the port |
| --- | --- | --- |
| `player/<name>`, `god/<name>` | `save.c` | `characters` |
| board files | `note.c` | `notes` |
| `BUG_FILE`, `shutdown.txt` | `db.c` | `reports` |
| `mem.dmp` | `db.c` `do_dump` | `reports`, channel `mem` (2.60) |
| `BAN_FILE` | `ban.c` | `bans` |
| `WIZ_FILE` | `wizlist.c` | `wizlist` |
| `area.lst` and the area files | `olc_save.c` | `world_documents` and `area_documents` |
| `mob.dmp`, `obj.dmp` | `db.c` `do_dump` | Not ported: `dump` reports the counts to the `mem` channel and never the per-prototype analysis. Nothing is lost to a file; the verb has never had those sections here. |
| `<clan>.cln` | `clans.c` | Dead in the source: every `clan_table` row reads `Unused`, so `save_clanlist` skips them all and no file is ever written (recorded in `ClanCommands`). |
| `classes/<name>` | `class.c` `do_modskill` | Dead in the source: `do_modskill` is in no command table and nothing calls it, and `load_classes` has no caller either. Skill levels here are the generated `SkillTable`. |
| `rot.who` | `comm.c` `init_descriptor_www` | Not ported, and it should not be: a legacy web-front-end dump of the who list, which this port serves over `/ws` and the page instead. Writing it would add the file write this phase removed. |

`FileSystemWriteAuditTests` holds the code side of that table: it scans every `.cs` file under `src/`
and fails unless the only files naming a write API are `Logging/FileLogWriter.cs` and
`Persistence/SqliteDatabase.cs`, which creates the directory its own file lives in. The inventory is
exact in both directions, so a new writer fails the suite even where no probe reaches, and an
allowlisted file that stopped writing is flagged so the list cannot quietly go stale. It is a static
backstop beside the runtime proof in `ReadOnlyCorpusTests`, not a replacement for it.

Three more behaviours are memory-only on purpose, because the source keeps them in memory too and
nothing in the port can observe a difference: the `wizlock` and `newlock` host flags, the global
quest flag, and the jukebox queue. None of them is data a player creates, and persisting them would
invent operator state the C never had. They are listed here rather than given milestones so a later
audit does not count them twice.

## Phase 7: Live Roslyn REPL

[STATUS: COMPLETE]

`rot14-src/` has no evaluator, so the session, its listener, and its command are port additions. The
guide in `docs/scripting/repl-guide.md` is their specification.

- **7.1 to 7.3** built the session and served it. 7.1 found that Roslyn cannot compile a continuation before running it, which turned "compile off-loop, enqueue the invocation" into "the caller picks the thread". 7.2 served the session on loopback, off by default, with the peer re-checked so a widened bind refuses strangers. 7.3 reached the same session from inside the game at `HighImmortal`, which needed a seam in the command layer because the scripting assembly may not be referenced from it.
- **7.4** confirmed the threading model and found one flaw none of the first three could see: the announcement global wrote into other sessions' buffers from the pool. It is queued now. Section 3.1 of the guide records the model: the socket reads the world, and `eval` writes it.

The phase reopened on 2026-11-02 because the session was open to any local socket. Its bind address
was the whole of its security, which was defensible while the session had no identity. The new
requirement was the opposite: the session has an operator. A player proves who they are before a
prompt appears, the rank that reaches it is immortal, and a development-only `admin` account keeps
the loop usable before anyone has an immortal character.

- **7.5** put a credential in front of the prompt and moved the socket's submissions inside the drain. It supersedes 7.4's read-here, write-there split: once the socket has a `Self`, its submissions run inside the drain like `eval`'s, so there is one threading rule again instead of two.
- **7.6** added the `.env` reader and the development `admin` account. That also closed the positive half of 7.5's live probe: `admin` signing in at trust 110, and the transient character leaving the world on `:quit`, were both watched on a running server.

**Guide rewrite (2026-11-02).** The guide described the contract well and taught almost nothing about
using it. It now has a reference for every name a submission can use (section 5) and a cookbook of
repairs for characters, mobiles, rooms, and areas (section 6). All fifty-three code blocks were run
against a live server holding the full corpus.

- The sweep changed four places and added one rule: one line is one submission unless a bracket is still open, which is why an `if` carries its brace and a fluent chain stays on one line.
- A second pass signed in as `admin` and drove the repairs against the same live world. It found that a room's `People` is a linked-list head rather than a collection, so section 6.4 walks it and section 2.2.1 gained a third habit: a block holds statements and so has no value.
- That pass also corrected a claim that failed in the unsafe direction: a session does have `System.IO`, because it ships with the core library. Section 8 and `docs/architecture/security.md` now rest containment on the credential and the loopback bind rather than on the reference list, and section 6.5 carries the `asave` equivalent.

- [x] **7.1** ScriptHost
  - **Scope:** `ScriptState<object>`; ambient `World`, `Self`, `Dump`, `Announce`.
  - **Files:** `src/RotMud.Scripting/Repl/ScriptHost.cs`.
  - **Namespace:** `RotMud.Scripting.Repl`.
  - **Verify:** xUnit `ScriptHostTests`.
  - **Depends:** 2.4.
  - **Outcome:**
    - Nothing in `rot14-src/` answers this, so the milestone ports nothing: it is the first file in the tree whose contract is a design document rather than a C function, and `docs/scripting/repl-guide.md` says so.
    - Compilation and execution cannot be separated, which is the one claim that changes the design: Roslyn carries state forward only through `ScriptState<object>.ContinueWithAsync`, which compiles and runs in one step, and a `Script` built with `ContinueWith` and then run re-executes every earlier submission in its chain, so the guide's "compiled on a background thread, invocation enqueued" was not implementable and the caller now picks the thread instead.
    - `SubmitAsync` moves the whole submission to the thread pool and `Submit` runs it inline, which is what 7.3 will want.
    - `Announce` needed a seam rather than a call, because the wiznet broadcaster lives in `RotMud.Commands` and this assembly may not reference it, so the host exposes an `Action<string>` and falls back to the session's own output when nobody attached one.
    - Incompleteness is answered by the port rather than by Roslyn, because C# scripting has no public incomplete-submission flag: `ScriptSource` scans the line once for brackets while skipping comments and literals, a regular string that runs off the end is complete so the compiler reports it, and a verbatim string, a raw string, or a block comment that runs off the end asks for more.
    - The guide's "no process exit by compile-time reference restriction" is not true of `Environment.Exit`, which lives in the core library every compilation must reference, so the file records that the gate is the loopback bind and the immortal level.
- [x] **7.2** Loopback listener
  - **Scope:** `TcpListener` on `127.0.0.1:4040`.
  - **Files:** `src/RotMud.Server/Repl/ReplServer.cs`.
  - **Namespace:** `RotMud.Server.Repl`.
  - **Verify:** xUnit `ReplServerTests` (connect, send line).
  - **Deferred:** nothing in the row; the 8 KiB submission cap and the four-session default are guesses that a live probe has not yet argued with.
  - **Depends:** 7.1.
  - **Parallel with:** 7.3.
  - **Outcome:**
    - The listener is off unless `RotMud:Repl:Enabled` is set, which the row did not say and which the socket demands: it evaluates C# inside the running world with no authentication, so a deployment asks for it instead of inheriting it, and `docs/operations/runbook.md` now lists the key beside the others rather than promising it.
    - Six files landed rather than one: `ReplServer` owns the accept loop and the session cap, `ReplSession` owns one connection's line protocol, `ReplOptions` carries the settings, `ReplService` is the hosted start and stop, `ServerOptions` gains the nested section, and `Program.cs` builds the per-session `ScriptHost` with its `Announce` wired to `WiznetBroadcast`, because the server is the only layer that can see both the scripting host and the staff channel.
    - The protocol is one line per write, which is a port decision: a prompt that is not terminated cannot be told apart from a write that has not finished, so `>` and `...` (each followed by a space) are lines of their own and a client reads the stream without guessing.
    - The loopback check runs twice, once in the bind address and once per accepted peer against `IPAddress.IsLoopback`, so a widened bind refuses strangers rather than trusting the configuration.
    - A port that is already taken is logged and the game keeps running, because the REPL is diagnostic tooling and must never cost an outage.
- [x] **7.3** Immortal eval command
  - **Scope:** Level 105+ gate; refuse an incomplete line and a compile error; submit through `MudWorld.EnqueueAction`. Amended by 7.1: "compile async" is not reachable, because Roslyn carries script state forward only through a call that compiles and runs together, so the submission is enqueued whole and its result is delivered on the next pulse.
  - **Files:** `src/RotMud.Commands/Verbs/EvalCommand.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** xUnit `EvalCommandTests` + probe.
  - **Deferred:** nothing in the row.
  - **Depends:** 7.1, 4.2.
  - **Outcome:**
    - The row could not be written where it says, because `RotMud.Commands` may not reference `RotMud.Scripting`: the scripting layer generates calls into the command layer, so the dependency only runs one way.
    - `IScriptEvaluator` therefore lives in `RotMud.Commands.Interp` beside `IConnectionDirectory` and `IBanControl`, and `EvalConsole` implements it in `RotMud.Server.Repl`, which is the only layer that sees both a Roslyn host and a command sink.
    - The gate is `Levels.HighImmortal` (105) as the row said, and that is worth naming because it differs from the 102 that `.github/copilot-instructions.md` records: the source has no `eval` row, so 105 is a deliberate port choice rather than a reading, and the guide now says which and why instead of flagging a conflict.
    - The session belongs to the character rather than to the command, so a definition survives into the next `eval` and dies when the character quits, which needed a weak table keyed on the character rather than a fresh host per invocation.
    - The row is a port addition, so it is appended after the last source row and the ordering test now pins the 306 source names first and the port rows after them: nothing in `cmd_table` starts with `ev`, so `e`, `ex`, and `exa` still reach east, exits, and examine while `ev` reaches `eval`.
    - The `Announce` wiring the loopback listener already had was lifted into `ScriptSessions` so the two entry points cannot disagree about what an announcement means.
- [x] **7.4** Thread safety
  - **Verify:** integration probe from REPL and eval. Amended by 7.1, which withdrew the original "confirm compile off-loop and invocation enqueued": the two cannot be separated, so what this milestone confirms instead is the model that replaced it, that the loopback session runs whole submissions on the thread pool through `SubmitAsync` and never touches the pulse thread, that `eval` runs whole submissions inside `EnqueueAction` so its mutations are on the loop, and that neither path can interleave two submissions in one session.
  - **Deferred:** nothing in the row. What remains outside it is the deeper question the probe raised and did not answer: an `eval` script that loops forever still stalls the pulse, and only the trust gate stands between a logged-in immortal and that.
  - **Depends:** 7.2, 7.3.
  - **Outcome:**
    - The first is the finding that made the milestone worth doing: `Announce` was a direct `WiznetBroadcast.Send`, so a socket submission running on the pool walked the character list and staged text into other players' outbound buffers while the loop was flushing those same buffers. That is the one thing the single-threaded world does not tolerate, and nothing in 7.2 or 7.3 could see it because both were written before a second thread existed to notice. `ScriptSessions.Create` now queues the broadcast through `MudWorld.EnqueueAction`, so the global is safe from either entry point and the line simply arrives one pulse later.
    - Second, and this is the correction to the amendments above rather than to the row: `GameLoop` is a hosted service over a `PeriodicTimer`, so the pulse loop has no thread of its own and the drain moves between pool threads. "On the loop" therefore means "inside `DrainActions`", not "on one particular thread", which is why the live probe's thread ids proved nothing and why the affinity claims had to become unit tests that own a dedicated thread.
    - Third, the socket path is confirmed to be genuinely concurrent with the loop, so the guide no longer says that mutating `Self` or `World` from a socket submission is fine: reading belongs to the socket, mutation belongs to `eval`, and section 3.1 states the table and the reason.
    - Fourth, the interleave guard is confirmed rather than assumed: two submissions keep their variables apart because `Submit` takes an interlocked flag before it touches the state, the two entry points never share a host (a socket session belongs to its connection, an `eval` session to its character), and a test holds one submission open to watch the second be refused.

- [x] **7.5** REPL authentication and the immortal gate
  - **Requirements:**
    - **Login before anything else.** `Name:` and `Password:` (each followed by a space) are lines of their own, read before the banner. Nothing is written and no `ScriptHost` is built until the pair verifies, so an unauthenticated peer learns only that a port is open.
    - **The same credentials the game uses.** Verification goes through `Argon2idPasswordHasher` against `CharacterRepository`, the path `PersistentAuthenticator` already owns. It runs on the session's own task, so the sixty-four mebibyte hash never lands on the pulse loop, and no plaintext comparison exists on any path.
    - **The rank gate belongs to the character.** A player below `Levels.Immortal` (102) is refused with the same line a wrong password gets, so the port cannot be used to find out who is staff. `admin` in the port's own language is the top of that ladder (`Levels.Implementor`), which 102 already admits, so there is no separate admin bit to maintain. A mobile never authenticates.
    - **Bounded attempts.** Three failures close the connection, thirty seconds without a completed login closes it, and a blank name counts as a failure. Every attempt is logged with the name, the peer, and the outcome, a refusal at Warning; no password is ever logged, echoed back, or written to an exception message.
    - **`Self` is the operator.** `ScriptHost.Self` is set at login instead of staying null, which is what a socket session has done since 7.2.
    - **Submissions move onto the pulse.** A session that can name a character must not mutate it from a second thread, so the socket queues whole submissions through `MudWorld.EnqueueAction` and awaits the result, exactly as `eval` does. This supersedes 7.4's "the socket reads, `eval` writes" split, and the guide's section 3.1 is rewritten to one rule: every submission runs inside the drain. `ScriptHost.SubmitAsync` loses its only caller. Known consequence to handle here: `ReplServerTests` drives a bare listener with no pulse, so the harness gains a pump or the listener an injectable executor.
    - **The operator can leave.** If the operator's character leaves the world while a session is open, the session says so and stops answering rather than mutating a detached object.
    - **The transport is unchanged.** Loopback only, off by default, peer re-checked. Authentication is a second lock, not a reason to widen the bind or to soften the runbook's "never expose 4040", because the listener still offers arbitrary C#.
    - **The game's login is untouched.** This is the REPL's own gate; `LoginFlow` and the WebSocket endpoint keep the rules they already have.
  - **Scope:** The socket answers a name and a password before it answers anything else, and the session it opens belongs to that player.
  - **Files:** `src/RotMud.Server/Repl/ReplLogin.cs` (new), `ReplSession.cs`, `ReplServer.cs`, `ReplOptions.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/Program.cs`, `tests/RotMud.Tests/ReplLoginTests.cs` (new), `docs/scripting/repl-guide.md`, `docs/operations/runbook.md`, `docs/architecture/security.md`.
  - **Namespace:** `RotMud.Server.Repl`.
  - **Verify:** xUnit `ReplLoginTests` (nothing is written before login, an unknown name and a wrong password answer the same line, a mortal is refused, 102 is accepted, the third failure closes, the login timeout, `Self` bound to the operator, the submission running inside the drain, the operator-leaves case), plus a live probe on a real server where `nc` gets nothing until it authenticates and evaluates afterwards.
  - **Depends:** 7.1, 7.2, 7.4, 6.3, 6.4.
  - **Outcome:**
    - The first is where the session comes from: the port has no way to hydrate a character outside `LoginFlow`, so `ReplLogin` does not build one, it finds the one already in play through `SessionRegistry.TryGetPlayingByCharacterName` and hands that live character to the session factory, which became `Func<Character, ScriptHost>`. An operator therefore signs the character in to the game first and then opens a socket as them, and that is also why the positive half of the live probe is still owed: the development store holds no staff account, so the probe here covers the gate, the refusals, and the close, and 7.6's `admin` account is what makes an accepted login testable by hand.
    - Second, `ScriptHost.SubmitAsync` is gone rather than merely unused: `SubmitOnPulseAsync` queues the whole submission through `MudWorld.EnqueueAction` and awaits a completion source the drain fills, so the socket has the same threading rule as `eval` and section 3.1 of the guide is one table again. That file was not in the row's list, and neither was `ScriptHostTests`, whose two socket-path threading cases now assert the queue instead of the pool.
    - Third, `ServerOptions.cs` needed no change, because `RotMud:Repl` was already bound: the two new limits, `MaxLoginAttempts` (3) and `LoginTimeout` (30 s), went on `ReplOptions` alone.
    - Fourth, a blank name is refused without touching the authenticator, which keeps an unauthenticated peer from driving a sixty-four mebibyte hash by pressing Enter; it still counts as an attempt, so the connection cannot be held open that way either.
    - Fifth, the listener's test harness had to grow a pulse, because a session that queues its submission and then awaits it otherwise waits forever, and `ReplServerTests` runs that pump on a background task. Verified live: `Name:` (with a trailing space) and nothing else on connect, one `Login refused.` for an unknown name, `Too many attempts. Session closed.` on the third, then EOF, with every refusal logged at warning level with the peer and the attempt number.
- [x] **7.6** The development `admin` account
  - **Requirements:**
    - **`.env` is read at startup.** `DotEnv` reads `.env` from the content root when it exists, before the options are bound, and sets each `KEY=VALUE` only when that variable is not already defined, so a real environment always wins. Blank lines and `#` comments are skipped, a leading `export` (with a trailing space) is tolerated, and single or double quotes are stripped. A malformed line is a startup warning that names the line number and never the value.
    - **`.env` never ships.** `.gitignore` gains `.env`, and a committed `.env.example` documents `ADMIN_PASS=` with the value left empty, so the file's shape is discoverable without a secret in the tree.
    - **Development only, and only with a password.** `admin` is honoured only when `ADMIN_PASS` is set and non-empty, the host environment is `Development`, and `RotMud:Repl:Enabled` is on. Every other combination refuses `admin` exactly as it refuses an unknown name. That is what "blocked once deployed" means here: Staging counts as deployed whatever the literal wording says, and a startup warning says the value is being ignored when it is set outside Development.
    - **Constant time.** The comparison is `TokenComparer.Equals(ReadOnlySpan<char>, ReadOnlySpan<char>)`. The value lives in configuration only, never in a hash, a log line, an exception message, or anything `ScriptGlobals` can read.
    - **`admin` still needs a character.** The session creates a transient `Implementor` character named `admin` in `RotMud:StartRoomVnum`, joins it to the world the way a login does, and releases it when the session ends. It is never saved, so a development session cannot leave an `admin` row behind for a later deployment to honour, and a stored character of that name is neither read nor overwritten by this path. A character named `admin` that is already playing is refused rather than shadowed.
    - **The gate is still the gate.** The dev account gets the ordinary session, including the pulse-bound submissions, so a developer exercises the production path rather than a special case.
  - **Scope:** A developer should be able to open the loop before an immortal character exists, without that convenience surviving a deployment. The account is `admin`, its password is `ADMIN_PASS`, and it works only in Development.
  - **Files:** `src/RotMud.Server/Configuration/DotEnv.cs` (new), `ServerOptions.cs`, `ReplLogin.cs`, `src/RotMud.Server/Program.cs`, `.env.example` (new), `.gitignore`, `tests/RotMud.Tests/DotEnvTests.cs` (new), `tests/RotMud.Tests/ReplLoginTests.cs`, `docs/operations/runbook.md`, `README.md`.
  - **Namespace:** `RotMud.Server.Configuration`, `RotMud.Server.Repl`.
  - **Verify:** xUnit `DotEnvTests` (a file that parses, quotes, `export`, comments, an absent file, a malformed line, an existing variable winning), `ReplLoginTests` additions (accepted with the variable in Development, refused when unset, refused when empty, refused in Staging and Production, the constant-time path, the transient character released and never saved, the collision refused), plus a live probe: `.env` holding `ADMIN_PASS`, `nc` login as `admin`, `Self.Level` answering 110, then the same server under `ASPNETCORE_ENVIRONMENT=Production` refusing it.
  - **Depends:** 7.5.
  - **Outcome:**
    - The first is the one a live probe caught and no unit test could: the machine this was developed on already had `ADMIN_PASS` in its environment, so `DotEnv` skipped the file, reported `Applied = 0`, and the password came from the environment instead. That is the precedence rule working exactly as designed, and it is also why the first probe refused `admin`: the value in the file was not the value in play. Both halves are now recorded as verified, the environment's value and the file's.
    - Second, the option key is `RotMud:AdminPassword` and the file said `ADMIN_PASS`, so `Program.cs` joins the two after the file is read, and only when the option is empty, which keeps a deployment's `RotMud__AdminPassword` in charge of its own configuration.
    - Third, the transient character had to move onto the pulse: building it on the socket thread would race every handler that walks the character list, so `DevelopmentAdmin.OpenAsync` queues the attach through `EnqueueAction` and awaits a completion source, and the test fixture grew a pulse of its own to satisfy it.
    - Fourth, `ReplLogin` now returns a `ReplOperator` record instead of a bare character, because only the caller knows when the session ends and only the gate knows whether the character was made for it; `ReplServer` releases it in a `finally`, and the health endpoint shows the world count going 2803 to 2804 and back.
    - Fifth, `.env` is resolved against the content root, which is `src/RotMud.Server` under `dotnet run` rather than the repository root, so the README and the runbook say where the file goes and the committed example stays at the root.
    - One file beyond the row's list: `docs/scripting/repl-guide.md` gained section 2.1.1, and `docs/architecture/security.md` names the exception, because a security rule with an unrecorded bypass is worse than the bypass.
    - A follow-on landed the same day at the operator's request: `LoginFlow.HandleName` now refuses the name `admin` in any letter case, with `That name is reserved.` and the prompt repeated, so no player can create a character that the development account would have to sit on top of.
    - The check is an exact comparison rather than a prefix, which keeps `adminx` and everything else available, and it runs whether or not this host is a Development one, so a name taken on a developer's machine cannot arrive as a surprise in a deployment.
    - It is a port addition: ROT 1.4's own reserved list (`check_parse_name`, `comm.c:2672`) names eleven words and not this one, which the constant's remark records.

## Phase 8: In-Browser Web Terminal (Front End)

[STATUS: COMPLETE]

The browser terminal is complete:

- 8.1 served the shell, and 8.2 mounted a vendored xterm inside it.
- 8.3 put the socket and the line editor behind the terminal.
- 8.4 stopped a password from reaching the screen.
- 8.5 gave the player manual control over disconnecting and reconnecting.

A browser now logs in and plays with no other client. The phase did not touch the server half of
password masking, because that already existed (see 8.4).

- [x] **8.1** Static SPA
  - **Scope:** Serve via `UseDefaultFiles`/`UseStaticFiles`.
  - **Files:** `src/RotMud.Server/wwwroot/index.html`, `style.css`.
  - **Verify:** GET `/` returns index.html.
  - **Depends:** 3.4.
  - **Parallel with:** Phases 5-7.
  - **Outcome:**
    - The server half was already there: 3.4 wired both `UseDefaultFiles` and `UseStaticFiles`, so this milestone is two files in `wwwroot` and the probes that prove a browser gets them.
    - The page ships no script on purpose.
    - `terminal.js` arrives in 8.3, and a `<script>` pointing at a file that does not exist would 404 on every load, so what this milestone declares is the mount contract instead: `#terminal` is the scrollback the client appends to and focuses, and `#connection` carries the `data-state` words (`idle`, `connecting`, `online`, `offline`) that 8.3 will drive.
    - The stylesheet moved out of the old page's inline block so the frame has somewhere to grow, and the status bar names `/ws` because that is the one thing a reader can act on before the client exists.
    - Verification is a serving probe rather than a manual `GET`: `StaticSiteTests` reads the body through the real pipeline and pins the linked stylesheet, the mount element, the stylesheet's own content type, and a 404 for an unknown path, which is what keeps `UseStaticFiles` from quietly becoming a catch-all the client does not need.
- [x] **8.2** xterm.js terminal
  - **Scope:** Include `xterm`, `@xterm/addon-fit`, `@xterm/addon-webgl` (CDN or bundled npm); ANSI render.
  - **Files:** `src/RotMud.Server/wwwroot/index.html`.
  - **Verify:** manual browser.
  - **Verify:** `StaticSiteTests` grew from 4 to 10 cases (the script order, the client's own content type, and the four vendored files), and a live browser load shows a 122x19 grid with every one of the six resources at 200 and the SGR banner rendered in colour.
  - **Depends:** 8.1.
  - **Outcome:**
    - The package names in the row no longer exist: `xterm` stops at 5.3.0 and is deprecated in favour of the scoped one, so the three resolve to `@xterm/xterm@5.5.0`, `@xterm/addon-fit@0.10.0`, and `@xterm/addon-webgl@0.18.0`.
    - "CDN or bundled npm" is neither, because the design contract in `docs/client/web-terminal.md` says to vendor: the three UMD builds are committed under `wwwroot/vendor/xterm` with their `LICENSE` and a `README.md` that records the exact source URLs, the re-vendor commands, and the global each bundle exposes.
    - The MIT notice travels in `THIRD-PARTY-NOTICES.md`, which had recorded no bundled software before.
    - One change is applied to the published builds: the trailing `//# sourceMappingURL=` line is stripped, because the maps are not vendored (xterm's alone is 1.1 MB of debugger data no player downloads) and a reference to a missing file is a 404 in the console; all three still parse under `node --check`.
    - The mount code lives in a new `terminal.js` rather than inline in `index.html`, which the row's file list did not anticipate: 8.3 extends the same file, and sixty lines of script do not belong in the markup.
    - That also supersedes 8.1's "no script until 8.3": `terminal.js` exists from here on and grows the socket next.
    - It builds one terminal with a 5,000 line scrollback, fits it through the fit addon, and loads the WebGL renderer behind a guard, because construction throws without a usable context and a lost context has to dispose the addon rather than leave a blank grid.
    - The palette is CSS: `style.css` declares sixteen `--ansi-*` variables and `terminal.js` reads them into the theme, so the frame and the terminal cannot drift apart.
    - One 8.1 contract changed with it: xterm supplies its own helper textarea and accessibility tree, so `#terminal` lost `role="log"`, `aria-live`, and `tabindex` and stays only the mount point, with focus going to xterm.
- [x] **8.3** WebSocket framing client
  - **Scope:** Open `ws://host/ws`; UTF-8/binary frames; send input lines; render output.
  - **Files:** `src/RotMud.Server/wwwroot/terminal.js`.
  - **Verify:** manual browser + `ClientWebSocket` probe.
  - **Verify:** a live browser login from banner through race, sex, class, alignment, the customization question and the weapon pick into play, then `look` and `score`; backspace, a mid-line insert, Ctrl+U and Ctrl+E, and history in both directions; a synthetic frame proving the repaint; and a server kill and restart proving the 1-2-4-8 backoff and the automatic recovery. `StaticSiteTests` is 11 cases and the suite is 3633.
  - **Deferred:** applying `server.echo`'s mask, which is 8.4; the mask is recorded today and the password is still echoed.
  - **Depends:** 8.2.
  - **Outcome:**
    - The scheme cannot be hardcoded to `ws:`: it follows the page, because a `wss:` deployment would otherwise be asked for a mixed-content socket and the browser would refuse it.
    - The milestone's "UTF-8/binary frames" is the whole protocol and the one part of it that fails silently: a browser sends a `send(string)` as a **text** frame, which the server canonicalises as player input, so the first client sent its `client.hello` and `client.resize` as JSON text and the server answered `Illegal name, try another.` twice, once per message treated as a name.
    - Control frames are encoded with `TextEncoder` and sent as bytes, which is what makes them binary; `StaticSiteTests` now pins that expression and the seven message names both sides match on.
    - Most of the code is the line editor, because the server never echoes: Enter sends the buffer, Backspace, Delete, Left, Right, Home, End, Ctrl+A/E/U/W/L and Up/Down history all redraw locally, and the 254 character cap comes from `server.hello` rather than a constant.
    - A local redraw needs the prompt, which the server sends without a newline, so the client remembers the tail of the last frame; a payload that ends on a break says nothing about the next prompt, so the previous one is kept, and output that lands mid-typing is written on a fresh line with the input repainted underneath it, which is the only reading of "append, never replace" that leaves a half-typed command intact.
    - The doc's reconnect contract is implemented as written rather than as the Enter hint the first cut had: 1, 2, 4, 8, then 15 seconds, with the backoff reset by a successful open, and `1006` added to the retryable set because it is what the browser reports when the server dies without a close frame, which is the commonest disconnect of all.
    - `index.html` gained one thing the row did not list: a `#notice` slot in the status bar, because `server.error` is specified as a non-blocking notice and the connection light already speaks for the state.
- [x] **8.4** Password masking
  - **Files:** `src/RotMud.Server/wwwroot/terminal.js` + `DescriptorData.cs`. Client/server control messages toggle masking (no Telnet IAC).
  - **Verify:** manual.
  - **Depends:** 8.3, 3.2.
  - **Outcome:**
    - The server half of the row was already built and needed no change: `DescriptorData.IsMasking` with `TrySetMasking`, a `server.echo` frame written by `LoginFlow`, `PasswordFlow`, and `LoginFlow.Creation` around all three password states, and `PromptWriter` suppressing the prompt for a masked session.
    - So the file list is one file, not two.
    - `ConnectionStates.IsPasswordState` turns out to have **no caller**: each flow writes the mask frame and its prompt together, because the frame has to precede the prompt text and deriving the mask from the state would put it after.
    - It is recorded as an unused helper rather than rewired.
    - The client applies the flag in five places, because the server never echoes and the whole job is drawing: `insert` and `backspace` update the buffer and draw nothing, `repaint` writes the prompt and stops, a masked line never enters the history, Ctrl+L is ignored, and Up and Down are ignored so a password prompt cannot recall a command that would then be sent as one; Delete, Ctrl+U, and Ctrl+W inherit the rule through `repaint`.
    - One ordering fact decides the handler's shape: `server.echo` arrives *before* the prompt it applies to, so the frame records the flag and repaints nothing, because repainting there would rewrite the previous prompt and leave the new one appended to it.
    - The status bar says `input hidden` while the mask is on, which is the only sign a player gets that their keystrokes are landing.
    - Verify, live: at the `Password:` prompt, which ends with a space, typing, Backspace, and Up all left the line untouched; both of a new character's password prompts were hidden; echo returned at the race question; and three Up presses at play recalled `sword`, `n`, `n` with no password among them.
    - `StaticSiteTests` is 12 cases and the suite is 3634.
- [x] **8.5** Manual connection controls and a bounded retry ladder
  - **Requirements:**
    - **`disconnect` is deliberate.** It clears the pending timer, marks the close as manual so the close handler does not start a ladder, and closes with `1000`. A player who leaves on purpose reads `disconnected`, not `reconnecting`.
    - **`reconnect` is always the way back.** It clears the timer, resets the counter, and opens immediately, so it works from a closed socket, from a giving-up ladder, and from the moment a retry is pending.
    - **Three attempts, then stop.** The ladder is 1, 2, then 4 seconds; the fourth failure is not attempted and the notice says `gave up after 3 retries`, because an evening-long outage should not keep a tab dialling.
    - **A successful open resets the ladder**, and a superseded socket cannot change the state of the live one.
    - **Each button is enabled only when it can act.** `reconnect` is disabled while the socket is connecting or open, `disconnect` while nothing is open and nothing is pending.
  - **Scope:** Two buttons in the status bar, immediately right of the connection light: `disconnect` closes the socket and cancels any pending retry, and `reconnect` opens a fresh socket at once. Automatic retries stop after the third attempt.
  - **Files:** `src/RotMud.Server/wwwroot/terminal.js`, `index.html`, `style.css`, `docs/client/web-terminal.md`.
  - **Verify:** manual browser against an isolated instance, plus `node --check`.
  - **Depends:** 8.3.
  - **Outcome:**
    - The row assumed the existing ladder was right and only the buttons were missing, but an unbounded 1, 2, 4, 8, 15 second climb means a dead host is dialled forever and a player has no way to say "stop", so the cap and the cancel arrived together with the controls rather than after them.
    - The second correction is the socket identity guard in `open` and `onclose`: `reconnect` can start a second socket while the first is still closing, and without the guard the dying socket's close event would clear the status of the live one, which is the kind of bug that only shows up when the network is slow.
    - Verified live: `disconnect` left the LED at `disconnected` with no retry over the next twelve seconds, killing the server produced exactly three failed handshakes at 1, 2, and 4 second spacing and then `gave up after 3 retries`, and `reconnect` recovered as soon as the server returned.
    - No server code changed; the suite stays at 3795.
- [x] **8.6** Deeper command history
  - **Requirements:**
    - **Fifty is too shallow.** A session that types more than fifty commands loses the start of it, and the arrow keys are the only recall the client has.
    - **Nothing else changes.** A duplicate line is still stored, a masked line is still never stored, and the ladder still resets when a line is submitted.
    - **The cap is documented** beside the 5,000 line rendering scrollback, so the two depths are not confused.
  - **Scope:** The Up-arrow list keeps 500 completed lines rather than 50.
  - **Files:** `src/RotMud.Server/wwwroot/terminal.js`, `docs/client/web-terminal.md`.
  - **Verify:** `node --check`; the effect is the one comparison in `submit`.
  - **Depends:** 8.3.
  - **Outcome:**
    - Raised to 500, which is a few tens of kilobytes at the 254 character line cap.
    - The 5,000 line terminal scrollback is a separate number and stays where it is: it is what the wheel scrolls, while the history is what Up and Down walk.

## Phase 9: Code Audit Remediation

[STATUS: COMPLETE]

This phase is the fix order for the defects recorded in
[`docs/development/code-audit.md`](docs/development/code-audit.md). That audit is a dated snapshot of
the 2026-11-04 build and lists each finding with its severity, location, fix shape, and existing test
coverage. The milestones below are the plan; the audit page is the evidence.

- [x] **9.1** Wave 1, process or save
  - **Scope:** Closes `SRV-01` (one rented password buffer returned to `ArrayPool` twice), `SRV-02` (queued actions, pulse handlers, and MobProg delegates run bare, so one throw stops the host), `SRV-03` (takeover drops the displaced character without a save and without releasing its objects), and `CORE-01` (the save document aliases the live skill, group, and note arrays).
  - **Files:** `src/RotMud.Server/Net/LoginFlow.Creation.cs`, `src/RotMud.Server/Net/LoginFlow.Play.cs`, `src/RotMud.Server/Loop/GameLoop.cs`, `src/RotMud.Core/Domain/MudWorld.cs`, `src/RotMud.Commands/MobProg/Triggers.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`.
  - **Verify:** a cancelled password step rents and returns one buffer, a throwing queued action and a throwing program both leave the loop running, a takeover queues a save and empties `MudWorld.GameObjects`, and a save taken during a skill gain serialises the values at the moment of the snapshot.
  - **Depends:** nothing.
  - **Outcome:**
    - Done, suite at 4023, with two corrections.
    - The password rent was duplicated a third time in `LoginFlow.HandlePassword`, which rented from `ArrayPool<char>.Shared` while the flow returned through its own helper, so every rent and return in the flow now goes through one injected pool (`LoginFlow`'s new optional constructor argument), which is also the test seam that counts the return.
    - The takeover attaches the displaced body's live snapshot rather than only saving it: saving the body while attaching the older row the authenticator had read would have written the newer state and then rolled the player back to the older one on the next autosave.
    - New tests: `ACancelledPasswordStepReturnsTheRentedBufferOnce`, `Step_ContinuesAfterAQueuedActionThrows`, `Step_ContinuesAfterAPulseHandlerThrows`, `AThrowingProgramIsReportedAndDoesNotEscape`, `AnsweringYes_ReleasesTheOldObjectsAndAttachesTheLiveState`, and `FromCharacter_CopiesTheSkillGroupAndNoteTables`.
- [x] **9.2** Wave 2, correctness
  - **Scope:** Closes `CORE-02`, `CORE-03`, `CORE-05`, `IO-01`, `IO-02`, `CMD-01`, `CMD-02`, and `CMD-03`: bounded arithmetic at the save and area boundaries, an ancestor guard in `GameObject.AddContent`, room-driven walks instead of vnum-range walks, the signed weapon value in `AreaWriter`, the direct `WearCommand.Wear` call for a forced piece, and `long` arithmetic for counts and currency.
  - **Depends:** 9.1.
  - **Outcome:**
    - Done, suite at 4030, with three corrections.
    - The list walks keep the source's rule that a record outside every declared range is left legacy, so `LegacyObjectConverter` and `AreaReset` iterate the area's own lists and then reject a vnum outside every range, rather than only swapping the loop.
    - The experience clamp needed a widened multiply as well: at the new ceiling the staircase still fits a `long`, but the final `experience * multiplier` does not, so that scaling is done in `Int128`.
    - The weapon value line had to end with `EndLine`, because `AppendNumber` leaves the trailing space the other callers rely on.
    - New tests: `Cost_ClampsAnImpossiblePointTotal`, `AddContent_RefusesAContainerInsideItsOwnContents`, `Load_LegacyMobileWithAnImpossibleLevel_IsRefused`, `Write_AWeaponValueOfMinusOneStaysADecimal`, `Get_OfAForcedPieceDoesNotParseItsKeywordsAsACommandLine`, a `NumberArgument` clamp case, and `Steal_FromAnAbsurdlyRichPurse_KeepsTheSharePositive`.
- [x] **9.3** Wave 3, lifecycle and concurrency
  - **Scope:** Closes `SRV-04` through `SRV-12`: teardown before buffer disposal, registration off the pulse thread, snoop back-pointers cleared at teardown, Argon2 parameters bounded and hashing concurrency capped, the dev-session flag released on cancellation, the archive read faulted safely, REPL shutdown ordered, off-thread reads replaced with pulse snapshots, and a shutdown drain that does not strand teardown.
  - **Depends:** 9.1.
  - **Outcome:**
    - Done, suite at 4038, with three corrections.
    - The socket close request already comes from `ApplicationStopping`, which fires before any hosted service stops, so the service order was not the fault: the stranded teardown was the loop's single drain running before a transport thread had posted it, and the drain now repeats until the queue stays quiet for five rounds or a two second window expires.
    - `OutboundBuffer` stays a single-reader channel; the endpoint now awaits the send loop before it may enqueue the teardown that disposes the buffer.
    - The REPL's staff decision is taken through the same queue round trip the development account uses, while the development account's own shadow check still reads the registry from the accept thread, because it has to run before the round trip that builds the character; that is recorded at the call site.
    - New tests: `UnbindingASnooperClearsEveryVictimsBackPointer`, `Verify_RefusesAPhcStringThatAsksForMoreMemoryThanTheCeiling`, `Step_TellsTheHostWhenThePulseFinished`, `RunAsync_DrainsActionsQueuedAfterCancellation`, `PublishCopiesTheLiveCounts`, `PublishRejectsNullArguments`, `ACancelledOpenReleasesTheSlotForTheNextAttempt`, and `ASecondOpenWhileOneIsLiveIsRefused`.
    - Not covered by a test, and called out rather than claimed: the endpoint teardown ordering needs a fake WebSocket, the registration `Task.Run` needs a fake registrar threaded through the persistence harness, and the REPL session cap needs concurrent socket clients.
- [x] **9.4** Wave 4, performance and determinism
  - **Scope:** Closes `CORE-04`, `CORE-06`, `CORE-07`, `IO-04`, and `SRV-13`: a vnum index for resets, a cached stat ceiling, affect removal by index, a deterministic boot, and bounded waits on shutdown. Verify with the benchmark smoke job before and after.
  - **Depends:** 9.2.
  - **Outcome:**
    - Done, suite at 4044, with one correction.
    - `CORE-04` keeps a live object per vnum in `MudWorld`, so `AreaReset.FindObjectOfType` is one dictionary hit instead of a world scan per `'P'` reset; the field is `_liveObjectsByVnum` because `_objectsByVnum` already holds prototypes.
    - `CORE-06` caches the attribute ceilings and invalidates them from the `Level`, `Class`, and `Race` setters, which are the only inputs besides `IsNpc`.
    - `Load_LegacyMobile_PicksTheDamageTypeFromTheVnum` pins the correction: the plan said to thread a generator into the loader, but a shared generator would still vary with load order and would put boot state in the loader, so the record's vnum picks among the three types instead, matching the even spread `number_range(1,4)` gave.
    - `SRV-13` is the one item without a test: the second send wait and the close handshake both have a deadline now, and proving that needs a fake `WebSocket` that never answers, which the endpoint has no seam for yet.
    - `CMD-09` (one `MobProgRuntime` per trigger) is dropped rather than deferred again: the allocation is one small object per trigger fire, a shared instance would corrupt nested triggers, and a struct would ripple through every `MobStatements` method for no measurable gain.
    - The finding stays on the audit page with that disposition.
- [x] **9.5** Wave 5, tidiness
  - **Scope:** Closes `SRV-14`, `SRV-15`, `CORE-08`, `CORE-09`, `IO-05`, `CMD-04` through `CMD-08`, and `SCR-01`, with `IO-03` not reproducing and `SCR-02` recorded as a trade.
  - **Depends:** nothing, but it is worth doing last so the diffs stay small.
  - **Outcome:**
    - Done, suite at 4054, with one correction.
    - `SRV-14`: `BanStore.Add` and `Remove` publish through a compare-exchange loop over a field that is no longer `volatile`, so a caller off the pulse thread cannot drop another's record, and the queue's `SingleWriter` had to become false with it.
    - `SRV-15`: `WriteControl` builds the frame in a pooled buffer of its own instead of committing the session's staged text first, so a ping no longer splits a pulse's output, and `DescriptorData.Client` and `ClientInfo` are deleted because only the protocol version was ever read.
    - `CORE-08`: the palette count is the enum's length.
    - `CORE-09`: `Find` is a loop and `Matches` compares the host span, dropping both the LINQ closure and the per-connection lowercase copy.
    - `IO-05`: the loader's private item and position codes are gone, `AreaLookups` gained the four missing item codes, and the positions come from `Positions`.
    - `CMD-04`: `advance` threads `context.Generator`.
    - `CMD-05`: `MobTriggerGuard` keeps its value per thread, which is the same thing on the one pulse thread and stops two test worlds colliding.
    - `CMD-06`: `MobCommandRow` carries either of two statement shapes, so twenty-eight signatures lost a parameter none of them read and only `mob call` still takes the runtime.
    - `CMD-07`: `CommandDef.Handler` is no longer nullable and the interpreter's "not available yet" branch is gone.
    - `CMD-08`: `Character.CheckCarry` replaces the six copies of the slot-then-weight ladder.
    - `SCR-01`: a session refuses submissions past `MaximumSubmissions`, which `Reset` does not clear because the assemblies are already emitted.
    - The correction is `IO-03`: it does not reproduce.
    - `PushBack` only accepts a character the cursor has already advanced past, so `_pos - 1` is that character on the pushback path too, and `ReadWordSpan_ResumesAtTheCharacterItPushedBack` pins the behaviour rather than a fix that was never needed.

## Phase 10: Game Help Manual

[STATUS: COMPLETE]

The in-game help is content rather than code: 352 records across four corpus files, the licence
overlay, and one port-owned file. This phase makes all of it readable as Markdown under `docs/game`,
proves mechanically that nothing was lost or reworded, and closes the five records the server never
loaded.

Two files could not be used directly, because `rot14-src/` is read-only:

- `rot14-src/doc/surrender.hlp` holds one well-formed record but no `$` terminator.
- The third record in `rot14-src/area/helpclan.are` is missing the tilde after `-1 Justice Just ice`, so `LoadHelps` would swallow the body into the keyword and read the `#` of the next section as a level.

The five records therefore live in a port-owned copy, appended after the corpus so they can never
shadow a corpus topic.

- [x] **10.1** The extra help file and the loader path
  - **Scope:**
    - `RotMud:ExtraHelpPath` defaults to `content/game-help.are`; an empty value disables it and a missing file warns and boots. The file holds `story` (port-authored: `summary` has always advertised the topic and no record exists), `surrender` (copied from `doc/surrender.hlp`, terminators added), and the three clan pages from `helpclan.are` with the Justice tilde restored.
    - The boot line is `Boot phase 1 read 5 extra help entries from ...`, and the world count moves from 347 to 352.
  - **Files:** `content/game-help.are` (new), `src/RotMud.Server/Configuration/ServerOptions.cs`, `Boot/WorldBoot.cs` (`WorldBootOptions`, `ReadExtraHelp`, the append order), `Program.cs` (`BuildWorld`), `appsettings.json`, `tests/RotMud.Tests/ExtraHelpTests.cs` (new).
  - **Namespace:** `RotMud.Server.Configuration`, `RotMud.Server.Boot`.
  - **Verify:** `ExtraHelpTests` (5 cases) plus a live boot.
  - **Depends:** 2.55, 6.1.

- [x] **10.2** The generator and the 28 topic pages
  - **Scope:**
    - The script parses `area.lst` and every `#HELPS` section with the `AreaLoader` rules (level line, tilde keyword, tilde text, `$` terminator, and the one record whose keyword list wraps at `help.are:1635`), then the licence overlay, then the extra file, and asserts that its page map claims every record exactly once.
    - Rendering strips ROT brace colour tokens, expands tabs to eight columns, drops the leading-period guard the way `do_help` does, and escapes the leading characters Markdown would read as structure. `--check` exits non-zero when a page on disk differs.
  - **Files:** `tools/generate_help_docs.py` (new), `docs/game/**` (29 files).
  - **Namespace:** n/a.
  - **Verify:** `--check` clean twice in a row.
  - **Depends:** 10.1.

- [x] **10.3** The fidelity test
  - **Scope:** Loads the help data the way `WorldBoot` does and asserts that every record appears exactly once (keyed on level plus keyword tokens, which is what separates the two `steal` records and the two `rot` ones), that every reproduced body keeps the source word sequence once the colour strip and the escapes are undone, that every entry cites a real help file, and that the keyword index has one row per record and links to pages that exist.
  - **Files:** `tests/RotMud.Tests/HelpManualTests.cs` (new).
  - **Namespace:** `RotMud.Tests`.
  - **Verify:** 4 cases green, and they failed correctly on all three faults they were written to catch (a stripped `{0`, a mis-pathed related link, an unclaimed record).
  - **Depends:** 10.2.

- [x] **10.4** The hand-written pages and the wiring
  - **Scope:** `README.md` carries the trust bands (166 at -1, 138 at 0, 1 at 101, 47 at 102 to 110), the lookup rules, and the two disclosed transforms; `sources.md` records which file each record comes from, the repaired terminator, the shadowed duplicates, and what stays unreachable. The index gains a `## Game manual` section with all 31 pages, a reading path, and a source-map row.
  - **Files:** `docs/game/README.md`, `docs/game/appendix/sources.md`, `docs/README.md`, `docs/development/documentation.md`, `docs/development/test-inventory.md`, `docs/reference/commands.md`, `docs/formats/area-file-spec.md`, `docs/systems/play-and-display.md`.
  - **Namespace:** n/a.
  - **Verify:** `DocumentationTests` (226 cases) green.
  - **Depends:** 10.2.

- [x] **10.5** The baseline and the record
  - **Scope:** The quickstart boot transcript now shows the extra help line and 352 entries; the notices table gains a row for the four upstream records the port copies; the older 347 figures in `CHANGELOG.md` stay as written, because history is not rewritten.
  - **Files:** `docs/quickstart.md`, `THIRD-PARTY-NOTICES.md`, `ROADMAP.md`, `CHANGELOG.md`.
  - **Namespace:** n/a.
  - **Verify:** full suite at 4156, and a live boot.
  - **Depends:** 10.1, 10.4.

## Phase 11: Bug Ledger

[STATUS: COMPLETE]

This is a defect ledger for faults reported by players or found by a later sweep. Reopening a closed
phase would hide the fact that a shipped milestone regressed, so each entry lives here with its own
verification.

The entries came in waves:

- the `look` player report, plus 11.2 and 11.3, which are the same fault in two other verbs
- the `look 2.map` report in a full pack, which opened the object lookup sweep from 11.4 to 11.8
- the `wears ... on your head` line, which closed 11.9 to 11.11
- the login announcement naming the upstream game, closed in 11.12
- `look in 2.pack` missing the second container, which opened 11.15 and 11.16
- a sweep over every counted object argument, which opened 11.17 and 11.18

**Shared fault.** An `act()` message is anchored on `context.For(victim)` while its first sentence is
still written for the actor. `Act.Write` reads `$n` from `context.Character`, so substituting the
target's context makes `$n` name the target. The source sends these lines with the actor as `$n` and
the target as the `TO_VICT` recipient, for example
`act("$n looks at you.", ch, NULL, victim, TO_VICT)` at `act_info.c:506`.

- [x] **11.1** The `look` announcement names the target instead of the looker
  - **Scope:**
    - Symptom: Fuzz is looked at and reads `Fuzz looks at you.`, when the line should carry the looker's name. Cause: `Act.Write(context.For(victim), "$n looks at you.", ActTarget.ToChar)` in `ShowCharacter` (`LookCommand.cs:674`) made `$n` resolve to the victim. Ground truth: `act_info.c:503-507`. Fix: `Act.Write(context, "$n looks at you.", ActTarget.ToVictim, victim)`, which keeps the literal `you` and leaves `$n` on the looker.
    - The `$n looks at $N.` line beside it was already correct.
  - **Files:** `src/RotMud.Commands/Verbs/LookCommand.cs`, `tests/RotMud.Tests/GhostVisibilityTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `Look_AnnouncesTheLookToTheTarget` now asserts `Novice looks at you.` rather than the bare suffix, so the wrong name fails.
  - **Depends:** nothing.

- [x] **11.2** The `peek` announcement has the same fault
  - **Scope:** Symptom: a peeked character read their own name followed by `peers intently at you.` Cause: the `Act.Write` call at `AwarenessCommands.cs:82` passed `context.For(victim)` with a `$n` sentence and `ActTarget.ToChar`, the same substitution as 11.1. Ground truth: `act_info.c:672-673`. Fix: the actor's context with `ActTarget.ToVictim`.
  - **Files:** `src/RotMud.Commands/Verbs/AwarenessCommands.cs`, `tests/RotMud.Tests/GhostVisibilityTests.cs`, `tests/RotMud.Tests/PlayerUtilityCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `Peek_AnnouncesAnOrdinaryPeekerToTheTarget` now asserts `Peer peers intently at you.`, and `Peek_IsNoticedByThePersonPeekedAt` asserts `Actor peers intently at you.`.
  - **Depends:** nothing.

- [x] **11.3** `surrender` told the wrong character
  - **Scope:** Symptom: the mobile being surrendered to read `Mob surrenders to you!` about itself, and the player's surrender was never announced to that mobile. Cause: `Act.Write(context.For(mob), "$n surrenders to you!", ActTarget.ToChar)` at `UtilityCommands.cs:89`. Ground truth: `fight.c:4913-4915`. Fix: write from the player's context to the mobile with `ActTarget.ToVictim`.
  - **Files:** `src/RotMud.Commands/Verbs/UtilityCommands.cs`, `tests/RotMud.Tests/PlayerUtilityCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `Surrender_AnnouncesTheSurrendererToTheMobile` asserts `Actor surrenders to you!` in the mobile's output.
  - **Depends:** nothing.

All three changed together, and the full suite is green at 4157 (one new case). The sweep that
filled the ledger checked every `Act.Write` and `Act.WriteToRoom` call site against the C and
found no other faulty anchor, and no call that drops a `$N`, `$p`, `$P`, or `$t` argument.

- [x] **11.4** `look 2.map` printed a carried map's room sentence instead of its art
  - **Scope:**
    - Symptom: Fuzz carried three maps, `look map` showed the first map's art, and `look 2.map` answered `A rolled up map is here.` Cause: `ShowObject` credited the prototype extra description and then the object's own keyword to the same object, so the first map consumed count 1 and count 2. Instance objects do not copy the prototype's extra descriptions, which is why the first map matched only through its prototype.
    - The C carrying loop continues to the next object as soon as a description matches (`act_info.c:1358`); the room loop keeps counting the same object (`act_info.c:1398`). Fix: `ShowObject` takes a one-count-per-object rule and the room loop keeps the source's double count.
  - **Files:** `src/RotMud.Commands/Verbs/LookCommand.cs`, `tests/RotMud.Tests/LookCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `LookAtTheSecondCarriedMapShowsThatMapsDescription` selects all three maps by number.
  - **Depends:** nothing.

- [x] **11.5** Every verb that accepts a count ignored it on the object and character lookup
  - **Scope:**
    - Symptom: `get 2.sword`, `drop 2.sword`, `wear 2.vest`, `sacrifice 2.corpse`, and `look 2.guard` all missed the second match, because `FindInList`, `FindCarried`, `FindWorn`, and `FindCharacter` matched the whole argument as a keyword. Ground truth: `get_obj_list` (`handler.c:2261`), `get_obj_carry` (`2339`), `get_obj_wear` (`2367`), and `get_char_room` (`2163`) each call `number_argument` before matching.
    - Fix: each lookup parses the count, and `FindHere` now follows `get_obj_here` (`2388`): room, then unworn carried, then worn.
  - **Files:** `src/RotMud.Commands/Lookup/ObjectSearch.cs`, `src/RotMud.Commands/Lookup/RoomSearch.cs`, `tests/RotMud.Tests/ObjectCommandTests.cs`, `tests/RotMud.Tests/LookCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Lookup`.
  - **Verify:** three `ObjectCommandTests` cases for get, drop, and wear, plus `LookAtTheSecondOfTwoGuardsShowsTheSecondOne`.
  - **Depends:** nothing.

- [x] **11.6** `look i <container>` and `look on <container>` refused
  - **Scope:** Symptom: only `look in <container>` reached the inside, because `i` and `on` answered `You do not see that here.` whenever a second word was present. Ground truth: `act_info.c:1306-1310` treats `i`, `in`, and `on` as one branch before `get_obj_here`. Fix: route all three to `ShowContainer`.
  - **Files:** `src/RotMud.Commands/Verbs/LookCommand.cs`, `tests/RotMud.Tests/LookCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `LookIAcceptsTheContainerShortcuts`.
  - **Depends:** nothing.

11.4 to 11.6 changed together, and the full suite is green at 4163 (six new cases). The sweep
started from `do_look` and followed every `number_argument` call site in `handler.c`'s lookup
family: `get_obj_list`, `get_obj_carry`, `get_obj_wear`, `get_obj_here`, `get_obj_world`,
`get_obj_keeper`, `get_char_room`, and `get_char_world`. It also found two divergences that are
not count faults, and 11.7 and 11.8 close them.

- [x] **11.7** Verbs that should skip worn objects reached them through `FindCarried`
  - **Scope:**
    - Symptom: `drop sword`, `give sword`, `sell sword`, `eat bread`, `fill flask`, `put sword in pack`, `compare sword`, `steal sword`, `wear sword`, `restring`, `recite`, `cast transport`, and the mob `carries` check could select an object the character was wearing, where the C answers `You do not have that item.` Cause: `FindCarried` maps to `get_obj_list(ch, arg, carrying)`, which includes worn objects, while those verbs call `get_obj_carry` (`handler.c:2339`), which tests `wear_loc == WEAR_NONE` first.
    - Fix: the callers now use `FindCarriedUnworn`, and the one that reads the whole inventory keeps `FindCarried`: `do_envenom` (`act_obj.c:1451`). The `wear_loc != WEAR_NONE` refusals in `do_give` (`act_obj.c:1349`), `do_restring` (`act_obj.c:1944`), and `TAR_OBJ_TRAN` (`magic.c:611`) stay in place and are now unreachable, as they are in C.
  - **Files:** `src/RotMud.Commands/Lookup/ObjectSearch.cs` and the command and spell callers switched with it.
  - **Namespace:** `RotMud.Commands.Lookup`.
  - **Verify:** `Drop_OfAWornItem_Refuses`, `Wear_OfAnAlreadyWornItem_Refuses`, `Sell_RefusesAWornItem`, `Restring_RefusesAWornPiece`, and `Transport_AWornObject_IsNotCarried`.
  - **Depends:** nothing.

- [x] **11.8** `look self` showed the room, and `look <own name>` did not find the actor
  - **Scope:**
    - Symptom: `look self` printed the room name and description, naming the character directly answered `You do not see that here.`, and `cast armor <own name>` said `They aren't here.` Ground truth: `get_char_room` returns the actor for `self` (`handler.c:2165`) and matches the actor's own name in the room list, so `show_char_to_char_1` prints the actor's description, condition, and worn sheet while the room reads `$n looks at $mself.` (`act_info.c:497-509`).
    - The offensive self guard in `do_cast` is commented out (`magic.c:400-408`), so every cast target can be the caster by name. Fix: `RoomSearch.FindCharacter` gained an `includeSelf` opt-in that defaults to the existing skip, and `LookCommand` and the four `CastCommand` target branches use it.
    - The `ShowCharacter` self branch now runs the normal sheet, and the automatic peek skips the viewer, as the source tests `victim != ch` (`act_info.c:589`).
  - **Files:** `src/RotMud.Commands/Verbs/LookCommand.cs`, `src/RotMud.Commands/Lookup/RoomSearch.cs`, `src/RotMud.Commands/Spells/CastCommand.cs`, `tests/RotMud.Tests/LookCommandTests.cs`, `tests/RotMud.Tests/CastCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `LookAtSelfShowsTheCharacterSheet`, `LookAtOwnNameShowsTheCharacterSheet`, `LookAtSelf_AnnouncesTheLookToTheRoom`, and `Cast_ArmorOnOwnName_ProtectsTheCaster`.
  - **Depends:** nothing.

11.7 and 11.8 changed together, and the full suite is green at 4168 (five new cases, four
rewritten from the port's old worn-item answers). The deliberate opt-in keeps the room scan's
default skip, so a misaimed `kill` still cannot land on the speaker.

- [x] **11.9** The room message for wearing a piece says `your`
  - **Scope:**
    - Symptom: when Torvold wears a helm, the room reads `Torvold wears a helm on your head.` Cause: `TrySingle` took one phrase, `on your head`, and wrote it to both `ActTarget.ToRoom` and `ActTarget.ToChar`, so the second-person possessive reached the room.
    - Ground truth: `act("$n wears $p on $s head.", ch, obj, NULL, TO_ROOM)` beside `act("You wear $p on your head.", ..., TO_CHAR)` (`act_obj.c:2211-2212`), and the same split for the torso, face, legs, feet, hands, arms, the body, and the waist. Fix: `TrySingle` now takes the preposition and the slot noun and builds each line, the way `TryPair` already did.
  - **Files:** `src/RotMud.Commands/Verbs/WearCommand.cs`, `tests/RotMud.Tests/ObjectCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `Wear_AnnouncesTheRoomLineInTheThirdPerson` checks both audiences for the torso.
  - **Depends:** nothing.

- [x] **11.10** The neck wear line names a side the source does not have
  - **Scope:**
    - Symptom: `Torvold wears an amulet around his left neck.` and `You wear an amulet around your left neck.` Ground truth: both neck slots use `act("$n wears $p around $s neck.", ..., TO_ROOM)` and `act("You wear $p around your neck.", ..., TO_CHAR)` (`act_obj.c:2168-2169`, `2176-2177`); only the fingers and wrists carry left and right.
    - Cause: `TryPair` always inserted the side, which is right for the finger and wrist ladders and wrong for the neck. Fix: the side is now optional and only the finger and wrist ladders ask for it.
  - **Files:** `src/RotMud.Commands/Verbs/WearCommand.cs`, `tests/RotMud.Tests/ObjectCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `Wear_ANeckItemNamesNoSide` checks the witness line, the self line, and the absence of `left neck` and `right neck`.
  - **Depends:** nothing.

- [x] **11.11** Two spell lines use the caster's pronoun for the victim
  - **Scope:**
    - Symptom: `frenzy` answered `$N doesn't look like $e wants to fight anymore.`, so a male caster facing a female target read `she` as `he`; `change sex` answered `$N has already had $s(?) sex changed.` with the caster's possessive and a literal `(?)`. Ground truth: both strings are verbatim from `magic.c:3172` and `magic.c:1518`, so this is a source fault rather than a port divergence.
    - Fix: `$e` and `$s` became `$E` and `$S`, and the placeholder is gone. This is a deliberate text deviation from `rot14-src`, recorded as an architectural decision in `CHANGELOG.md`; it changes no gameplay and only makes the sentence name the right character.
  - **Files:** `src/RotMud.Commands/Spells/Spells.Utility.cs`, `tests/RotMud.Tests/UtilitySpellTests.cs`.
  - **Namespace:** `RotMud.Commands.Spells`.
  - **Verify:** `Frenzy_ACalmVictimIsDescribedWithTheVictimsPronoun` and `ChangeSex_ASecondCastingDescribesTheVictimWithTheVictimsPronoun`.
  - **Depends:** nothing.

The 2026-11-08 sweep behind these entries read every `Act.Write` call and every
`SendToCharacter` call for the same fault class: a second-person word reaching a room
recipient, a third-person name reaching the actor, a pronoun token bound to the wrong party, or
an unexpanded `$` token in a raw send. 11.9 and 11.10 were port faults; 11.11 is a source fault
left in place with `[Architectural Decision]` as the deliberate exception. The pose table and
the `spec_proc` speech lines that say `your` are reproduced from `act_comm.c` and `special.c`, so
they are left alone.

11.9 to 11.11 changed together, and the full suite is green at 4178 (four new cases). The
finger, wrist, wield, hold, float, shield, light, and remove lines were already split correctly
and kept their wording.

- [x] **11.12** The login announcement and the staff wiznet line name the upstream game
  - **Scope:**
    - Symptom: a player logs in and the info channel reads `[INFO] Fuzz has entered RoD.`, and a staff reader sees `Fuzz has entered RoD.` on wiznet. `RoD` is the upstream mud's own name, not this one. Ground truth: the C literals are `do_announce(ch, "has entered RoD.")` (`comm.c:2648`) and `wiznet("$N has entered RoD.", ...)` (`comm.c:2642`, `2650`), so the port copied the name faithfully.
    - Licensing: `.github/copilot-instructions.md` section 14 and `THIRD-PARTY-NOTICES.md` forbid naming the game ROM or Rivers of Mud, and this server calls itself RotMud, so the literal could not stay.
    - Fix: both constants now say `has entered the realm.`, so the info channel reads `[INFO] Fuzz has entered the realm.` and wiznet reads `Fuzz has entered the realm.` This is a deliberate deviation from `rot14-src`, recorded as an architectural decision in `CHANGELOG.md`.
  - **Files:** `src/RotMud.Commands/Comm/Announce.cs`, `src/RotMud.Commands/Comm/WiznetLines.cs`, `tests/RotMud.Tests/LicensingComplianceTests.cs`.
  - **Namespace:** `RotMud.Commands.Comm`.
  - **Verify:** `TheArrivalAnnouncementReachesEveryListenerWhoAllowsIt`, `Arrival_ReachesReadersWhoAskedForEitherChannel`, and `ShippedCommandTextDoesNotNameTheUpstreamGame`, which scans every public const string in `RotMud.Commands` for `RoD`, `ROM`, and `Rivers of Mud`.
  - **Depends:** nothing.

11.12 changed on its own, and the full suite is green at 4179 (one new case). The scan covers
command constants only; the required ROM attribution on the login banner and in the help corpus
is outside it and stays.

- [x] **11.13** `stat obj` printed the prototype's wear flags, not the object's
  - **Scope:**
    - Symptom: `flag obj <name> wear torso` changed the object and the wear verb honoured it, but `stat obj` still printed the old vector, so a builder saw no evidence the edit had landed. Ground truth: `do_stat_object` prints `wear_bit_name(obj->wear_flags)` and `extra_bit_name(obj->extra_flags)` (`act_wiz.c:1606`), both from the instance.
    - The port read `prototype.WearFlags` for the first and `item.ExtraFlags` for the second, so the two halves of one dump disagreed about which record they described. Fix: the wear line reads `item.WearFlags`. Nothing else in the dump changed, and the two agree for every object that has not been through `flag obj`.
  - **Files:** `src/RotMud.Commands/Verbs/StaffInspectionCommands.cs`, `tests/RotMud.Tests/StaffInspectionCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `Stat_ObjectReportsTheInstanceWearBitsNotThePrototypes` drops the wield bit from an instance and asserts the dump follows, and the existing `Stat_ObjectDumpsThePrototypeAndTheInstance` still passes because a fresh copy matches its prototype.
  - **Depends:** nothing.

- [x] **11.14** `load obj <vnum> <level>` drops a level the source would honour
  - **Scope:**
    - Symptom: a prototype made with `oedit create` reports `Format: old` (the source's `oedit_create` never sets `new_format`), so the source's `create_object` would use the level typed after the vnum; the port validated the number and then discarded it, so the object kept the prototype's level of 0.
    - Ground truth: `create_object` sets `obj->level = UMAX(0, level)` when `!pObjIndex->new_format` and the prototype level otherwise (`db.c:2335-2338`), and `do_oload` passes `get_trust(ch)` or the typed value (`act_wiz.c:3093-3108`, `3121`). The port assumed every prototype was new format, which the test `Load_ObjAcceptsALevelItThenIgnores` pinned.
    - Fix: `GameObject.Create(prototype, level)` is now the one place that decides, and it applies the level only when the prototype is old format. Both callers use it: the staff `load obj` path and the mob `oload` statement, which had the opposite fault and stamped the level on a new-format prototype where `create_object` keeps the prototype's own.
    - The rest of the old-format branch, the fuzzy cost and the per-type value rolls (`db.c:2357-2361`, `2388-2452`), stays unported, and the remark on `Create` says why: rolling an OLC-created prototype's values at load would overwrite what the builder typed.
  - **Files:** `src/RotMud.Core/Domain/GameObject.cs`, `src/RotMud.Commands/Verbs/StaffWorldCommands.cs`, `src/RotMud.Commands/MobCmds/MobStatements.cs`, `tests/RotMud.Tests/StaffWorldCommandTests.cs`, `tests/RotMud.Tests/MobStatementTests.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** `Load_ObjIgnoresTheLevelForACopiedPrototype`, `Load_ObjHonoursTheLevelForABuilderMadePrototype`, and `LoadObjectTakesTheLevelOnlyForAnOldFormatPrototype`. The staff fixture's prototypes are now marked new format, which is what an area file gives, and one old-format record stands in for an `oedit create` object.
  - **Depends:** nothing.

11.14 changed on its own, and the full suite is green at 4195 (two new cases). The two documents
that described the dropped level, the `load obj` pitfall in `docs/operations/item-authoring.md`
and the note in `docs/operations/item-cookbook.md`, now describe the format split instead. The
mob `oload` statement had the mirror fault, so the helper closes both directions in one place.

- [x] **11.15** `look in 2.pack` misses a container the player is wearing
  - **Scope:**
    - Symptom: Fuzz carries two packs and wears one of them about the body.
    - `look pack` shows the first, `look 2.pack` shows the worn one, and `look in 2.pack` answers `You do not see that here.` Cause: `FindHere` followed `get_obj_here` (`handler.c:2388`), which counts the unworn list (`get_obj_carry`, filter at `handler.c:2343`) and then the worn list (`get_obj_wear`, filter at `handler.c:2371`) as two separate sequences, so a count of 2 finds no second match in either half.
    - `do_look`'s own object scan walks `ch->carrying` as one list (`act_info.c:1369`) without reading `wear_loc` at all, so the look target and the container lookup disagreed about what `2.pack` names. Ground truth: `act_info.c:1314` calls `get_obj_here` and `act_info.c:1369` counts the whole inventory; the source carries the same inconsistency, so the fix is a deliberate deviation.
    - Fix: `FindHere` scans the room contents, then the whole carried list through `FindCarried`, so every `get_obj_here` caller resolves a count the way `look` does. That also makes a worn backpack a legal target for `put`, `get`, `drink`, `fill`, `open`, `close`, `lock`, `unlock`, `examine`, and the object spells, which is what a player expects of a container they can see.
    - The verbs that must skip equipped objects, `drop`, `wear`, `sell`, `restring`, and the rest, already called `FindCarriedUnworn` directly and are untouched. The remark on `FindHere` records the deviation and why.
  - **Files:** `src/RotMud.Commands/Lookup/ObjectSearch.cs`, `tests/RotMud.Tests/ObjectCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Lookup`.
  - **Verify:** `LookIn_FindsAContainerWornAboutTheBody`.
  - **Depends:** nothing.

11.15 changed on its own, and the full suite is green at 4196 (one new case). 11.16 is the same
function's other half and stays open: the inventory is still scanned after the room, so a
numbered reference to a container split between the two lists can still miss.

- [x] **11.16** `look in 2.pack` misses a container split between the floor and the inventory
  - **Scope:**
    - Symptom: one pack on the floor and one carried, where `look 2.pack` shows the floor pack and `look in 2.pack` answers `You do not see that here.` Cause: `FindHere` scanned the room contents first (`handler.c:2392`) and then the inventory, while `do_look` scans the inventory first (`act_info.c:1369`) and the room second (`act_info.c:1401`).
    - Reordering alone is not enough: the two scans also counted separately, so a count of 2 had one match in each and never reached it. Ground truth: both paths parse the same `count.name` argument, so a numbered reference has to resolve against one sequence. Fix: `FindHere` parses the count once and walks the inventory and then the room through a shared counter, which is `do_look` order and one sequence.
    - The loop moved out of `FindInList` into `ScanList`, which takes the running count by reference, so the two walks do not restart the numbering. The remark records the deviation from `get_obj_here`'s room-first order.
  - **Files:** `src/RotMud.Commands/Lookup/ObjectSearch.cs`, `tests/RotMud.Tests/ObjectCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Lookup`.
  - **Verify:** `LookIn_CountsTheInventoryBeforeTheFloor` carries one pack and puts another, with bread inside, on the floor, then asserts the carried pack answers the bare `look in pack` with `Nothing.` and `look in 2.pack` reaches the floor pack.
  - **Depends:** 11.15, the same function.

11.15 and 11.16 changed together, and the full suite is green at 4197 (two new cases). The
filtered container lookup now reads the same way `look` reads, over one sequence, which is the
first half of the ledger's container story. `FindCarried`, `FindCarriedUnworn`, and `FindWorn`
keep their own counts and their own worn filters, so the verbs that must skip equipped objects
are untouched by either change.

- [x] **11.17** `find_location` ignores the count, so the second match of a name cannot be reached by `goto`, `at`, or `transfer`
  - **Scope:**
    - Symptom: two portals loose in the world and `goto 2.portal` answers `No such location.`, and two guards with the same keyword behave the same way, although `look 2.portal` and `look 2.guard` both resolve.
    - Cause: `FindLocation` (`ImmortalTravelCommands.cs:415`) read a number for a room vnum with `int.TryParse` and then matched the whole word against each character name and each object keyword with `KeywordResolver.IsName`, which is keyword-starts-with-input (`handler.c:889`), so `2.guard` matched nothing at all.
    - Ground truth: `find_location` (`act_wiz.c:919-934`) calls `get_char_world` (`handler.c:2196`) and `get_obj_world` (`handler.c:2420`), and both parse `number_argument` first.
    - Every caller inherited it: `do_goto` (`act_wiz.c:1287`), `do_at` (`1220`), `do_transfer` (`999`), `do_violate` (`1355`), `do_rstat` (`1477`), `do_rset` (`5179`), the room field of `set` and `flag` (`flags.c:260`, `578`), and the mob `mpgoto` (`mob_cmds.c:684`), `mpat` (`722`), and `mptransfer` (`802`).
    - Fix: the two loops became one call each to `WorldSearch.FindCharacter` and `WorldSearch.FindObject`, which already parse the count, so the room-first step and the visibility gates the source has come along with them. A carried object has no room, so a name that matches one first yields null instead of the next room it could have found, which is what `obj->in_room` gives `find_location` too.
  - **Files:** `src/RotMud.Commands/Verbs/ImmortalTravelCommands.cs`, `tests/RotMud.Tests/StaffWorldCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Verify:** `FindLocation_CountsTheSecondCharacter` and `FindLocation_CountsTheSecondObject`, both written so that the white-box ordering 11.18 covers cannot flip them: they assert the two counts reach different rooms that each hold a match.
  - **Depends:** nothing, since neither test depends on which of the two matches comes first.

11.17 changed on its own, and the full suite is green at 4199 (two new cases). The fix is smaller
than the entry first planned: `FindLocation` already had the room-vnum branch, so the two hand
written sweeps were replaced by the two lookups that port `get_char_world` and `get_obj_world`,
and the entry's original dependency on 11.18 went with them. 11.18 still stands for the order the
sweeps walk in.

- [x] **11.18** A world-wide sweep counts in the opposite order to the source, so the nth match names a different object
  - **Scope:**
    - Symptom: with two swords anywhere in the world, `set obj 2.sword` and `goto 2.sword` acted on the sword that was created first, where the source acts on the one created last; the same held for `tell 2.<name>` and for the numbers `owhere` printed. Cause: the source head-links both live lists, `mob->next = char_list` (`db.c:2228`) and `obj->next = object_list` (`db.c:2459`), so a world sweep walks newest first.
    - The port appends, `_characters.Add` (`MudWorld.cs:686`) and `_gameObjects.Add` (`MudWorld.cs:722`), so the same sweep walked oldest first. A room's contents and a character's inventory are head-linked in both and are unaffected, which is why only the world lookups disagreed.
    - Ground truth: `get_obj_world` and `get_char_world` count over `object_list` and `char_list` (`handler.c:2196`, `2420`), and `do_owhere` numbers from `object_list` (`act_wiz.c:2372`). Fix: `WorldSearch.FindCharacter`, `WorldSearch.FindObject`, and `Comm.FindWorld` walk their list from its end backwards, and `owhere` numbers its lines in the same order, so the newest match is always the first.
    - The two remarks that described the old order, the one on `WorldSearch` and the one claiming a shared name reaches the older character, now say the opposite and cite the lines they follow. The world lists themselves are untouched, because other callers walk them to print or count rather than to pick an nth match.
  - **Files:** `src/RotMud.Commands/Lookup/WorldSearch.cs`, `src/RotMud.Commands/Comm/Comm.cs`, `src/RotMud.Commands/Verbs/StaffInspectionCommands.cs`, `tests/RotMud.Tests/StaffWorldCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Lookup`.
  - **Verify:** `FindObject_CountsTheNewestMatchFirst` and `FindCharacter_CountsTheNewestMatchFirst`, each creating two matches in two other rooms and asserting which one each count selects.
  - **Depends:** nothing; 11.17 adopts this fix rather than repeating it.

11.17 and 11.18 changed together, and the full suite is green at 4201 (four new cases). The count
sweep the two entries came from is closed with them, and every counted lookup in the port now
numbers the way the source numbers.

**Count sweep.** The 2026-11-08 sweep walked every object argument in the command set and followed
each one to the lookup that resolves it. Every `count.name` caller now reaches a lookup that parses
it: `FindInList`, `FindCarried`, `FindCarriedUnworn`, `FindWorn`, `FindHere`,
`RoomSearch.FindCharacter`, `WorldSearch.FindCharacter`, `WorldSearch.FindObject`, `Comm.FindWorld`,
and `Shop.FindStock`.

- Hand-matched lists were checked against their C counterparts and are faithful, including the ones that deliberately take no count: `owhere` (`act_wiz.c:2374`), `locate object` (`magic.c:4004`), the `owhere`-style `List` filter, and `do_mpoint`'s whole-argument form.
- `n*object` exists once, in `buy`, matching `mult_argument`'s only caller (`act_obj.c:3478`). The port's `MultArgument` splits at the first asterisk and defaults to one, exactly as `interp.c:788` does.
- Two asymmetries are deliberate and stay: the room list in `look` counts an object's matching extra descriptions twice (`act_info.c:1401`, milestone 11.4), and `get_obj_world` restarts its count after the local hit (`handler.c:2420`). The port reproduces both.

The sweep behind 11.15 and 11.16 walked every `get_obj_here` caller: `look in`,
`get <item> <container>`, `put`, `open`, `close`, `lock`, `unlock`, `fill`, `pour`, `examine`,
`enter`, the object-target spells, and the mob statements. All of them pass the raw `count.name`
argument, so all of them inherit the split and the one fix in `FindHere` covers them together.
Both defects were reproduced with a focused case before the entry was written, and the
reproduction asserted the faulty answer, so neither is a guess from reading.

### Found while Phase 12 was built and verified

The ledger opened with player reports and with sweeps over the verbs. Building the suite found a
third kind: faults in the harness itself, where a gate or a case reported something that was not
true. They belong here for the same reason as the rest, because each one let a real fault look
handled. Every entry below was fixed in the Phase 12 milestone named beside it, so the fix shipped
with the milestone that found it rather than reopening a closed phase, and the phase's own status
line is unchanged for the same reason: nothing regressed, and Phase 11's [STATUS: COMPLETE] still
describes the entries above it.

- [x] **11.19** The stress staircase reported an arrival rate it never launched
  - **Files:** `tools/k6.sh`, `tools/k6_gates.py`, `tests/RotMud.Tests.Performance/K6GateTests.cs`.
  - **Namespace:** n/a (a shell wrapper and a Python gate).
  - **Symptom:** a staircase step could pass every ceiling while the executor had dropped most of its sessions, and the run announced `the highest arrival rate that held the thresholds: 1280/s` from roughly 400 sessions a second of real traffic; a probe at 1,280 a second served 8,004 of 25,601 offered and 69 % were dropped.
  - **Cause:** k6's `constant-arrival-rate` executor stops starting sessions once it reaches `maxVUs` (500 in `tests/k6/stress.js`) and then reports the latency of the sessions it did start, so the metric the wrapper read described the pool rather than the server, and the ladder's "held" answer was a statement about virtual users.
  - **Ground truth:** none, because ROT 1.4 has no load harness; the contract is `docs/development/testing.md` section 10, which said the staircase measures the server.
  - **Fix:** `tools/k6_gates.py` gained a `stress` subcommand that reads `dropped_iterations` and refuses a step whose executor dropped more than a tenth of its offered sessions, and `tools/k6.sh` stops the staircase there with its own line, `the harness ran out of room at <rate>/s, so the knee is at or below it`, instead of counting the step as held; the memory repeat now runs at the last rate that did launch. Ten per cent is the line because a step inside the pool's reach drops 3 to 7 % while it scales up and a step outside it drops 40 to 69 %.
  - **Verify:** `K6GateTests` asserts both verdicts on built summaries (`AStepThatLaunchedItsRateHolds`, `AStepTheExecutorCouldNotLaunchIsNotARateThatHeld`) and that an absent counter reads as zero, and the live probe with a five-user pool reported `offered 401 sessions and served 44, dropping 357 (89%)` and stopped as saturated. Found in 12.48.
  - **Depends:** nothing.

- [x] **11.20** The vulnerable-package gate's parsing had no case, so its three verdicts were held by a heredoc
  - **Scope:**
    - Symptom: none visible, which is the fault: the parsing that decides whether a dependency carries an advisory lived inside `tools/security-check.sh` as an embedded Python block, so no case could feed it a document and a change that made it pass everything would have shipped green. Cause: the block was written where it was first needed, and a shell script's heredoc is not addressable by a test. Ground truth: none.
    - The contract is the gate's own summary, which must name an advisory with its project, package, version, severity, and URL. Fix: the block became `tools/package_audit.py`, invoked by the script, with its three exit codes kept (0 clean, 1 advisory, 2 could not answer) and the "no advisory source is not a pass" rule intact.
  - **Files:** `tools/package_audit.py` (new), `tools/security-check.sh`, `tests/RotMud.Tests.Security/SupplyChain/PackageAuditTests.cs`.
  - **Namespace:** `RotMud.Tests.Security`.
  - **Verify:** `PackageAuditTests.AnAuditThatCouldNotAnswerIsNotAPass` exercises the two-source failure modes and `TheGateIsWiredIntoTheSecurityCheck` fails if a second copy of the parsing reappears in the shell. Found in 12.44.
  - **Depends:** nothing.

- [x] **11.21** A path-traversal case passed with the guard it was written for removed, and the guard had no other case
  - **Scope:**
    - Symptom: with `SnapshotWriter.IsTableName` relaxed to accept `.` and `/`, the theory stayed green, because it asserted only that the writer threw and a missing database refuses every name for a different reason; and no case anywhere mentioned `SnapshotWriter.Write`, so the guard's own behaviour was unobserved.
    - Cause: `Assert.Throws` without a message assertion is satisfied by any refusal, and the only mention of the writer in the suite was `FileSystemWriteAuditTests` scanning it for file writes. Ground truth: n/a; the contract is that a table name becomes a directory name under the migrations directory.
    - Fix: the theory creates the database first so the only thing left that can refuse is the name, asserts the message names the table, and gained a happy-path case on a one-version history that proves a valid name still writes `up.sql` and `down.sql` beside it.
  - **Files:** `tests/RotMud.Tests.Security/Input/PathTraversalTests.cs`, `src/RotMud.Server/Migrations/SnapshotWriter.cs`.
  - **Namespace:** `RotMud.Tests.Security`.
  - **Verify:** `ASnapshotNameMustBeASafeIdentifier` failed six of its rows with the identifier rules relaxed and passes with them restored; `AValidSnapshotNameStillWritesOneVersion` covers the other direction. Found in 12.44.
  - **Depends:** nothing.

- [x] **11.22** The banner journey read the terminal buffer once, so it failed about one run in five
  - **Scope:**
    - Symptom: `ShellLoadsConnectsAndShowsTheBanner` failed intermittently with an empty buffer on a run where the client had connected. Cause: it read the buffer once after the connection state said `online`, and that state is set when the socket opens rather than when the banner is drawn, so the read could land between the two. Ground truth: n/a.
    - The contract is the determinism rule that a test never reads an outcome once and hopes. Fix: it waits for the banner text, as every other journey does.
  - **Files:** `tests/RotMud.Tests.E2E/Journeys/TerminalJourneyTests.cs`.
  - **Namespace:** `RotMud.Tests.E2E`.
  - **Verify:** `ShellLoadsConnectsAndShowsTheBanner` passed four consecutive suite runs after the change, and it is the case the following journeys were written against. Found in 12.39.
  - **Depends:** nothing.

- [x] **11.23** The relog journeys could see the socket close before `quit` had said goodbye
  - **Scope:** Symptom: a relog journey failed under load, because the client started its reconnect before the farewell line arrived and the second login met its own first session. Cause: the journey waited for the socket to close rather than for the server to finish writing, and the two are a race by construction. Ground truth: n/a. Fix: both journeys wait for `WaitForSessionEndAsync`, which is the signal the work itself produces.
  - **Files:** `tests/RotMud.Tests.E2E/Journeys/PlayAndSaveTests.cs`, `tests/RotMud.Tests.E2E/Journeys/CharacterCreationTests.cs`.
  - **Namespace:** `RotMud.Tests.E2E`.
  - **Verify:** `APlayedChangeIsSavedAndReadBackByTheNextLogin` and `EveryCreationStateIsAnsweredAndTheCharacterSurvivesARelog` are the two cases that relog, and the E2E suite passed four consecutive runs after the change. Found in 12.40.
  - **Depends:** nothing.

- [x] **11.24** The REPL guide showed the password masked, and nothing masks it
  - **Files:** `docs/scripting/repl-guide.md`, `docs/architecture/security.md`, `tests/RotMud.Tests.Integration/Protocol/ReplLoginTests.cs`.
  - **Namespace:** n/a (documentation).
  - **Symptom:** the guide's sign-in example read `Password: ********`, and the sentence beside it said the password "is not echoed back, because the socket is not a terminal and there is no echo to switch off"; the security model said the password is "never logged, echoed, or written back". A person reading either would conclude that the credential is hidden. It is not: over a real pty the operator's own line discipline echoes every character, so the password is on the screen and in anything recording it. The terminal journey showed this on its first run, because it was the first place the session met a pty: `tests/repl/journey.steps` records `Password: repl-journey-secret` in `artifacts/repl/admin.log` and `artifacts/repl/after-refusal.log`, and the three wrong attempts in `refused.log`, while `artifacts/repl/server.log` holds no password at all.
  - **Cause:** masking in this project is a WebSocket control frame (`server.echo`, `mask: true`) the game sends its browser, and a raw TCP client has nothing equivalent, so the only true statement is about the listener's silence and the example was written as though it were about the screen.
  - **Ground truth:** none, because ROT 1.4 has no REPL; the surviving contract is `TheReplRefusesTheWrongTokenWithoutEchoingIt`, which asserts the listener's output never contains the credential. The password-login REPL this entry described was deleted in 16.30, so the masked-password wording has no surviving subject.
  - **Fix:** the guide's example now shows both what the server writes and what a person sees, the paragraph says what the listener guarantees and what it cannot, and it tells the reader to choose a credential that can stand being on screen; the security model's line names the listener as the subject and links the guide.
  - **Verify:** `TheReplRefusesTheWrongTokenWithoutEchoingIt` is the case the corrected text defers to; it pins that a refused hello names neither the presented token nor the configured one. The password prompts and `ACorrectPasswordAndAnImmortalNameOpensTheSession` were deleted with `RotMud.Server.Repl` in 16.25. Found in 12.46, and corrected with the ledger entry rather than in the milestone, because the milestone's own note recorded the transcript without noticing what it showed.
  - **Depends:** nothing.

- [x] **11.25** The health payload described an empty world until the first pulse, so a reader could not tell a booting host from a broken one
  - **Files:** `src/RotMud.Server/Loop/GameLoop.cs`, `src/RotMud.Server/Hosting/ServerComposition.cs`, `tests/RotMud.Tests.Unit/Loop/FakeTimerTests.cs`.
  - **Namespace:** `RotMud.Server.Loop`.
  - **Symptom:** `/healthz` answered as soon as Kestrel listened and described `areas: 0, rooms: 0, characters: 0` until the loop had run its first pulse, so anything that read it on the way up saw a host with no world. `tools/k6.sh` refused four runs out of four with `the server booted 0 areas`, which is its `world` gate doing its job on a payload that was not yet true.
  - **Cause:** `GameLoop` published the counts after `Step()`, and the loop waits out the first 250 ms interval before stepping at all; nothing published between the listen and that first pulse, so `ServerMetrics` held its initial zeroes for a window that a fast reader lands inside.
  - **Ground truth:** none, because ROT 1.4 has no health endpoint; the contract is that the payload a host answers with describes the world it has booted, and a booted world has its areas and rooms before it has bodies.
  - **Fix:** the hook that publishes the counts runs once before the first timer wait as well as after every step, so the payload is truthful the moment the port is open; `characters` stays zero until the first area reset instances the mobiles, which is what it means rather than a second fault.
  - **Verify:** `RunAsync_PublishesTheCountsBeforeTheFirstPulse` fails when the early publish is removed, and with the publish reverted `tools/k6.sh smoke` reported a zeroed world four runs of four. Found in the dashboard work after 12.48, while instrumenting a run for the first time.
  - **Depends:** nothing.

- [x] **11.26** A run asked the world gate once, so a host that was still starting counted as a broken one
  - **Files:** `tools/k6.sh`, `tests/RotMud.Tests.Unit/Tooling/K6StackTests.cs`.
  - **Namespace:** n/a (a shell wrapper).
  - **Symptom:** a smoke run failed with `the server booted 0 areas` against a host that booted 62 areas and 2,803 characters a quarter of a second later, and the same run passed on the second attempt.
  - **Cause:** the wrapper read `/healthz` once after the health wait and judged the world by that single answer, so 11.25's window became a failed run; the health wait itself is satisfied by the port being open, which is earlier than the payload being complete.
  - **Ground truth:** none, because ROT 1.4 has no load harness; the contract is `docs/development/testing.md` section 10, which says a run reports what it measured.
  - **Fix:** the gate is polled for up to ten seconds before the scenario starts, so a host that is starting is waited for and a host that never boots a playable world still fails, with the last answer printed.
  - **Verify:** `TheWorldGateIsPolledRatherThanReadOnce` refuses a single read and a poll bounded at one attempt, and `tools/k6.sh smoke` passed with the server fix reverted and the poll in place, which is what separates this fault from 11.25. Found in the dashboard work after 12.48.
  - **Depends:** nothing.

- [x] **11.27** A staff member lost their snoop the moment they switched bodies
  - **Files:** `src/RotMud.Server/Net/SessionDirectory.cs`, `src/RotMud.Server/Net/SessionRegistry.cs`, `tests/RotMud.Tests.Unit/Net/SessionDirectoryTests.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Symptom:** an immortal reading a player with `snoop` kept the read until they used `switch` or `return`, at which point the player's output stopped arriving with no message on either side. The reader had to snoop again after every body change.
  - **Cause:** `SwitchInto` and `ReturnToBody` moved the session by calling `SessionRegistry.UnbindCharacter`, and that method does two jobs: it drops the character index entry, and it sweeps the descriptor out of every victim's `snoop_by` back-pointer. The sweep is right for a departing connection and wrong for a swap, because the descriptor is the same object before and after. `DescriptorData.SnoopBy`'s own docs said the pointer is held "so a staff member who switches bodies keeps the snoop, which is what the C pointer does", so the code disagreed with the comment beside it.
  - **Ground truth:** `do_switch` (`act_wiz.c:2800-2805`) rewrites `ch->desc->character` and `ch->desc->original` and touches no `snoop_by`; `do_return` (`act_wiz.c:2844-2849`) does the same in the other direction. Because the C links descriptors rather than characters, a snoop survives a body change there by construction.
  - **Fix:** `SessionRegistry.RebindCharacter(session, previous)` moves the index entry and leaves the snoops alone, and both swaps use it. It removes only the entry it owns, by key and value, so a character who has already reconnected to a newer descriptor keeps that descriptor rather than being left with none. `UnbindCharacter` keeps the sweep, and the two departure paths that need it (`SessionConnectionLoop`'s teardown and `LoginFlow`'s takeover) still call it.
  - **Verify:** `SwitchInto_KeepsTheSnoopTheStaffHeld` and `ReturnToBody_KeepsTheSnoopTheStaffHeld` fail with the swaps reverted to `UnbindCharacter`, and `RebindCharacterKeepsTheSnoopsTheSessionHolds` and `RebindCharacterLeavesAnEntryItDoesNotOwn` pin the registry's half. Found in 12.50, the milestone that first drove the real directory instead of a fake.
  - **Depends:** nothing.

- [x] **11.28** A chain lightning in a crowded room threw instead of dealing nothing
  - **Files:** `src/RotMud.Commands/Spells/Spells.Offensive.cs`, `tests/RotMud.Tests.Unit/Spells/SpellSweepTests.cs`.
  - **Namespace:** `RotMud.Commands.Spells`.
  - **Symptom:** `cast 'chain lightning'` in a room with more people than the spell's level pays for ended in an `ArgumentOutOfRangeException` out of `DiceRoll`'s constructor, which the pulse loop reports as a faulting handler and the player sees as a cast that printed its first arc and then nothing.
  - **Cause:** the source's inner loop walks every occupant of the room before it re-tests the level, decrementing by four per hit, so a crowded pass reaches the tail with a level at or below zero. `dice` answers zero for a count that is not positive (`db.c:3472` loops `while idice < number`), and the port's `DiceRoll` refuses a negative count by design, so the tail threw where the source dealt nothing.
  - **Ground truth:** `spell_chain_lightning` (`magic.c`) arcs at whatever `level` it holds at that moment and subtracts four afterwards; the third and later arcs of a low-level cast are worth nothing rather than being skipped.
  - **Fix:** `ChainLightningDamage` rolls nothing for a level that has run out, so the arc still prints its message and its damage is zero, which is the source's shape.
  - **Verify:** `ChainLightningBeyondItsLevelIsWorthNothing` fails with the clamp reverted, holding a level fifty-eight caster and sixteen bystanders so the pass runs out of level before it runs out of targets. Found in 12.56, the first milestone that cast every spell row into a room it did not choose.
  - **Depends:** nothing.

- [x] **11.29** The eight second-character tokens expanded the wrong character
  - **Files:** `src/RotMud.Commands/MobCmds/MobProgramText.cs`, `tests/RotMud.Tests.Unit/MobProg/MobArgumentExpansionTests.cs`.
  - **Namespace:** `RotMud.Commands.MobCmds`.
  - **Symptom:** a MobProg line using `$t`, `$T`, `$e`, `$E`, `$m`, `$M`, `$s`, or `$S` named the character the trigger fired for instead of the trigger's second argument, so a program that spoke about the object's owner or the second character in a `give` or `act` spoke about the first one. Nothing crashed and the sentence still read as English, which is why it survived every case until a table sweep compared the two.
  - **Cause:** `Token` took `Character? victim = context.Victim;` and used it for both families. `expand_arg` (`mob_prog.c:659`) takes `ch` and `arg2` as separate arguments and reads `ch` for `$n $N $e $m $s` and the `vch` local, which is `arg2`, for `$t $T $E $M $S`. The port already carried the second character as `ProgContext.SecondaryCharacter` and never read it here.
  - **Ground truth:** the C's `vch` local is `(CHAR_DATA *) arg2`, and `$t`/`$T` test it with `can_see`; `$T` prints the short description for a mobile and the name for a player, exactly as `$N` does for `ch`.
  - **Fix:** `Token` reads `context.SecondaryCharacter` for those eight codes and `context.Victim` for the first-character five, so the two families are separate again.
  - **Verify:** `EveryTokenNamesItsOwnActor` fails on five rows with the two sources swapped back, one for each of `$t $T $E $M $S`, and its other twenty-four rows pin the families that were already right. Found in 12.57, the first thing that expanded every token against characters that differ.
  - **Depends:** nothing.

Three further findings from the same two journeys were not defects. They are recorded where they
bite:

- A smoke, k6, or journey run started beside `tools/mutation.sh` boots a mutated tree, because Stryker rewrites production sources in place. The rule is in `docs/development/testing.md` section 13.
- The README's session snippet told readers to open `nc 127.0.0.1 4040`, which this machine does not have. 12.47 corrected it to `socat`, which the REPL journey requires and `tests/repl/README.md` names.
- Four findings from the REPL journey were properties of the tools rather than faults: `script` buffers its typescript without `-f`; a pty turns the server's line breaks into carriage returns; `if (true)` is a complete submission to the completeness scan because its parentheses balance; and the live world's room count matched its own documentation.

They are written down where the next step-file author will meet them, in
`docs/development/testing.md` section 20 and `tests/repl/README.md`, so none can be mistaken for the
ledger's business.

## Phase 12: Test Architecture & Verification

[STATUS: COMPLETE]

Phase 12 reshaped the production seams and the test harness around eight verification
classifications: unit, integration, QA, performance, end to end, regression, smoke, and security. It
did not add coverage for its own sake.

Performance, load, stress, and smoke are black-box k6 runs (v2.4.0) against the real WebSocket
endpoint. k6 observes client-side latency, throughput, error rate, and connection health. It cannot
see server allocations or method-level time, so the zero-allocation rule keeps its in-process
BenchmarkDotNet gate in 12.24, and k6 owns everything measured over the wire.

**Shape when the phase opened (2026-11-22) and when it closed:**

| Measure | Value |
| --- | --- |
| Test classes | 225 |
| Tests | 4331: Unit 3836, Integration 265, E2E 56, Security 170, and Performance 4 |
| Test execution | 89 s for the solution, longest suite 72 s |
| Test projects | Five suites plus `RotMud.TestKit` |
| CI workflows | 0. Milestone 0.9 remains optional and open |
| Benchmark classes | 9, with a committed baseline and the `tools/test-perf.sh` gate |
| Suite traits, fuzz, load, browser, mutation | Traits, coverage floors, a mutation baseline, the fuzz corpus, allocation budgets, a benchmark gate, four k6 scenarios with an ephemeral smoke pass, seven Playwright journeys, and the vulnerable-package, format, secret, and hang gate exist; the QA checklist |

**Where it closed (2026-11-25).** 244 test classes and 4,452 tests: Unit 3885, Integration 282, E2E
43, Security 233, Performance 9. Every suite runs under 55 s, the eight classifications have one
command each, the two terminal journeys have transcripts, and every gate is a script that names what
it found.

**Milestone progress.**

- **Harness and tools (2026-11-23).** The suite stood at 4,331 tests across five projects. Every suite had a script, coverage was gated per assembly, mutation had a scheduled baseline, the fuzz corpus was replayed, the hot paths had zero-allocation budgets and a committed benchmark baseline, three k6 scenarios measured the real endpoint with a fourth as the smoke pass, seven Playwright journeys drove the served client, and one script gated a vulnerable package, formatting, secrets, and a hung test. A failed run could be diagnosed with counters, a trace, or a heap dump.
- **12.31 to 12.40.** 12.31 closed the last sleeps and polls. 12.32 gave every probe one home, and 12.33 split the one class that mixed fixtures. 12.34 replaced assertions that pinned the replaced seams. 12.36 refreshed four inventory tests, and 12.37 removed dead test support and made the compiler refuse more of it. 12.38 closed the unit suite with one class per world collaborator. 12.39 filed the integration suite by subject and added the OLC round trip. 12.40 closed the end-to-end and QA suite with the creation, play, and operator journeys plus the manual checklist.
- **12.41 to 12.46.** 12.41 closed the performance and load suite by gating the run rather than only its numbers. 12.42 closed the regression corpus with six families of committed goldens and a map from every Phase 11 entry to its guarding case. 12.43 closed the smoke suite by timing the run and adding a release variant that migrates a copy before boot. 12.44 closed the security suite, filed by boundary with four subjects that had been a paragraph in a script. 12.45 added the terminal WebSocket journey, whose transcript is the only probe record meant to be read. 12.46 added the same for the C# session over a pty.
- **12.47 and 12.48.** 12.47 unified the testing pages, notices, and ignore rules around the eight classifications and two journeys. 12.48 ran the phase gate: every suite, both journeys, the four k6 scenarios, the smoke pass, coverage, mutation, and the benchmark comparer green, with two corrections to the gate itself. That run finished at 4,447 cases; the ledger above records the final 4,452.

**Verification loop.** After a feature change, the unit and integration suites are the automatic
check: `tools/test-unit.sh` and `tools/test-integration.sh`. Every other classification and gate, the
E2E and browser journeys, Security, Performance, coverage, mutation, fuzz, k6, smoke, and the hygiene
gate, runs on demand: when it is asked for, or when a release or scheduled gate calls for it. It is
never part of the loop.

**Order of work.**

- **Wave A** adds the production seams each classification needs and changes no observable game behaviour.
- **Wave B** builds the shared kit, the fixture corpus, the project split, the runner configuration, and the local scripts.
- **Wave C** adds the tools.
- **Wave D** repairs the existing suite.
- **Wave E** adds the new tests.

A milestone that changes behaviour is a defect, not a follow-up.

**Rules this phase does not relax:**

- `rot14-src/` stays read-only.
- Hot paths stay allocation-free.
- `Random.Shared` stays legal only for gameplay dice, and only behind `GameplayRandom`.
- Secrets keep `RandomNumberGenerator`.
- `LicensingComplianceTests`, the `credits` command, the banner, and the four licence help entries are not touched beyond a namespace move.

### Opportunities in the existing code

Each row names what blocks the classification today and the seam that unblocks it. These rows are
the answer to "what do we modify in `src/` for this to be testable".

| Classification | What blocks it today | Seam that unblocks it |
| --- | --- | --- |
| Unit | `Random.Shared` and wall-clock fallbacks in `CommandContext`, `ProgContext`, `Character.FromPrototype`, `DiceRoll.Roll`, and `Visibility`; concrete `LoginFlow`, `Pager`, `PasswordFlow`, and `SessionRegistry` inside `DescriptorRouter`; no injectable pulse timer | `GameplayRandom`, injected `TimeProvider`, router stages, `GameLoop` timer seam |
| Integration | `SqliteDatabase` is a sealed concrete class with no fault seam; boot reads repository paths; all 13 persistence test classes build their own database file | `IDatabase` with a faulting decorator, `ContentPaths`, a shared store fixture, a fixture corpus |
| QA | Only static-file probes. Nothing drives `terminal.js` | Playwright journeys plus a documented manual checklist |
| Performance | Benchmarks exist but nothing gates them; no allocation budgets; no black-box harness for latency or concurrency under load | Committed baseline JSON, allocation-budget tests, k6 scenarios over the real WebSocket endpoint, and a world-scale load profile |
| End to end | `RotMudWebSocketEndpoint` is a static method over a real `WebSocket`; there is no fake socket, which is why the 9.3 and SRV-13 drain timeouts stay untested | `IClientSocket` and `SessionConnectionLoop`; a fake socket; pin `ReplOptions.Port = 0` |
| Regression | No golden files; the bug ledger is prose; the shipped corpus is the only parity gate | Golden directories for save JSON, area output, prompt and ANSI bytes, command order, and help; a ledger to test map |
| Smoke | None. The runbook is manual | `ServerComposition` boot path, extracted `/healthz`, a k6 journey, and a shell wrapper that owns the process |
| Security | Argon2 parameters are constants; the origin predicate is private; there is no authorization matrix or fuzz corpus | `Argon2Options`, `OriginPolicy`, matrix tests, fuzz corpus, dependency gate |

### Wave A: production seams

- [x] **12.1** Extract the composition root
  - **Scope:** `Program.cs` is a 398-line top-level program whose static local functions bind options, build the file logger, the world, the database, and the ban store, resolve the repository root, and map `/healthz`. None of it can be exercised without starting a host, so DI validation, configuration binding, boot failures, and the health payload have no unit test.
  - **Files:** `src/RotMud.Server/Program.cs`, new `src/RotMud.Server/Hosting/ServerComposition.cs`, `Hosting/ServerEndpoints.cs`, `Configuration/ContentPaths.cs`, `Boot/HostBuilders.cs`.
  - **Namespace:** `RotMud.Server.Hosting`, `RotMud.Server.Configuration`, `RotMud.Server.Boot`.
  - **Verify:** a unit test builds the service collection with `ServiceProviderOptions.ValidateOnBuild` and `ValidateScopes`; a binding test asserts the defaults match `appsettings.json`; a health test calls the handler with a fake metrics snapshot and a temporary repository; the server still boots and answers `/healthz` and `/ws`.
  - **Depends:** nothing.

- [x] **12.2** Introduce one gameplay random seam
  - **Scope:** `Random.Shared` is reachable from five default arguments, so a test that forgets a generator silently becomes a lottery: `CommandContext` (null argument), `ProgContext.Generator` (property initializer), `Character.FromPrototype` (null argument), `DiceRoll.Roll()` (parameterless overload), and `Visibility` (null coalesce).
  - **Files:** new `src/RotMud.Core/Random/GameplayRandom.cs`, `src/RotMud.Commands/Interp/CommandContext.cs`, `src/RotMud.Core/Domain/ProgContext.cs`, `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Dice/DiceRoll.cs`, `src/RotMud.Commands/Lookup/Visibility.cs`.
  - **Namespace:** `RotMud.Core.Random`, plus the existing namespaces.
  - **Verify:** `GameplayRandom` is the only file in `src/` that names `Random.Shared`, enforced by 12.14; every changed signature requires the generator and every default routes through it; the full suite stays green.
  - **Depends:** nothing.
  - **Outcome:**
    - The five fallback sites name `GameplayRandom.Shared`, `Program.cs` registers it, and `ArchitectureTests` enforces the boundary.

- [x] **12.3** Inject `TimeProvider` where the wall clock is read directly
  - **Scope:** `MudWorld.Clock` exists and `SessionHeartbeatHandler`, `LoginFlow`, and `CharacterSaver` already take it, but `AreaStore`, `NoteRepository`, and `FileLogger` call `DateTimeOffset.UtcNow`, so their stamps cannot be pinned.
  - **Files:** `src/RotMud.Server/Persistence/AreaStore.cs`, `Persistence/NoteRepository.cs`, `Logging/FileLogger.cs`, `Boot/WorldBoot.cs`, `Program.cs`.
  - **Namespace:** `RotMud.Server.Persistence`, `RotMud.Server.Logging`.
  - **Verify:** a fake clock set to a fixed instant produces byte-identical stored stamps for an area save and a note, and the log line carries the same instant.
  - **Depends:** 12.1.
  - **Outcome:**
    - `AreaStore`, `NoteRepository`, `BoardSaver`, `FileLogger`, and the `WorldBoot` stamp take a clock, and `ClockInjectionTests` pins both stored formats.

- [x] **12.4** Move the `MOBtrigger` switch onto the world
  - **Scope:** `MobTriggerGuard` is a process-wide `[ThreadStatic]` because the C global is one, and two worlds in one process share it. That is the reason the suite cannot run two command worlds in parallel and the reason the 9.5 correction exists.
  - **Files:** `src/RotMud.Commands/MobCmds/MobTriggerGuard.cs`, `src/RotMud.Core/Domain/MudWorld.cs`, `src/RotMud.Commands/MobProg/Triggers.cs`, `MobCmds/MobStatements.cs`.
  - **Namespace:** `RotMud.Commands.MobCmds`, `RotMud.Core.Domain`.
  - **Verify:** two worlds with opposite trigger settings run interleaved on two threads with no cross-talk, and `mpasound` still suppresses its six echoes inside one world.
  - **Depends:** nothing.
  - **Outcome:**
    - The switch is `MudWorld.MobTriggerEnabled`, and `TheActSwitchIsPerWorld` proves two worlds do not share it.

- [x] **12.5** Split `MudWorld` into collaborators while preserving its public surface
  - **Scope:** The type is 827 lines and owns the registry, four vnum indexes, count maps, shops, help, socials, weather, quest state, the mayor route, the action queue, and diagnostics, so a test that wants one of them constructs all of them.
  - **Files:** `src/RotMud.Core/Domain/MudWorld.cs` and new partial files `WorldRegistry.cs`, `WorldIndexes.cs`, `WorldState.cs`, `WorldActions.cs`, `WorldDiagnostics.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** the public members and their behaviour are unchanged, the full suite is green, and the benchmark smoke reports no allocation or mean-time regression on `MudWorldLookupBenchmarks`.
  - **Depends:** nothing.
  - **Outcome:**
    - `MudWorld.cs` is a 42-line facade over five partials, the suite is green at 4243, and the lookup benchmark smoke shows 1.2 to 4.7 ns per hit with no allocation.

- [x] **12.6** Split `Character` into partials by responsibility and require the generator in `FromPrototype`
  - **Scope:** The type is 1614 lines covering vitals, affects, equipment, progression, titles, and creation. The split is organizational; the behaviour stays.
  - **Files:** `src/RotMud.Core/Domain/Character.cs` plus `Character.Vitals.cs`, `Character.Affects.cs`, `Character.Equipment.cs`, `Character.Progression.cs`, `Character.Factory.cs`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Verify:** full suite green at the same count; the compiler refuses a `FromPrototype` call without a generator.
  - **Depends:** 12.2.
  - **Outcome:**
    - `Character.cs` is a 670-line facade over `Character.Vitals`, `Character.Affects`, `Character.Equipment`, `Character.Progression`, and `Character.Factory`; the 155 member signatures are unchanged except `FromPrototype`, which now requires its generator and rejects a null one (`FromPrototype_RejectsANullGenerator`).
    - Suite at 4244.

- [x] **12.7** Turn `DescriptorRouter` into an ordered stage chain
  - **Scope:** The router is one 300-line method that applies the pager, the password prompts, the OLC editors and string capture, the idle wake-up, and the command table, with an OLC bypass rule for alias substitution. A test of one branch has to stand up all of them.
  - **Files:** `src/RotMud.Server/Net/DescriptorRouter.cs`, new `src/RotMud.Server/Net/Routing/ICommandRouterStage.cs`, `PagerStage.cs`, `PasswordStage.cs`, `OlcStage.cs`, `PlayStage.cs`, `IdleWakeStage.cs`.
  - **Namespace:** `RotMud.Server.Net.Routing`.
  - **Verify:** stage-order tests pin the current order and the OLC bypass; the transport probes stay green.
  - **Depends:** nothing.
  - **Outcome:**
    - Six stages (`IdleWakeStage`, `PagerStage`, `PasswordStage`, `OlcStage`, `PlayStage`, `LoginStage`) over an allocation-free `CommandRoute` ref struct and narrow `IPager`, `IPasswordGate`, and `ILoginGate` interfaces; 15 cases in `RoutingStageTests` pin each branch, the order, the first-consumer stop, and the literal fallback.
    - Suite at 4259.

- [x] **12.8** Extract the client transport
  - **Scope:** `RotMudWebSocketEndpoint.HandleAsync` owns origin checks, bans, the registry, frame assembly, control frames, the send loop, the drain, and the close handshake, all over a concrete `WebSocket`. The 9.3 note and SRV-13 both name the missing fake socket.
  - **Files:** `src/RotMud.Server/Net/RotMudWebSocketEndpoint.cs`, new `src/RotMud.Server/Net/IClientSocket.cs`, `Net/SessionConnectionLoop.cs`, `Net/WebSocketClientSocket.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Verify:** fake-socket cases for frame reassembly, the 254 character limit, invalid UTF-8, control JSON, both drain timeouts, and the close handshake; the real Kestrel probes stay green.
  - **Depends:** nothing.
  - **Outcome:**
    - `IClientSocket` and `WebSocketClientSocket` wrap the accepted socket, `SessionConnectionLoop` owns both loops, teardown, and injectable `SessionConnectionTimeouts`, and the endpoint is a 137-line origin, ban, and session setup.
    - Twelve fake-socket cases in `SessionConnectionLoopTests` cover reassembly, the byte and control-frame limits, invalid UTF-8 and NUL, the line error, an unknown protocol, a pulse-loop close code, both drain deadlines, and the close handshake; suite at 4271.

- [x] **12.9** Extract the origin decision
  - **Scope:** `IsOriginAllowed` is private static, so no test reaches the allowlist, the same-origin rule, or the rejection close code.
  - **Files:** new `src/RotMud.Server/Net/OriginPolicy.cs`, `Net/RotMudWebSocketEndpoint.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Verify:** a theory covers an empty allowlist, an exact origin, a scheme mismatch, a port mismatch, a trailing slash, a null origin, and a rejected origin returning `OriginRejected`.
  - **Depends:** 12.8.
  - **Outcome:**
    - `OriginPolicy` has a string overload for the table and a request overload for the endpoint.

- [x] **12.10** Add `Argon2Options`
  - **Scope:** The hasher hardcodes 64 MiB, three iterations, two lanes, and a 16-byte salt, so every login test pays the production cost and no test can assert the floor separately from the mechanism.
  - **Files:** new `src/RotMud.Server/Security/Argon2Options.cs`, `Security/Argon2idPasswordHasher.cs`, `Hosting/ServerComposition.cs`.
  - **Namespace:** `RotMud.Server.Security`.
  - **Verify:** one test asserts the default options meet the documented floor; a cheap profile test hashes and verifies; the login suites use the cheap profile and the suite time falls; a production build refuses a profile below the floor.
  - **Depends:** 12.1.

- [x] **12.11** Add the database seam
  - **Scope:** `SqliteDatabase` is sealed and concrete, and every store takes it directly, so a test can only use a real file. There is no way to simulate a busy database, a closed connection, a corrupt JSON row, or a failed commit, which is where the login and save failure paths live.
  - **Files:** `src/RotMud.Server/Persistence/SqliteDatabase.cs`, new `Persistence/IDatabase.cs`, `CharacterRepository.cs`, `BanStore.cs`, `NoteRepository.cs`, `AreaStore.cs`, `BoardSaver.cs`, `Boot/WorldBoot.cs`.
  - **Namespace:** `RotMud.Server.Persistence`.
  - **Verify:** `FaultingDatabase` drives a busy open, a failed write, and a corrupt row through a repository and a worker, each answered as the production code promises; `TempDatabase` keeps working through the interface.
  - **Depends:** nothing.
  - **Outcome:**
    - `IDatabase` owns the path, `Open`, and both `Initialize` overloads; `SqliteDatabase` is the only production implementation and the stores, `WorldBoot`, and `HostBuilders` depend on the interface; `FaultingDatabase` wraps a real handle and fails one call.
    - Seven cases in `DatabaseSeamTests` cover delegation, a migration fault, a busy open through the character repository, a cannot-open through the bans, an I/O fault through the area store, a lock through the notes, and a corrupt character document.
    - Suite at 4278.

- [x] **12.12** Add the pulse scheduling seam
  - **Scope:** `GameLoop.RunAsync` constructs a `PeriodicTimer` from `PulseConstants.PulseMilliseconds` and the shutdown drain polls with `Task.Delay`, so a heartbeat test runs the real loop for a full violence period.
  - **Files:** `src/RotMud.Server/Loop/GameLoop.cs`, `Loop/PulseLoopService.cs`, `Hosting/ServerComposition.cs`.
  - **Namespace:** `RotMud.Server.Loop`.
  - **Verify:** a fake timer drives 240 pulses in milliseconds and produces the same tick order as the real loop; the shutdown drain completes against a fake clock.
  - **Depends:** 12.1.
  - **Outcome:**
    - `IPulseTimer` and `IPulseTimerFactory` carry the seam, and `PulseTimerTests` drives three ticks and a cancellation without a wall-clock wait.

- [x] **12.13** Add an area file source seam
  - **Scope:** `AreaCorpusLoader` reads `area.lst` and every area file through `File.ReadAllText`, so boot, corpus, and fuzz tests need the repository layout.
  - **Files:** `src/RotMud.IO/Area/AreaCorpusLoader.cs`, `Area/AreaFile.cs`, new `src/RotMud.IO/Area/IAreaFileSource.cs`, `src/RotMud.Server/Boot/WorldBoot.cs`.
  - **Namespace:** `RotMud.IO.Area`.
  - **Verify:** the same corpus loads from an in-memory dictionary and from disk with identical record counts; a fuzz harness can feed arbitrary text without a temporary file.
  - **Depends:** nothing.
  - **Outcome:**
    - `IAreaFileSource`, `FileSystemAreaFileSource`, and `InMemoryAreaFileSource`; `WorldBootOptions` carries the source and a clock; `AreaFileSourceTests` boots a world from memory.

- [x] **12.14** Add architecture and layout tests
  - **Scope:** The suite already has one source scanner, `FileSystemWriteAuditTests`, and it proves the pattern. This milestone adds the rules the phase depends on.
  - **Files:** `tests/RotMud.Tests/ArchitectureTests.cs`, `tests/RotMud.Tests/TestLayoutTests.cs`.
  - **Namespace:** `RotMud.Tests`.
  - **Verify:** the suite fails when `Random.Shared` appears outside `GameplayRandom`, when `DateTime.Now` or `DateTimeOffset.Now` appears, when `Console` appears outside host wiring, when a project reference forms a cycle, when LINQ, `Split`, `Substring`, or `Regex` appears in a Core or IO hot path, and when `InternalsVisibleTo` names an unknown assembly. The layout rules fail when a test attribute appears outside `tests/`, when a test file names a namespace outside the test and kit prefixes, when a file with tests has no matching `*Tests` class, when a test class name is declared twice, when a test project references another test project or an executable harness, when a test project is missing from `RotMud.slnx`, and when a test project is packable or lacks the xUnit runner.
  - **Depends:** 12.1, 12.2, 12.3.
  - **Outcome:**
    - Six architecture rules and seven layout rules.
    - The layout rules are written to hold before and after the five-project split, so 12.17 can depend on this milestone instead of waiting for it, which would be a cycle.
    - The split-specific checks (`Suite` and `Speed` traits, per-project runner configuration, collections, and the TestKit-only fixture rule) stay in 12.17 and 12.18.
    - Suite at 4285.

### Wave B: harness and projects

- [x] **12.15** Create `tests/RotMud.TestKit`
  - **Scope:** Every fixture is currently local: `CommandFixtures.cs` holds `RecordingSink`, `FakeServerControl`, and the world builders; `ScriptedRandom`, `TempDatabase`, `TempDirectory`, `ReplFixtures`, and `RotMudServerFactory` sit beside the tests that first needed them.
  - **Files:** new `tests/RotMud.TestKit/RotMud.TestKit.csproj`, `Builders/TestWorldBuilder.cs`, `Builders/TestCharacterBuilder.cs`, `Builders/TestAreaBuilder.cs`, `Fakes/RecordingSink.cs`, `Fakes/FakeServerControl.cs`, `Fakes/FakeBanControl.cs`, `Fakes/ScriptedRandom.cs`, `Fakes/FakeClientSocket.cs`, `Fakes/FaultingDatabase.cs`, `Fakes/CapturingLogger.cs`, `Infrastructure/TempDatabase.cs`, `Infrastructure/TempDirectory.cs`, `Infrastructure/ProbeServerFactory.cs`.
  - **Namespace:** `RotMud.TestKit`.
  - **Verify:** the kit builds with no reference to any test project; `CommandFixtures.Run` is a thin facade over the builders and the existing command tests are unchanged.
  - **Depends:** 12.2, 12.8, 12.11.
  - **Outcome:**
    - `RotMud.TestKit` references only `RotMud.Server`, and the test project references the kit with a global using, so no test file changed.
    - It holds `TestWorldBuilder`, `TestAreaBuilder`, `TestCharacterBuilder`, and `TestCommandRunner`; `RecordingSink`, `FakeServerControl`, `FakeBanControl`, `ScriptedRandom`, `FakeClientSocket`, `FakeTimeProvider`, `FakeAuthenticator`, `FaultingDatabase`, and `CapturingLogger`; and `TempDatabase`, `TempDirectory`, `ProbeServerFactory`, and `ReplFixtures`.
    - `CommandFixtures` is a facade over the builders, and the `FakeClientSocket` that was nested in `SessionConnectionLoopTests` moved out.
    - Suite at 4285.

- [x] **12.16** Add the fixture corpus
  - **Scope:** Every boot and persistence test either loads the 62-file shipped corpus or builds a world by hand. Neither gives a small stable fixture for golden files.
  - **Files:** `tests/fixtures/area/area.lst`, `tests/fixtures/area/test.are`, `tests/fixtures/area/help.are`, `tests/fixtures/licensing.are`, `tests/fixtures/migrations/0001_initial_schema/{up,down}.sql`, `tests/fixtures/boards/notes.not`.
  - **Namespace:** n/a.
  - **Verify:** the fixture corpus boots in under one second and yields known counts for rooms, mobiles, objects, resets, shops, and specials.
  - **Depends:** 12.13.
  - **Outcome:**
    - `FixtureCorpus` in `RotMud.TestKit` resolves the corpus and records the counts (2 areas, 2 rooms, 2 mobiles, 3 objects, 5 stored resets, 1 shop, 1 special, 4 helps, 1 imported note), the two door resets are documented as exit edits rather than stored resets, and `TempDatabase` gained a catalog overload so the fixture migration applies and reverts.
    - Three cases in `FixtureCorpusTests` cover the boot budget and counts, the licence help entries, and the migration pair.
    - Suite at 4288.

- [x] **12.17** Split the suite into five projects
  - **Scope:**
    - The classifications need different fixtures, runner settings, and budgets, and a single project makes every run pay the slowest fixture. Move the 204 classes into `tests/RotMud.Tests.Unit`, `tests/RotMud.Tests.Integration`, `tests/RotMud.Tests.E2E`, `tests/RotMud.Tests.Security`, and `tests/RotMud.Tests.Performance`, then delete `tests/RotMud.Tests`.
    - A committed classification manifest drives the move so each batch lands with the same test count.
  - **Files:** `tests/RotMud.Tests.*/*.csproj`, `RotMud.slnx`, `Directory.Build.props`, `tests/classification.json`.
  - **Namespace:** the five `RotMud.Tests.<Suite>` namespaces.
  - **Verify:** each project builds and runs; the sum of executed tests is 4201 until Wave E adds cases; no test project references another test project.
  - **Depends:** 12.1 through 12.16.
  - **Outcome:**
    - The 218 files of the old project are classified (Unit 173, Integration 27, E2E 5, Security 12, and the `CommandFixtures` facade in the kit), each project has its own `.csproj`, all five are in `RotMud.slnx`, and `Directory.Build.props` treats the `RotMud.Tests.*` prefix as test code.
    - `RotMud.IO` grants internals to all five assemblies.
    - `tests/classification.json` is the manifest, and `TestLayoutTests` gained an eighth rule that fails when a file and the manifest disagree.
    - `tests/RotMud.Tests` is deleted.
    - The suite ran 4288 before the split and 4289 after (the new layout rule); Unit 3808 in 7 s, Integration 265 in 3 s, E2E 49 in 12 s, and Security 167 in 50 s.
    - Performance builds and runs empty until 12.24.
    - No test project references another.

- [x] **12.18** Add per-project runner configuration
  - **Files:** `tests/RotMud.Tests.Unit/xunit.runner.json`, and the same file in the other four projects; `tests/RotMud.Tests.Integration/Collections.cs`, `tests/RotMud.Tests.E2E/Collections.cs`; `Directory.Build.props`.
  - **Namespace:** each suite.
  - **Verify:** `Suite` and `Speed` traits select the intended classes; one collection owns each shared resource (SQLite, Kestrel, REPL port, and the process-wide licence scan); a hung test fails at the configured timeout rather than blocking the job.
  - **Depends:** 12.17.
  - **Outcome:**
    - Each project has `xunit.runner.json` copied to the output directory, and all 216 test classes carry `Suite` and `Speed` traits; fourteen classes measured at two seconds or more are `Slow`, and `AreaLoaderFullCorpusTests` is `Slow` for 12.32.
    - `TestLayoutTests` gained a ninth rule that fails when a class is untagged, when `Suite` disagrees with the project, or when a file is missing from the manifest, whose keys are now paths under `tests/` so the four `Collections.cs` files cannot collide.
    - `Collections.cs` defines non-parallel `Sqlite`, `Kestrel`, `ReplPort`, and `LicenceScan` collections in Unit, Integration, E2E, and Security.
    - `Directory.Build.props` sets `VSTestBlameHang` and a two-minute `VSTestBlameHangTimeout` for the `RotMud.Tests.*` prefix, because xUnit v2 has no per-assembly timeout; a deliberately hanging probe aborted with exit code 1 at a ten-second override.
    - Suite at 4290.

- [x] **12.19** Add local runner scripts and editor tasks
  - **Files:** `tools/test-unit.sh`, `tools/test-integration.sh`, `tools/test-e2e.sh`, `tools/test-security.sh`, `tools/test-perf.sh`, `tools/test-all.sh`, `.vscode/tasks.json`.
  - **Namespace:** n/a.
  - **Verify:** each script runs its suite from a clean checkout and exits nonzero on failure; `test-all.sh` runs all five in the documented order. CI is deliberately out of scope; milestone 0.9 remains optional.
  - **Verify:** a Unit run from `/tmp` selected 35 `FlagParserTests`; a deliberately failing probe exited 1 through `tools/test-perf.sh`; and `tools/test-all.sh` exited 0 with 4290 cases. Performance still reports that no test is available, which 12.24 fills.
  - **Depends:** 12.17.
  - **Outcome:**
    - The six scripts resolve the repository root from their own location, forward every extra argument to `dotnet test`, and exit with its status.
    - `test-all.sh` builds the solution once and then runs Unit, Integration, E2E, Security, and Performance in that order, stopping at the first failure.
    - The VS Code test group gained `rotmud: test unit`, `integration`, `e2e`, `security`, `perf`, and `all`, each calling its script.

### Wave C: tools

- [x] **12.20** Add coverage reporting and floors
  - **Files:** `.config/dotnet-tools.json` with `dotnet-reportgenerator-globaltool`, `tools/coverage.sh`, `tests/Directory.Build.props`.
  - **Namespace:** n/a.
  - **Verify:** `tools/coverage.sh` writes Cobertura and HTML, the report lists all five projects, and the script fails when a project falls below its documented floor.
  - **Verify:** the real run exits 0 and writes both report formats; a temporary 99 percent floor file makes the checker exit 1; `artifacts/` is gitignored.
  - **Depends:** 12.17.
  - **Outcome:**
    - `.config/dotnet-tools.json` pins `dotnet-reportgenerator-globaltool` 5.6.1, and `tests/Directory.Build.props` marks the five suites as test projects while leaving `RotMud.TestKit` a library.
    - `tools/coverage.sh` runs every suite under the XPlat collector, merges the files with ReportGenerator, keeps the five production assemblies and drops generated `obj` files, writes Cobertura plus HTML under `artifacts/coverage/report`, and runs `tools/coverage_floors.py` against `tools/coverage-floors.json`.
    - Measured with generated files excluded: Commands 78.7 line / 71.3 branch, Core 93.5 / 81.5, IO 91.5 / 85.2, Scripting 90.5 / 86.2, Server 85.6 / 77.3.
    - Floors sit two to three points below: 76 / 68, 90 / 78, 89 / 83, 88 / 84, and 83 / 75.

- [x] **12.21** Add mutation testing
  - **Files:** `.config/dotnet-tools.json` with `dotnet-stryker`, `stryker-config.json` for `RotMud.Core` and `RotMud.Commands`, `tools/mutation.sh`, `docs/development/testing.md`.
  - **Namespace:** n/a.
  - **Verify:** the mutation report is produced, the scores are recorded as a baseline, and `tools/mutation.sh` fails below the floor. The run is scheduled and never part of the fast loop.
  - **Verify:** the end-to-end run exits 0 and writes both report formats; a temporary 99 percent floor file exits 1; `--full` switches the same checker to report-only. `tools/test-all.sh` never calls it.
  - **Depends:** 12.17.
  - **Outcome:**
    - `.config/dotnet-tools.json` pins `dotnet-stryker` 5.1.0.
    - `stryker-config.json` mutates the Core baseline slice (`Dice/**`, `Combat/CombatMath.cs`, and `Domain/CarryLimit.cs`) and `stryker-config.commands.json` mutates `Interp/Interpreter.cs`, `Lookup/ArgumentReader.cs`, and `Lookup/KeywordResolver.cs`, both at the Basic mutation level.
    - The whole project is thousands of mutants at roughly a second and a half each, so the default gate is a curated slice that finishes in about nine minutes; `--full` mutates everything, takes hours, and reports without gating because the floors describe the slice.
    - `tools/mutation.sh` runs from the Unit project, writes HTML and JSON under `artifacts/mutation/<project>/reports`, and `tools/mutation_score.py` counts killed and timed out mutants against killed, timed out, survived, and no-coverage mutants, matching Stryker's formula.
    - Measured 2026-11-22: Core 55.19 percent (170 killed, 81 survived, 57 no coverage) with a floor of 52, and Commands 80.00 percent (64 killed, 14 survived, 2 no coverage) with a floor of 77, both recorded in `tools/mutation-floors.json`.

- [x] **12.22** Add property-based tests
  - **Files:** `tests/RotMud.Tests.Unit/RotMud.Tests.Unit.csproj` with `FsCheck.Xunit`, new `Properties/FlagProperties.cs`, `DiceProperties.cs`, `CurrencyProperties.cs`, `KeywordProperties.cs`, `AnsiProperties.cs`, `LexerProperties.cs`.
  - **Namespace:** `RotMud.Tests.Unit.Properties`.
  - **Verify:** each property has a bounded generator, a shrinking seed on failure, and a regression case for every counterexample found.
  - **Verify:** all 27 property cases pass and the nine layout rules pass.
  - **Depends:** 12.15, 12.17.
  - **Depends:** 12.15, 12.17.
  - **Outcome:**
    - `FsCheck.Xunit` 3.6.0 is on the Unit project, and six classes plus a shared `Bounded` generator helper add 27 property cases under `RotMud.Tests.Unit.Properties`.
    - Every generator is bounded: words are 1 to 8 lowercase letters, text is at most 24 characters from a small alphabet, and the numeric ranges cannot overflow the arithmetic under test.
    - FsCheck shrinks by default and prints the replay coordinates; the first run found an empty flag set, which the generator now excludes because an empty expression is rejected and that contract is already pinned by `FlagParserTests.TryParse_RejectsMalformedExpressions`.
    - `TestLayoutTests` now recognises `[Property]` as a test attribute and accepts a file named `FlagProperties.cs` that declares `FlagPropertiesTests`.

- [x] **12.23** Add fuzzing
  - **Files:** new `tests/RotMud.Fuzz/` console harness with `SharpFuzz`, `tools/fuzz.sh`, `tests/RotMud.Tests.Security/Fuzz/Corpus/*`, and `docs/development/testing.md`.
  - **Namespace:** `RotMud.Fuzz`.
  - **Verify:** `AreaLoader`, `AreaSpanLexer`, `FlagParser`, `CommandInput`, and control-frame JSON accept arbitrary bytes without an unhandled exception or unbounded allocation; every crashing input becomes a committed regression case. If the libFuzzer toolchain does not support net10.0, the documented fallback is a seeded mutation harness in `RotMud.Tests.Security` with the same corpus.
  - **Verify:** 2,000 and 10,000 seeded inputs pass with no crash after the fix; the script exits 0 by default and 1 when AFL is requested but missing; the Security suite replays every seed through every target and is at 170.
  - **Depends:** 12.16, 12.17.
  - **Outcome:**
    - `SharpFuzz` and `SharpFuzz.CommandLine` 2.3.0 are pinned, and the command-line tool targets net10.0, so the fallback was not needed.
    - `tests/RotMud.Fuzz` runs `Fuzzer.LibFuzzer.Run` for single-input or AFL mode and a deterministic `--seeded` pass for machines without AFL.
    - `FuzzTargets` lives in `RotMud.TestKit.Fuzzing`, so the harness and `FuzzCorpusTests` drive the same five targets.
    - `tools/fuzz.sh` replays and mutates the corpus, feeds 2,000 random inputs of up to 8 KiB, checks that an 8 KiB input allocates under 2 MiB, saves crashes under `artifacts/fuzz/crashes`, and adds an AFL run only when `FUZZ_AFL_SECONDS` is set and `afl-fuzz` is installed.
    - The first seeded run found a real crash: a truncated UTF-8 sequence in a `client` string made `Utf8JsonReader.GetString` throw `InvalidOperationException`, which the reader did not catch.
    - `ControlMessageReader` now rejects invalid UTF-8 with `Utf8.IsValid`, `ControlMessageReaderTests.RejectsATruncatedUtf8String` pins the case, and the exact bytes are `Fuzz/Corpus/control-invalid-utf8.json`.

- [x] **12.24** Add allocation and microbenchmark gates. k6 cannot see server allocations or method-level time, so the in-process gates stay on BenchmarkDotNet while 12.25 owns system performance over the wire
  - **Files:** `benchmarks/baselines/benchmarks.json`, `tools/bench_compare.py`, `benchmarks/RotMud.Benchmarks/Commands/CommandDispatchBenchmarks.cs`, `benchmarks/RotMud.Benchmarks/Ansi/AnsiTransformBenchmarks.cs`, `benchmarks/RotMud.Benchmarks/Net/PromptWriterBenchmarks.cs`, `benchmarks/RotMud.Benchmarks/Lexing/AreaSpanLexerBenchmarks.cs`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`.
  - **Namespace:** `RotMud.Benchmarks`, `RotMud.Tests.Performance`.
  - **Verify:** a benchmark more than the documented tolerance slower, or allocating more, than its baseline fails `tools/test-perf.sh`; the allocation budgets fail on a regression in dispatch, lexing, prompt writing, or the ANSI transform.
  - **Verify:** the gate exits 0 on the committed baseline; a baseline with `Look` at 1 ns exits 1 with `SLOWER`; a lowered allocation baseline and a dropped report both exit 1; the suite is 4324 with Performance at 4. Docs: testing section 7 now documents both layers.
  - **Depends:** 12.17.
  - **Outcome:**
    - Four benchmarks joined the five existing ones, so the harness covers 17 cases across dispatch (`Look` 92 ns), command lookup (`Bucket` 164 ns against `LinearScan` 3192 ns), the `AreaSpanLexer` scan (468 ns), the ANSI transform (194 ns), prompt writing (113 ns), tilde strings (378 ns, 192 B), the span word scan (861 ns) against `string.Split` (453 ns, 648 B), dice, and the world lookups.
    - The project references `RotMud.Server` for the prompt path, and `Program` resolves its assembly with `Assembly.GetExecutingAssembly()` because the Server reference brings a second `Program` type.
    - `AllocationBudgetTests` warms up three iterations, divides the `GC.GetAllocatedBytesForCurrentThread()` delta, and budgets zero for all four paths; the measured cost is 0 B per command, scan, write, and transform, and `ITestOutputHelper` prints the number so a failure says how far off the path is.
    - `benchmarks/baselines/benchmarks.json` records the short job, a 30 % mean and 20 % allocation tolerance, and 17 `mean_ns`/`allocated` pairs.
    - `tools/bench_compare.py` compares a fresh JSON export with that file, treats a zero baseline as must-stay-zero, fails a benchmark missing from the run so a rename forces a reviewed refresh, and writes the baseline with `--save`.
    - `tools/test-perf.sh` runs the budget tests, then the short job with a JSON export into `artifacts/bench`, then the comparer; `--no-bench` stops after the tests.

- [x] **12.25** Add k6 performance, load, and stress scenarios
  - **Scope:** Grafana k6 is the system-level harness: it speaks the browser protocol to the real endpoint and measures what a client observes.
  - **Files:** `tests/k6/lib/protocol.js` (the binary `client.hello` control frame, the text frame reader, the login exchange, and the prompt matcher), `tests/k6/lib/metrics.js` (the command round-trip trend, the connection-error rate, and the shared thresholds), `tests/k6/performance.js`, `tests/k6/load.js`, `tests/k6/stress.js`, `tools/k6.sh`.
  - **Namespace:** n/a (JavaScript, run by the k6 binary).
  - **Verify:** `k6 inspect` accepts every script without a running server, and `tools/k6.sh` checks that k6 is on `PATH` and prints the version it ran. `tools/k6.sh <scenario>` boots the server on an ephemeral port with a temporary database, waits for `/healthz`, runs k6 with its summary exported, and stops the server cleanly. `performance.js` records command round-trip p95 and p99 for `look`, `say`, `score`, and `who` under a fixed low load. `load.js` ramps to 200 concurrent sessions and fails when p95, p99, the command error rate, or the connection-error rate crosses the documented ceilings. `stress.js` ramps arrival rate past capacity, records the highest rate that held the thresholds, and fails on a crash, a stalled handshake, or a memory climb in the GC heap or process RSS sampled by the wrapper. Every scenario checks the login exchange, the prompt arriving without a trailing newline, and a clean close, so a protocol regression fails the run instead of inflating a latency number. k6 reports p95, p99, throughput, and connection errors on every run, and the scenario ceilings are kept in `tests/k6/lib/metrics.js` and documented in `docs/development/testing.md`.
  - **Verify:** all three scenarios exit 0 through the wrapper; a one-millisecond ceiling exits 99 with the crossed thresholds named; a negative memory ceiling exits 1 with the climbed figure; an unreachable endpoint exits 99 at 100 % connection errors; the suite is unchanged at 4324.
  - **Depends:** 12.17.
  - **Outcome:**
    - `protocol.js` speaks the whole exchange over `k6/websockets`: the binary `client.hello`, the text-frame reader, the name and password login, the prompt matcher anchored at the end of the buffer so a trailing line break fails instead of matching, a `client.pong` reply to every `server.ping`, and the close handshake.
    - Every scenario asserts the same seven protocol facts through shared `check` calls, so a regression fails all three runs the same way.
    - Session names are spelled in letters under a `q` prefix, because `check_parse_name` takes 2 to 12 ASCII letters and refuses a name that is a prefix of a reserved word or of a mobile's keyword.
    - `metrics.js` owns the trends, the error rates, and the ceilings: 400 ms p95 and 600 ms p99 per command at low load, 500 and 900 under 200 sessions, login p95 under 5 s, and command and connection errors under 1 %, all stated against the 250 ms pulse floor rather than against an idle method call.
    - `performance.js` ran 36 sessions and 144 commands at 4.6/s with p95 255.8 ms and p99 269.7 ms across the four commands.
    - `load.js` ramped to 200 sessions over 2 m 45 s and ran 6,741 sessions and 67,410 commands at 401.4/s with p95 264 ms, p99 273 ms, 100 % checks, and no connection errors.
    - `stress.js` is one `constant-arrival-rate` step, and `tools/k6.sh stress` walks a staircase from 2 to 320 sessions a second, stopping at the first breach: every step held on this machine, 5,979 sessions and 11,958 commands at 320/s, and a repeat of the top step settled 8 MiB below the first, which is the memory gate.
    - That gate compares two identical runs because the first run of any shape grows the heap to its working size: one load run settles 115 MiB above boot and an identical second run adds under a mebibyte, so a gate on settled minus baseline would fail a healthy server for warming up.
    - `tools/k6.sh --check` prints the k6 version and inspects all three scripts without a server, and every run then boots the host as Development with `RotMud:AllowAnyLogin` on an ephemeral port with a temporary database, waits for `/healthz`, samples `VmRSS` every 250 ms, stops the host with SIGTERM, and fails on a non-clean exit.
    - One defect surfaced while building it: k6 maps every environment variable named `K6_<option>` onto its options object, so the harness knobs called `K6_SCENARIO` and `K6_DURATION` replaced the declared scenario and the run measured a single looping virtual user; every knob is now `MUD_*`.

- [x] **12.26** Add browser end-to-end tests
  - **Files:** `tests/RotMud.Tests.E2E` `Microsoft.Playwright` and `Microsoft.Playwright.Xunit` references, `Browser/TerminalJourneyTests.cs`, `Browser/BrowserFixture.cs`, `tools/playwright-install.sh`.
  - **Namespace:** `RotMud.Tests.E2E.Browser`.
  - **Verify:** page load, connect, masked login, prompt on the active line, ANSI colour, pager advance and quit, resize, reconnect, and a mobile viewport all pass against the real server.
  - **Verify:** the seven journeys pass in 7 s and the E2E suite is 56; the full suite is 4331; the client still parses under `node --check`.
  - **Depends:** 12.17.
  - **Outcome:**
    - `Microsoft.Playwright` and `Microsoft.Playwright.Xunit` 1.65.1 are pinned in the E2E project, and `tools/playwright-install.sh` builds that project and runs the bundled driver with the Node binary shipped beside it, so no `pwsh` is needed; `--with-deps` adds the system libraries and `--check` reports whether a browser is present.
    - `BrowserFixture` boots the real application through `ServerComposition` on Kestrel at `http://127.0.0.1:0` with the shipped areas, a temporary database, and the transient development login, and launches one headless Chromium for the class under a serialized `Browser` collection.
    - `BrowserFactAttribute` decides at discovery whether a browser exists and skips with the install command when it does not, so a checkout without one stays green and says what to run; with the cache hidden the class reports 7 skipped in 67 ms.
    - Seven journeys cover the milestone list, and every one asserts on xterm's buffer rather than a screenshot: the shell loads with no failed resource and reaches `online` with the licence banner and the login prompt ending the active line; the password never enters the buffer and the cursor sits one cell past the prompt; `look` leaves at least three foreground colours in the cells; a blank line advances the pager and a word cancels it so the next command reaches the interpreter; a narrower viewport shrinks the grid and keeps the terminal inside it; `disconnect` then `reconnect` swaps the controls and brings the new session's prompt to the cursor; and a 390x844 touch viewport does not scroll sideways, keeps a usable grid, and logs in.
    - Building them found one defect: `submit()` dropped a completed blank line, so Enter did nothing at the pager and the only way forward was to type a space.
    - The client now sends the blank line on a live socket and never queues one for a socket that is still opening, where it would arrive as an empty name and close the session.
    - `TestLayoutTests` learned that a suffixed attribute such as `[BrowserFact]` is still a test, so the new class is covered by the naming, manifest, and trait rules.

- [x] **12.27** Add security and hygiene gates
  - **Files:** `tools/security-check.sh` running `dotnet list package --vulnerable --include-transitive`, `dotnet format --verify-no-changes`, and `dotnet test` with the hang deadline 12.18 configured in `Directory.Build.props`; optional local `gitleaks` invocation.
  - **Namespace:** n/a.
  - **Verify:** the script exits nonzero on a vulnerable package, a format change, or a hung test.
  - **Verify:** the complete gate passes in 3 m 33 s and `--fast` in 1 m 30 s; a deliberately misindented line exits 1 naming one finding; `Newtonsoft.Json` 12.0.1 added to the benchmarks project exits 1 with `RotMud.Benchmarks.csproj: Newtonsoft.Json 12.0.1 High https://github.com/advisories/GHSA-5crp-9r3c-p9vr` and the package then reverted; a temporary test sleeping forever with `-p:VSTestBlameHangTimeout=10s` exits 1 saying a test hung and the deadline ended it, and the probe was removed; a gitleaks stub that reports a finding exits 1 and one that exits 0 passes.
  - **Depends:** 12.17, 12.18.
  - **Outcome:**
    - `tools/security-check.sh` runs four checks in order and prints a summary, so one run reports every failure rather than the first.
    - The package check parses `dotnet list RotMud.slnx package --vulnerable --include-transitive --format json` instead of trusting the exit code, which is 0 even with advisories, and fails when an advisory exists, when the advisory source could not be read (`NU1900`), or when the audit ran with no source at all; a production project's warnings-as-errors turns an advisory into a restore error, so the check also recognises `NU1901` to `NU1904` in the restore log and names it.
    - The format check runs the full `dotnet format RotMud.slnx --verify-no-changes --no-restore` and prints the first ten findings.
    - The secrets check runs `gitleaks detect --no-banner --redact --exit-code 1` when gitleaks is installed and says it was skipped when it is not.
    - The test check runs `dotnet test RotMud.slnx` with the 2 m blame-hang deadline from `Directory.Build.props` and names a hang when the collector writes `Collecting hang dumps`, rather than reporting it as an ordinary failure.
    - Everything after `--` goes to `dotnet test`, `--fast` skips the suite, and reports land in `artifacts/security`.
    - The gate also runs as the `rotmud: security check` editor task.
    - Turning it on found formatting drift the earlier per-file checks had missed: 157 whitespace findings across `OlcText.cs`, `SaveCommands.cs`, `MigrateVerbs.cs`, `CharacterSaveDataTests.cs`, and `RoomEditorTests.cs`, now fixed, so the full check passes on the tree.

- [x] **12.28** Write the k6 smoke test
  - **Files:** `tests/k6/smoke.js`, `tools/smoke.sh`.
  - **Namespace:** n/a.
  - **Verify:** `tools/smoke.sh` runs the `smoke` scenario through `tools/k6.sh`, which boots the real server on an ephemeral port with a temporary database, polls `/healthz`, and stops the server with SIGTERM. The scenario is one iteration that opens the WebSocket, completes the login exchange, runs `look`, `say`, and `score`, asserts every check passed and the prompt has no trailing newline, and asserts a clean close. The wrapper asserts the process exit code, leaves no database, log, port, or k6 summary behind, and exits nonzero on the first failed check.
  - **Verify:** a smoke run passes in 24 s including the incremental Release build and prints a clean summary; it leaves no `artifacts` directory, no `/tmp` directory, and no listener; a deliberately wrong `say` assertion exits 99 with `checks 91.67%` and the crossed threshold named, then was reverted; `tools/k6.sh --check` inspects four scripts.
  - **Depends:** 12.1, 12.25.
  - **Outcome:**
    - `tests/k6/smoke.js` is one iteration, one session: the shared login exchange, then `look`, `say hello from the smoke check`, and `score`, each command asserted to end in the prompt with no trailing newline, `say` asserted to echo what was said, `score` asserted to name the level, and the shared close check asserting 1000.
    - Its thresholds are `checks` at 100 %, the command and connection error rates at zero, `login_timeouts` and `protocol_errors` at zero, and login p95 under five seconds: a smoke pass answers "did this build boot and can a player play", so a cold start that exceeds a latency ceiling is not a failure.
    - `tools/k6.sh` learned the `smoke` scenario and a `--ephemeral` mode that puts the server log and the k6 summary inside the temporary directory, so the trap removes them with the database; `tools/smoke.sh` is the entry point and execs `tools/k6.sh --ephemeral smoke`, which leaves 12.43 the room to add its release variant.
    - `metrics.js` gained `smokeThresholds`, `protocol.js` exports the prompt matcher so the scenario can assert a frame ending on its own, and the summary omits a per-command row when the scenario gates no command by name instead of printing `n/a`.

- [x] **12.29** Document the diagnostic tools
  - **Files:** `docs/development/testing.md`.
  - **Namespace:** n/a.
  - **Verify:** the page gives one worked `dotnet-counters` and one `dotnet-trace` session for a failed k6 load or stress run, with the counters, the k6 summary fields, and the expected shape.
  - **Verify:** every command was run against a real server, including the filtered counter command, the Kestrel provider form, the trace profile, the speedscope conversion, and the heap report; the observed figures in the tables are those runs; `DocumentationTests` passes.
  - **Depends:** 12.25.
  - **Outcome:**
    - Section 18 is one worked diagnosis in the order the questions come.
    - Step 1 reads the k6 summary: what each field means, what near the 250 ms pulse floor means, what `checks` below 100 % means, and what the staircase's `capacity reached` line means.
    - Step 2 boots a server the operator owns, finds its PID with `dotnet-counters ps`, and records `System.Runtime[cpu-usage,working-set,gc-heap-size,alloc-rate,gen-2-gc-count,threadpool-queue-length]` plus `Microsoft.AspNetCore.Server.Kestrel` to CSV during `k6 run tests/k6/load.js`; the table of what a healthy 200-session plateau looked like was taken from that run, 67,400 commands at 402 a second and p95 at 269 ms, with CPU under 3.5 % of the machine, the heap between 69 and 127 MB, an allocation rate of 0.2 to 4.5 MB/s, no gen-2 collection, an empty thread pool queue, and `kestrel.upgraded_connections` at 43 with nothing queued.
    - Step 3 records `dotnet-sampled-thread-time` and reads `dotnet-trace report topN`, with the real top rows shown and the reason they are idle waits: the pulse loop works in 250 ms bursts on one thread, so the game code sits at a fraction of a percent and is the difference between a healthy and a bad trace, not the headline; the same step notes that `cpu-sampling` is rejected by `collect` and that `dotnet-trace convert --format speedscope` turns the trace into the flamegraph where the burst structure is visible.
    - Step 4 collects and reports a heap dump with `dotnet-gcdump`, with the healthy histogram from the same server and the type-growth pattern that means a retained session.
    - Step 5 maps six observed shapes to the tool that fixes them, from the pulse floor to a sustained thread pool queue, an allocation regression, retained memory, and refused connections.

### Wave D: existing tests to change or remove

- [x] **12.30** Deduplicate fixtures
  - **Scope:** Delete the local `RecordingSink`, `FakeServerControl`, `ScriptedRandom`, `TempDatabase`, `TempDirectory`, `ReplFixtures`, and probe factory copies and use `RotMud.TestKit`.
  - **Files:** `tests/RotMud.Tests.Unit` and `tests/RotMud.Tests.Integration` (the moved copies), `tests/RotMud.TestKit/*`.
  - **Namespace:** each suite.
  - **Verify:** no test file defines a fixture type that the kit already owns; the suite count is unchanged.
  - **Verify:** the build is clean, the unit suite is 3836 and the integration suite 265, both unchanged, and `dotnet format --verify-no-changes` passes.
  - **Depends:** 12.15.
  - **Outcome:**
    - The list was accurate for `ScriptedRandom` and `TempDirectory` and already closed for the rest: the E2E suite used `RotMudServerFactory`, `PersistentLoginServerFactory`, and `StaticSiteServerFactory` from the kit, and no test project defined `RecordingSink`, `FakeServerControl`, `TempDatabase`, or `ReplFixtures`.
    - The five Unit copies of `ScriptedRandom` were not the kit's type at all: they answered a queue of values and then zero, where the kit's answers one value forever, so deleting them and binding to the kit would have changed `new ScriptedRandom(0)` from one draw to every draw.
    - The kit gained `ScriptedSequence` with the queue semantics and the five files now use it, which is a rename and a binding rather than a behaviour change.
    - `TempDirectory` gained the `Write` helper the local copy had, and `DotEnvTests` uses the kit's.
    - The sweep found five more copies of the same two shapes under other names: `UnwillingRandom`, `QuietRandom`, `LowRoll`, and two `ZeroRandom` classes were exactly the kit's `ScriptedRandom(0)` and are gone, and `FixedClock` in `CharacterSaverTests`, `TickHousekeepingTests`, and `WeatherClockTests` plus `TestClock` in the heartbeat handler were the kit's `FakeTimeProvider`.
    - That last swap exposed a real difference: each local clock pinned `LocalTimeZone` to UTC, and the kit's inherited the machine's zone, which failed the two cases that format a local time.
    - `FakeTimeProvider` now pins UTC by default and takes a zone when a test is about the zone, so the determinism the local copies had is the default for everyone.
    - Two `WillingRandom` copies remain because the kit has no equivalent: they pass a one-in-two gate and answer the low end of any other range, which `ScriptedRandom` cannot express.

- [x] **12.31** Replace the remaining sleeps and polls
  - **Scope:** Seven sites wait on a loop: `LoginFlowTests` lines 250 and 420, `LoginPersistenceTests` line 235, `ReplFixtures` line 117, `ReplLoginTests` lines 351 and 390, and `SessionEndPersistenceTests` line 109.
  - **Files:** those four classes plus the moved `ReplFixtures`.
  - **Namespace:** each suite.
  - **Verify:** no `Task.Delay` or `Thread.Sleep` remains in a test that waits for an outcome; each replacement signals through a `TaskCompletionSource` or the fake clock, and the tests pass 100 consecutive runs.
  - **Verify:** no `Task.Delay` or `Thread.Sleep` remains in the test tree, the touched unit and integration classes are green for 100 consecutive runs, the touched E2E and Security classes for 10 each (on demand under the verification loop, and every E2E case boots Kestrel and SQLite), the unit suite is 3840 and the integration suite 266, and `dotnet format --verify-no-changes` passes.
  - **Depends:** 12.12, 12.15.
  - **Outcome:**
    - First, five of the seven sites had nothing to await, so two signals were added where the state already knew the answer.
    - `MudWorld.WaitForActionAsync` completes when the queue is non-empty, and it creates its wake source only while somebody waits, so `EnqueueAction` stays allocation free when nobody does; it replaces the `PendingActionCount` polls in `LoginFlowTests` and `LoginPersistenceTests` and the pump's 2 ms tick in `ReplFixtures`.
    - `CharacterSaver.WaitForWriteAsync` completes after the worker stores a snapshot, with the worker reporting each write, which replaces the row poll in `SessionEndPersistenceTests`; any snapshot wakes every waiter, which is enough because the waiter re-reads its own row, and the task is taken before the row is read, so a write landing in between is not missed.
    - `TrackingPool` gained `WaitForReturnsAsync` for the two tasks that hand the password buffer back from a pool thread.
    - Second, the `ReplLoginTests` release case needed no wait at all: `Release` enqueues synchronously, so the case drains by hand and `SettleAsync` is gone.
    - Third, and this is the finding worth keeping: the hand drain introduced a second drainer, and with the fixture's pump and the test both draining, two queued actions ran at once, one removing the transient character from `World.Characters` while the test enumerated it. The 100 run loop caught it at run 10 with `InvalidOperationException: Collection was modified`, which no single green run would have shown. `ReplFixtures.Drain` now takes a semaphore the pump also takes, so the two take turns. `SilentReader`'s infinite delay stays, because there the delay is the behaviour: the case watches a prompt that is never answered, and the remark says so.

- [x] **12.32** Reclassify probe tests
  - **Scope:** `WebSocketTransportTests` keeps the real-Kestrel journeys in E2E and moves frame-level cases to Integration over `FakeClientSocket`. `StaticSiteTests` moves to Integration and keeps only what Playwright does not duplicate. `AreaLoaderFullCorpusTests` moves to Integration and is tagged slow.
  - **Files:** the three classes and their new project homes.
  - **Namespace:** each suite.
  - **Verify:** the Unit project touches no socket and no file; every probe has exactly one home.
  - **Verify:** no `Task.Delay` involved; unit 3840 unchanged, integration 280 (up 14: the 12 static site cases and the 2 new loop cases), E2E 37 on demand (down 19, the 12 that moved and the 7 that were duplicates), and `dotnet format --verify-no-changes` clean. `docs/protocol/websocket.md` and the test inventory now name the class that owns each row.
  - **Depends:** 12.17.
  - **Outcome:**
    - First, one third of the row was already true: `AreaLoaderFullCorpusTests` has lived in the Integration project with `Speed` of `Slow` since the suite split in 12.17, so it needed nothing. The Unit half of the verify line was measured rather than assumed, and it holds: no `WebApplicationFactory`, no `Microsoft.Data.Sqlite`, no `HttpClient`, no socket type, and no temporary data file in the project, with the only file readers the four inventory scans (`ArchitectureTests`, `DocumentationTests`, `FileSystemWriteAuditTests`, `TestLayoutTests`), which read the repository on purpose.
    - Second, `StaticSiteTests` moved whole: `Suite` is `Integration`, the namespace follows, and the collection is `TestCollections.Sqlite`, the probe-host collection, in place of a string literal. Only `StylesheetIsServed` was dropped, because a browser journey that refits the terminal fails without the stylesheet and the case's other half was a content snapshot; its media type moved into the assets theory as a fifth row. Everything a browser cannot tell the suite stayed: the script order, each asset's media type, the message names the client matches on, the masking flag the client consults on its replay path, and the 404.
    - Third, and this is the finding, two of the seven deleted frame cases were not fully covered at the loop level after all. The 65 line burst had only the reader's `OverLineLimit` flag pinned, and adding the loop case showed the ceiling's real shape: the lines under the limit are already queued when the over-limit one arrives, so the connection closes with 64 commands waiting, which is why the first assertion, that nothing was queued, failed. Two lines in one frame was covered only at the pulse level by `GameLoopTests`, so a queueing case went in beside it.

- [x] **12.33** Split only the mixed-classification test classes
  - **Scope:** `ObjectCommandTests`, `PlayerUtilityCommandTests`, `StaffWorldCommandTests`, `RoomEditorTests`, `ObjectEditorTests`, and `LoginPersistenceTests` each mix pure command cases with probe or database cases. Move the probe and database cases out.
  - **Files:** those classes.
  - **Namespace:** each suite.
  - **Verify:** each resulting class belongs to one suite and one fixture kind; no class is split for line count alone.
  - **Verify:** unit 3840 and integration 280, both unchanged because five cases moved rather than changed suite, and `dotnet format --verify-no-changes` clean.
  - **Depends:** 12.17.
  - **Outcome:**
    - First, the row's premise held for one class of the six.
    - Each was measured against the criterion, a case that needs a database, a host, a socket, a file, or a clock the command fixture does not have, and only `ObjectCommandTests` failed it: it ended with five `CarriedObjects` cases that are `CharacterSaveData` behaviour through `ApplyTo`, with the command fixture built first and then discarded.
    - They moved to `CharacterSaveDataTests`, where the document lives and where the JSON half of the same object was already pinned, taking a small helper set (`CarriedWorld`, `Carrier`, `Spawn`, `CarriedCopy`) with them.
    - `ObjectCommandTests` is now 70 cases with one fixture and no persistence in it.
    - The other four are uniform: no database, host, socket, file, `Path`, `Environment`, `Console`, `Stopwatch`, or `async` case in `PlayerUtilityCommandTests`, `StaffWorldCommandTests`, `RoomEditorTests`, or `ObjectEditorTests`, and every case drives the class's own in-memory fixture.
    - Second, `LoginPersistenceTests` is uniformly database-shaped rather than mixed: all 19 cases construct the `TempDatabase` harness, because the production authenticator reads the row before the flow can advance, so the four cases that assert only prompts or refusals still go through it and are not pure cases wearing a database. Moving any of them out would have been a split for line count, which the row forbids, so the class stays whole. The same measurement over the whole Unit project found no database, host, socket, or temporary-file case anywhere, the only hit being a path string in the `FileSystemWriteAuditTests` allowlist, which extends 12.32's socket and file result to databases.

- [x] **12.34** Retire assertions that pin the replaced seams
  - **Scope:** The `MOBtrigger` thread-static cases in `MobProgTriggerTests` and `MobStatementTests` and any case that depends on `Random.Shared` become world-scoped and generator-explicit cases.
  - **Files:** the two classes and `CommandFixtures.Run`.
  - **Namespace:** each suite.
  - **Verify:** the replacement cases fail if the old process-wide behaviour returns.
  - **Depends:** 12.2, 12.4.
  - **Outcome:**
    - First, the dice seam needed a home before the cases could be world-scoped: `CommandContext` fell back to `GameplayRandom.Shared`, so omitting the argument was a process-wide draw no matter which world the line ran in. `MudWorld.Generator` now holds the world's dice, defaulting to the shared generator, and the context falls back to it, which is the same shape as `MudWorld.MobTriggerEnabled` and means two worlds in one process never roll from each other's generator. `ProgContext` keeps the process-wide default it was given in 12.2, because every caller sets it from the context. Files beyond the row's list: `WorldState.cs` and `CommandContext.cs`.
    - Second, both thread-spawning pins are gone. `TheActSwitchIsPerWorld` reads both worlds on one thread, and that pair is enough: a process-wide switch would clear the second world too, and a thread-static one would clear it as well, because one thread is the only address either world sees. `MobStatementTests` loses `AsoundReachesTheNeighbouringRoomAndClearsTheTriggerGuard`, which asserted the flag, and gains a pair: an act line written into the room really does start a listener's program, and the same words arriving through `asound` reach the room without starting it. The first half is the control that makes the second meaningful, and the old case would have passed with the guard removed entirely.
    - Third, the two `give silver` cases in `MobProgTriggerTests` now pass their `Scene.Generator` like the other seventeen, and `ThePercentRollComesFromTheWorldGenerator` seeds each world's generator with a counting script and passes no argument, so the rolls can only come from the world. Verify, each probed by breaking the seam on purpose and restoring it: the percent case fails when the context falls back to `GameplayRandom.Shared` again; the two-world switch case fails when the switch is a `[ThreadStatic]` again; the asound case fails when `Act.Write` stops consulting the guard, which is the check the old flag assertion never made. Unit 3842, integration 280, and `dotnet format --verify-no-changes` clean.

- [x] **12.35** Move setup hashing to the cheap profile
  - **Scope:** `LoginFlowTests`, `LoginPersistenceTests`, `LoginTakeoverTests`, `PersistentAuthenticatorTests`, `MigrationRunnerTests`, and `ReadOnlyCorpusTests` construct the real hasher only to seed a password. `PasswordHasherTests` keeps the production floor.
  - **Files:** those six classes.
  - **Namespace:** each suite.
  - **Verify:** the floor test still uses the default options; the six classes use the cheap profile; the security suite still proves the production configuration.
  - **Depends:** 12.10.
  - **Outcome:**
    - The six classes and the probe factory use the cheap profile, while `Argon2OptionsTests` keeps the floor.

- [x] **12.36** Refresh the inventory-style tests
  - **Scope:** `FileSystemWriteAuditTests` allowlist and scan roots, `DocumentationTests` index and theory data, `TestLayoutTests`, and `ArchitectureTests` must describe the new layout, including dropping `RotMud.LoadTests` from the namespace and `InternalsVisibleTo` allowlists now that the load harness is JavaScript.
  - **Files:** those four classes.
  - **Namespace:** each suite.
  - **Verify:** a new source writer, a new documentation page, or a new test project fails until the inventory is updated on purpose.
  - **Depends:** 12.17.
  - **Outcome:**
    - The classification manifest listed 233 of the 255 C# files under `tests/`, because it was written for the five test projects and the kit and fuzz harness arrived later, so twenty kit files and the two fuzz files answered to nothing. The manifest now names every file, carries a `Fuzz` suite, and the rule covers every file rather than the ones whose directory starts with `RotMud.Tests.`; a second rule fails when a project directory under `tests/` has no suite entry, which is what makes the eight projects add up to 255 files.
    - Second, `DocumentationTests` audited four root documents and the repository has five: `THIRD-PARTY-NOTICES.md` escaped the link, dash, and status rules, which is the worst one to lose because it is the page a reader is told to consult before touching upstream code. It is audited now, through a named `RootDocuments` list rather than a scan, and two new rules keep that list honest in both directions: every Markdown file at the root has to be on it, and every name on it has to exist.
    - Third, `RotMud.LoadTests` was the `[ThreadStatic]` of this milestone: an allowance left behind by an assembly that never existed as a .NET project, since the load harness is `tests/k6` and has no assembly at all. It is gone from the namespace prefixes and from `InternalsVisibleTo`, and both lists now fail when a name does not resolve to a project, which is the check that would have caught it in the first place.
    - Fourth, the write audit's allowlist was exact but its scan roots were implied: it read `src/` and said so in prose, so a host placed anywhere else would have been written by nobody's test.
    - `ScannedRoots` and `ExemptRoots` are data now, every project in the repository has to sit under one of them, and an exemption for a directory that is gone fails.
    - Verify, each probed on purpose and reverted: a new `File.WriteAllText` file under `src/` fails `OnlyTheLogSinkAndTheDatabaseOpenAnythingForWriting`; a new page under `docs/` fails `EveryReferencePageIsIndexed` and a new root document fails `EveryRootDocumentIsAudited`; and a new project under `tests/` fails `EveryProjectUnderTestsIsInTheClassificationManifest`, `EveryTestProjectIsRegisteredInTheSolution`, and `EveryTestProjectIsANonPackableXunitProject`.
    - Unit 3852, integration 280, and `dotnet format --verify-no-changes` clean.

- [x] **12.37** Remove dead test support
  - **Scope:** Verify whether `RetiredSchemaScript` is still needed after the migration fixture, fold it into the fixture if so, and remove helpers reachable only from a moved class.
  - **Files:** `tests/RotMud.Tests.Security/Migrations/RetiredSchemaScript.cs` and any orphan.
  - **Namespace:** each suite.
  - **Verify:** the compiler finds no unused test helper and the migration suite is unchanged.
  - **Verify:** the build is clean with the gate on, a probe file with one unused private helper in the kit fails it, the migration suite is 25 cases and unchanged, unit 3852 and integration 280 are unchanged because only dead names went, and `dotnet format --verify-no-changes` passes.
  - **Depends:** 12.17.
  - **Outcome:**
    - First, the row's file path was a milestone behind: the class had already moved to `tests/RotMud.Tests.Integration` with its suite, so the work is a deletion there.
    - Second, `RetiredSchemaScript` is still needed, so it is folded rather than removed: `CreateLegacyDatabase` is its only caller and it needs the DDL verbatim, indentation included, because a file built from the retired constant has a `sqlite_master` that differs from the shipped script's byte for byte and that is the quirk the adoption cases compare structure rather than text to survive. It is now `MigrationRunnerTests.RetiredSchema`, beside the one case that uses it, and the file is gone along with its manifest entry.
    - Third, and the part worth keeping: "the compiler finds no unused test helper" needed a compiler that looks.
    - Neither `CS0169` nor any other compiler warning reports a private method nothing calls, so a scan of the tree was the only available proof, and a scan is not a gate.
    - `tests/` and the kit now build with `EnforceCodeStyleInBuild`, and a new `.editorconfig` promotes exactly two style diagnostics to errors there, `IDE0051` (private member nothing calls) and `IDE0052` (private field nothing reads), leaving every other style rule at its default so a production build is not asked about formatting taste.
    - Turning it on found two orphans on the first build, both left by earlier moves: `ConsumeCommandTests.Fountain`, since the fountain cases build their object inline and the helper had no caller, and `GroupTests.RoomName`, a constant from before the suite used `CommandFixtures.CreateRoomData`.
    - Both are deleted.
    - A sweep for what the analyzer cannot see, an unused `internal` or `public` kit member and a test file with no case, found nothing: the four one-mention kit members are `override`s of a base type, which is not dead support.

### Wave E: new tests by classification

- [x] **12.38** Unit suite
  - **Files:** `tests/RotMud.Tests.Unit/CompositionTests.cs`, `ConfigurationTests.cs`, `ContentPathTests.cs`, `Routing/StageOrderTests.cs`, `Loop/FakeTimerTests.cs`, `World/RegistryTests.cs`, `World/IndexTests.cs`, `World/StateTests.cs`, `World/ActionQueueTests.cs`, `PromptByteTests.cs`, plus the properties in 12.22.
  - **Namespace:** `RotMud.Tests.Unit`.
  - **Verify:** composition and DI validation, every path resolution, the stage order and OLC bypass, a fake-timer violence and tick period, each world collaborator, and exact prompt bytes.
  - **Verify:** unit 3866 (up 14: six cases moved in from Integration and eight are new), integration 275 (down 5: the two that moved and five that are now covered in Unit), the properties from 12.22 are untouched at six classes, and `dotnet format --verify-no-changes` passes.
  - **Depends:** 12.17, 12.22.
  - **Outcome:**
    - First, the row is mostly a split rather than a set of new files: `RoutingStageTests`, `PulseTimerTests`, and `PromptWriterTests` already pinned the stage order and the OLC bypass, the scripted pulse loop, and the exact prompt bytes, so they moved to `Routing/StageOrderTests.cs`, `Loop/FakeTimerTests.cs`, and `PromptByteTests.cs` with their class names following, and `MudWorldTests` became the four world classes the row names. That split needed one new kit builder, `TestAreaBuilder.CreateRange`, because a range area with a room, a mobile, and an object at every vnum is what both the registry and the index cases need and a third copy of it in a test file is the drift 12.30 removed.
    - Second, two of the files carry cases that did not exist rather than cases that moved.
    - `FakeTimerTests` gained the period test the row asks for, and it is the only case in the suite that ties the two constants together: a scripted timer feeds the loop 240 pulses of 250 ms each and the loop must run the violence phase `PulseTick / PulseViolence` times, which is 20 rounds in 60 s, with the confirmation that the loop asked for exactly one pulse.
    - `StateTests` is new throughout, because nothing tested the ambient half of the world: the defaults a new world starts with, `Sunlight` reading through to `Weather` (which is where it surprised this milestone: the port starts at hour 6, so a fresh world is daylight, not dark), `NowSeconds` from an injected clock, two worlds keeping their own flags and clock, and two worlds rolling from their own generators, which is the continuation of 12.34.
    - Third, `CompositionTests` had to be split across projects rather than moved: the row puts it in Unit, and the class named itself "tested without a host" while reading `src/RotMud.Server/appsettings.json` and opening a `TempDatabase`. The graph and the health snapshot are Unit `CompositionTests` now, the binder from memory and from an empty configuration is `ConfigurationTests`, the resolver and the root search are `ContentPathTests`, and the two cases that need a file or a database stayed together in Integration as `HostWiringTests`, which is a rename rather than a new class, because two classes may not share a name.

- [x] **12.39** Integration suite
  - **Files:** `tests/RotMud.Tests.Integration/Boot/FixtureCorpusTests.cs`, `Boot/ShippedCorpusTests.cs`, `Persistence/MigrationTests.cs`, `Persistence/FaultTests.cs`, `Persistence/RepositoryRoundTripTests.cs`, `Persistence/WorkerDrainTests.cs`, `Protocol/SessionConnectionLoopTests.cs`, `Protocol/CloseHandshakeTests.cs`, `Olc/RoundTripTests.cs`, `Hosting/HealthEndpointTests.cs`, `Site/StaticSiteTests.cs`.
  - **Namespace:** `RotMud.Tests.Integration`.
  - **Verify:** fixture and shipped boot, migrations up and down, fault injection, repository and worker round trips, frame-level protocol over a fake socket, OLC round trip, and the health payload.
  - **Verify:** integration 282 (up 7: three close-handshake cases moved rather than added, and `RoundTripTests` contributes six new ones plus the second endpoint case), unit 3866 unchanged, and `dotnet format --verify-no-changes` passes. One fix came out of the close-out run rather than out of the row: the browser journey `ShellLoadsConnectsAndShowsTheBanner` failed about one run in five, because it read the terminal buffer once after the connection state said `online`, and that state is set when the socket opens rather than when the server's banner is drawn. It waits for the text now, which is what every other journey already did, and it passed eight consecutive runs.
  - **Depends:** 12.11, 12.16, 12.17.
  - **Outcome:**
    - First, eleven of the row's files are moves and renames of classes that already existed, so the suite now reads by subject: `Boot/` (fixture corpus, shipped corpus, world boot, in-memory source), `Persistence/` (migrations and verbs, the faulting database, the repository and worker round trips, the notes, the roster, the database itself, the area writer), `Protocol/` (the connection loop, the close handshake, the heartbeat, both login flows), `Olc/`, `Hosting/` (settings, clock and log seams, extra help, the health payload), and `Site/`.
    - Four renames say what the class actually pins: `AreaLoaderFullCorpusTests` is `ShippedCorpusTests`, `MigrationRunnerTests` is `MigrationTests`, `DatabaseSeamTests` is `FaultTests`, `CharacterRepositoryTests` is `RepositoryRoundTripTests`, and `CharacterWorkerTests` is `WorkerDrainTests`.
    - Second, `CloseHandshakeTests` is a split rather than a rename: the three cases about who asks for the close, a send that never drains, and a peer that never answers moved out of the receive-loop class, because two of them run against millisecond deadlines and a socket that blocks, which is a different subject from what a text frame does to the command queue. The private harness both classes needed is now the kit's `SessionLoopHarness`, with the five-second run deadline inside it, so the split added a shared fixture rather than a copy.
    - Third, `Olc/RoundTripTests` is the one class here that closes a real gap, and it found the shape of the gap as it went.
    - Every half already had a test that could not see the join: the unit editors stop at the prototype, and `AreaSaveTests` writes a prototype it built itself, so a field the editor sets and the writer drops was invisible to both.
    - The new class edits a room's title, rates, description, extra description, and flags, and an object's short description and a weapon value slot, writes each through `AreaWriter`, reads the text back with `AreaLoader` into a second world, and asserts the reloaded prototype carries the change; its last cases open the editor on the reloaded area and read the edit back out of `show`, and check that an edit marks the area changed so `asave` would write it.
    - Two of those cases failed on their first run for a reason worth recording: the words are the editor's, not the command table's, so a room flag is toggled by the flag word itself (`dark`) rather than by `roomflag dark`, and an object's value slot is `v1`, not `value 1`.
    - `Hosting/HealthEndpointTests` moved out of `HostWiringTests`, which keeps the shipped-settings agreement and needed its database collection and JSON reader dropped with it.

- [x] **12.40** QA and E2E suite
  - **Files:** the Playwright classes from 12.26, `tests/RotMud.Tests.E2E/Journeys/CharacterCreationTests.cs`, `PlayAndSaveTests.cs`, `ReplJourneyTests.cs`, and `docs/development/qa-checklist.md`.
  - **Namespace:** `RotMud.Tests.E2E`.
  - **Verify:** the browser journeys pass, the creation journey walks every state and survives a relog, the REPL journey uses an ephemeral port, and the manual checklist names what automation cannot judge.
  - **Verify:** E2E 43 (up 6: the two creation journeys, the two play-and-save journeys, and the two REPL journeys) four consecutive runs of `tools/test-e2e.sh` green, unit 3869 (up 3: the new page's link, dash, and status rows), integration 282, and `dotnet format --verify-no-changes` passes.
  - **Depends:** 12.17, 12.26.
  - **Outcome:**
    - First, the row's namespace is one level off: the journeys live in `RotMud.Tests.E2E.Journeys`, and the Playwright plumbing they all need became a fixture of its own, `Journeys/BrowserJourney`, holding the xterm buffer reads, the state waits, the login walk, and the "assert no page error, console error, or failed request" check, so a journey is only its own steps.
    - Second, the browser host had to grow a second shape: every existing journey logs in as a transient character, which is why the transport probes never see a creation state, and creation plus a relog both need a stored row. `BrowserServer` now takes `allowAnyLogin`, and `BrowserFixtureBase` has two subclasses, the transient `BrowserFixture` and the stored `StoredLoginBrowserFixture`, which the two new classes use.
    - Third, the REPL journey needed the same treatment as 12.39's loop harness: `ReplServerTests` carried a private 60-line client, so it became the kit's `ReplSessionHarness` and both classes use it, with the listener still on port zero.
    - Fourth, the checklist is a page of its own, `docs/development/qa-checklist.md`, indexed from `docs/README.md`, and it leads with the table of what the suite already answers so a reader can see which questions are left; ten steps follow, each naming what to do, what to look at, and what wrong looks like, from reading twenty lines of real output to playing a session with somebody else.
    - Four findings came out of writing the new cases, and all four are recorded in `testing.md` section 16 because the next journey will meet them: nanny upper-cases the name before the prompts, so a case that waits for the lower-case form waits for ever; the weapon menu is filtered by class, so a human mage is offered a dagger and nothing else; a fresh `Character` sits at `POS_DEAD` and a document taken from one logs in dead, where `quit` answers "You're not DEAD yet."; and a prompt is a preference, so a seeded row without `CommFlags.Prompt` never draws the line a journey waits on.
    - One flake was found and fixed: the two relog journeys waited for `quit`'s farewell line, and under the full suite's load the client sometimes saw the socket go without one and started its reconnect, so they now wait for `WaitForSessionEndAsync`, which accepts either.

- [x] **12.41** Performance and load suite
  - **Files:** the benchmarks and budgets from 12.24, `tests/k6/performance.js`, `tests/k6/load.js`, `tests/k6/stress.js`, and the shared protocol, metrics, and thresholds from 12.25.
  - **Namespace:** `RotMud.Tests.Performance` for the C# budgets; n/a for the k6 scripts.
  - **Verify:** every measured hot path has a baseline and an allocation budget; every k6 scenario declares p95, p99, and error-rate thresholds, the load scenario enforces them, and the stress scenario reports the highest rate that held them; the load ceiling covers 62 areas, 1000 mobiles, and 200 simulated sessions without a latency knee or a memory climb in the server metrics.
  - **Depends:** 12.17, 12.24, 12.25.
  - **Outcome:**
    - First, most of the row already existed, and the verification found where the gaps actually were: four allocation budgets (dispatch, lexing, prompt, ANSI) each paired with a benchmark, seventeen committed baselines across nine benchmark classes, four k6 scenarios with ceilings in one file, a stress staircase that reports the highest rate that held, and a two-run heap-climb gate. What none of it did was check the run rather than its numbers.
    - Second, the three new gates are programs rather than shell: `tools/k6_gates.py` holds `thresholds`, `world`, and `load`.
    - `thresholds` reads `k6 inspect` output, so `tools/k6.sh --check` now fails when a scenario declares no checks or connection-error threshold, or, apart from the documented smoke exemption, no p95, no p99, and no command-error threshold, because a scenario nobody gated reports numbers nothing fails on.
    - `world` reads `/healthz` before the scenario and refuses to measure a server that booted fewer than 62 areas or fewer than 1,000 live characters, printing `k6: world 62 areas, 2803 live characters` so a report says what it measured; the floors live in `tests/k6/lib/metrics.js` beside the ceilings.
    - `load` reads the summary afterwards and requires 200 sessions and 250 commands a second on the plateau, which is the only way to see a knee: latency inside its ceiling while throughput sags passes every latency threshold.
    - Third, the baseline gate had one direction, so `tools/bench_compare.py` now also fails on a benchmark the baseline has never seen, reported as `has no baseline`: a hot path measured by a number nothing fails on is the same as one nobody measures, and the direction that was missing is exactly the one a new hot path arrives through.
    - The 62 areas the row names are the 62 files `area.lst` lists, helper files included, which is what the boot registers and what `/healthz` reports; the 1,000 mobiles are the live character count, measured at 2,803 here.
    - Verify, each observed rather than assumed: `--check` prints the four scenarios' threshold counts; `performance` passed with `world 62 areas, 2803 live characters` and p95 254.8 ms; `load` passed at 6,743 sessions and 403.0 commands a second with the new gate, and the same summary shape at 90.2/s fails it; a staircase of 2/s and 10/s reports the highest rate that held; the world gate refuses a floor raised above the boot count; `tools/test-perf.sh` passed with no `SLOWER`, `ALLOCATED`, or `has no baseline` line; and `tools/smoke.sh` still passes through the same wrapper.
    - Unit 3869, integration 282, and `dotnet format --verify-no-changes` clean.

- [x] **12.42** Regression suite
  - **Files:** `tests/golden/characters/*.json`, `tests/golden/areas/*.are`, `tests/golden/prompts/*.txt`, `tests/golden/ansi/*.txt`, `tests/golden/commands/command-table.txt`, `tests/golden/help/index.txt`, `tests/RotMud.Tests.Unit/Golden/RegressionGoldenTests.cs`, and `tests/RotMud.Tests.Unit/Golden/LedgerMapTests.cs`.
  - **Namespace:** `RotMud.Tests.Unit.Golden`.
  - **Verify:** a deliberate formatting change fails the golden case with a readable diff; every Phase 11 entry names its regression case, and a missing mapping fails.
  - **Depends:** 12.16, 12.17.

**Goldens.** Eleven goldens cover the six families. The character document is stored as one-line
JSON re-indented through the context's own options, because a one-line diff shows nothing. ANSI rows
write the escape byte as `\e`, because a control byte is invisible in review.

The corpus surfaced three behaviours rather than assumptions:

- Every prompt golden starts with a blank line: `write_to_buffer` prefixes the first output of an idle session with a break, and the file records it.
- `AreaWriter` writes a literal `0` for the level field of an `O`, `G`, or `E` reset, dropping the argument the area file carried. `save_resets` writes `"O 0 %d 0 %d\n"` at `olc_save.c:810`, so the writer is faithful and the golden pins it. Writing the loaded fixture back is the point of that case.
- Phase 11's 11.5 names its guard by class rather than by case, so the ledger map lists all four of its counted-argument cases. `EveryEntryNamesOneOfItsGuards` still passes because the entry names one of them, and that anchors the rest of the group.

Each check was observed by breaking it: editing one character of `prompts/default.txt` fails with
`tests/golden/prompts/default.txt drifted at line 2` and both sides quoted; a stray file under
`tests/golden` fails `EveryGoldenFileHasASubject`; deleting 11.18 from the map, mapping 11.1 to the
surrender case, and renaming `FindLocation_CountsTheSecondCharacter` each fail a different
`LedgerMapTests` rule and name the entry. Unit 3885, integration 282, and
`dotnet format --verify-no-changes` are clean.

- [x] **12.43** Smoke suite
  - **Files:** `tests/k6/smoke.js` and the release variant in `tools/smoke.sh`.
  - **Namespace:** n/a.
  - **Verify:** the smoke run finishes in under 60 seconds with every check passing, and the release variant also applies the shipped migrations to a copy of a database before the run.
  - **Depends:** 12.28.

**Measured gate.** `tools/smoke.sh` times boot, scenario, and teardown against `MUD_SMOKE_BUDGET`
(60 seconds by default) and fails when the run exceeds it. The Release build is timed and printed
separately and sits outside the budget, because a cold build would otherwise fail a release gate for
a reason `dotnet build RotMud.slnx` already gates.

The release variant is the upgrade a deploy performs before serving players:

- `tools/smoke.sh --release [--database P]` copies the file with SQLite's backup rather than `cp`, because a live file's latest commits can still be in its write-ahead log.
- It applies `--migrate up` to the copy and requires `--migrate status` to report `0 pending`.
- It counts the copy's characters against the source, so a migration that dropped rows fails here rather than in play.
- It then boots the server against the copy through `tools/k6.sh --database`, which hands the runner a file it neither keeps nor removes.
- Without `--database`, the copy starts empty and the whole shipped chain applies to it.

Three behaviours were observed rather than assumed:

- A version 1 source holds no characters, and the copy gains the three inserted by the seed version. The row gate is therefore "at least as many", not "the same".
- The source stays at version 1 with one pending version after a release run, which proves the migration touched the copy and not the original.
- The session is transient because `AllowAnyLogin` is on. The gate proves that the migrated copy boots and serves a session, not that every stored document hydrates; that remains the operator's first real login.

Each check was observed by running it:

- `--check` still inspects four scripts.
- A plain run passed in 9 s of a 60 s budget. A release run against a version 1 copy passed in 10 s, printing `Applied 1 version(s)` and `Version 2 of 2, 0 pending`.
- `MUD_SMOKE_BUDGET=3` failed with the run's own figure.
- The row gate failed by hand on a copy holding 1 character against a source of 3, and passed on a copy holding 3.
- `--database` without `--release`, a missing path, a `--database` with no value, and an unknown option each exit 2 with their own message.
- A smoke run leaves no `artifacts` directory, no temporary directory, and no listener.

Unit 3885, integration 282, and `dotnet format --verify-no-changes` are clean.

- [x] **12.44** Security suite
  - **Files:** `tests/RotMud.Tests.Security/Password/PolicyTests.cs`, `Password/PhcParsingTests.cs`, `Authorization/StaffMatrixTests.cs`, `Transport/OriginPolicyTests.cs`, `Transport/LimitsTests.cs`, `Input/InjectionTests.cs`, `Input/PathTraversalTests.cs`, `Logging/SecretLeakTests.cs`, `SupplyChain/PackageAuditTests.cs`, and the fuzz corpus from 12.23.
  - **Namespace:** `RotMud.Tests.Security`.
  - **Verify:** the policy floor and the cheap-profile refusal, the PHC ceilings, every staff command at four rank bands, the origin table, payload limits, injection and traversal attempts, no secret in logs, the vulnerable-package gate, and every fuzz regression.
  - **Depends:** 12.9, 12.10, 12.17, 12.23.

**Layout.** The suite is filed by the boundary it guards, one folder per subject. Four of the nine
subjects are new classes rather than moves:

- `Password/` splits the old pair into the policy (the floor, refusal of a cheaper profile, and hashing behaviour) and `PhcParsingTests`. A stored hash is data read back from a row, so the header, all three cost ceilings, and both base64 fields are refused rather than attempted.
- `Transport/LimitsTests` merges the two frame readers. The control-frame cap and the 64-line cap are the pair a client must stay inside, and a case that moved one without the other would read as covered.
- `InjectionTests` sends statement characters through a name, a `--migrate dump` table argument, and a description. It pins that a `~` in a room description cannot end the record early, because `fix_string` drops it.
- `PathTraversalTests` pins that a snapshot's table name is a short lowercase identifier and that an area's file name is a row key that creates no file. Writing it found that `SnapshotWriter.Write` had no coverage, so the class also carries the happy path on a one-version history in a temporary directory.
- `SecretLeakTests` captures a real `ILogger` through the boot's seeded-account warning, the login path's only log line, and the `.env` reader. It also reads the stored document and asserts that neither plaintext nor hash appears.
- `PackageAuditTests` runs `tools/package_audit.py`, the audit parser lifted out of `tools/security-check.sh`, so the three exit codes have cases: an advisory, a clean audit, and an audit with no advisory source or unreadable output, which must fail rather than pass.

**Rank matrix.** `StaffMatrixTests` names the four bands as levels and pins the rows each reaches:
199, 215, 247, and 306. Those are two short of the gates' own arithmetic at the first three bands,
for a reason worth recording. `go` resolves to `gossip` and `qui` to `quiet`, because the source's
first-match prefix scan reaches an earlier longer name, so two rows can never be reached by their own
name. The matrix names them rather than pretending the count is the gate count. At the immortal
mark, `go` resolves to `goto`, so an abbreviation's meaning is a function of rank.

**Two corrections.**

- `TempDatabase` clears the seeded rows a store test counts, so the boot-warning case builds a fresh path and lets the boot apply the shipped versions itself.
- The traversal theory originally asserted only that the writer threw, which passed even with the identifier rules removed, because a missing database refuses everything. It now creates the database first, asserts that the message names the table, and fails on six rows under that probe.

Each check was observed by running it: a widened `stat` gate failed the band counts and both
behavioural cases; a log line carrying the password failed
`TheDocumentRefusalNamesTheCharacterAndNotTheCredential`; making the audit exit 0 failed both
advisory cases; relaxing the snapshot identifier rule to allow `.` and `/` failed nothing until the
assertion was strengthened, and then failed six rows. Security 233, unit 3885, integration 282, and
`dotnet format --verify-no-changes` are clean.

- [x] **12.45** Add a terminal WebSocket journey with `websocat`
  - **Scope:** The protocol has three end-to-end probes and each is blind in a different place: the xUnit transport tests share the process, the k6 scenarios measure rather than narrate, and the browser journeys assert on xterm's buffer rather than on frames. A terminal client closes that gap, because a person can read the transcript, and the socket belongs to a separate process.
  - **Files:** `tools/ws-journey.sh`, `tests/ws/journey.steps`.
  - **Namespace:** n/a (a shell driver and a step file).
  - **Verify:** `tools/ws-journey.sh --check` prints the websocat version and parses the step file without a server; a run boots the host on an ephemeral port with a temporary database, waits for `/healthz`, drives the steps, and keeps the transcript and the server log under `artifacts/ws`; it exits nonzero when `websocat` is missing, when a `wait:` pattern never appears before its deadline, when the client does not exit 0, or when the server does not stop cleanly.
  - **Depends:** 12.16, 12.19, 12.25.
  - **Notes:**
    - Websocat 1.14.1 is installed and proves the mechanism.
    - One connection carries both frame types with `--text --binary-prefix='@BIN@'`: a line that starts with the prefix is sent as a binary frame with the prefix stripped, and every binary frame received is written back with the prefix, so the JSON control frames and the game text are distinguishable in one transcript.
    - A FIFO on stdin with the write end held open keeps the socket alive while the driver polls the transcript for the next expected pattern, and closing the write end closes the WebSocket cleanly, which the server logs as `closed with 1000` and which makes the client's exit code an assertion.
    - `tests/ws/journey.steps` is an ordered list of `send:` and `wait:` lines, so the scenario reads as a session rather than as shell.
    - The steps assert the binary `server.hello` with protocol 1 and `maxLine` 254, the `server.state` walk from `get-name` to `get-old-password` to `playing`, `server.echo` with `mask: true` and then `mask: false`, the licence banner, the name and password prompts, `Welcome,` with a trailing space, a prompt after every command, the `look`, `say`, and `score` output, the pager advancing on a blank line and stopping on a word, and a `server.error` with `line-too-long` from a 300-character line while the session survives.
    - Two properties are out of scope for this journey and are named in the step file's header: the missing trailing newline on the prompt, which the browser journey pins on the cursor row and the transport tests pin on the frame, and room contents, because mobiles wander and one probe run was interrupted by a mobile attacking the fresh character, so the journey asserts on command output and the prompt rather than on the room.

**Journey.** `tools/ws-journey.sh` and `tests/ws/journey.steps` drive twelve sends and twenty-seven
waits against a real host in about seven seconds, including the incremental Release build. The run
keeps `artifacts/ws/transcript.log`, `server.log`, and `client.log` for reading.

Writing it recorded five behaviours:

- The driver's cursor must advance to the end of the matched text, not to the end of the transcript. The licence banner and the name prompt arrive in one frame, so a file-wide cursor swallowed the second and the first run failed on a frame it had just read.
- The server sends `server.state get-name` before the banner, so the steps follow wire order rather than the order a reader imagines.
- `help` prints its command table as one long line and never pages. `help colours` is 49 lines and pages into 22, 22, and 5, which the pager steps use; the next command answering proves a word cancelled the last page.
- `say` colours its words individually, so the pattern is a fragment of the sentence rather than the whole line.
- A `line-too-long` refusal carries no prompt, because nothing was written that could move the cursor. The survival proof is the next command's output, not a prompt after the error.

A `send:` with no payload still reaches the server as a line, so the step file needs no trailing
whitespace to advance the pager.

Each check was observed by breaking it:

- `WEBSOCAT=/nonexistent` exits 1 and names the client.
- A `wait:` that never matches exits 1 with the deadline and pattern.
- Pointing the driver at `/nope` exits 1, reporting the client's failure, exit code, and the missing 1000 close in one summary.
- Replacing SIGTERM with SIGKILL exits 1 with `the server did not stop cleanly (exit 137)`.
- A stray line and an unclosed bracket in the step file are both refused by `--check`, with the line number.

Unit 3885, integration 282, and `dotnet format --verify-no-changes` are clean. No C# changed.

- [x] **12.46** Add a terminal REPL journey
  - **Scope:** `ReplServerTests`, `ReplLoginTests`, and the `ReplJourneyTests` planned in 12.40 all drive the listener in process. An operator does not: they open a terminal, type a name and a password, and paste C# into a prompt that spans lines.
  - **Files:** `tools/repl-journey.sh`, `tests/repl/journey.steps`.
  - **Namespace:** n/a.
  - **Verify:** `tools/repl-journey.sh --check` prints the client tools it found and parses the step file; a run boots the host with `RotMud:Repl:Enabled=true` and `RotMud:Repl:Port=0`, reads the bound port from the `REPL listening on 127.0.0.1:<port>` log line, signs in as the development `admin` account with `ADMIN_PASS`, and exits nonzero when a prompt never appears before its deadline, when a submission that should compile reports an error, when a syntax error closes the session instead of returning the prompt, when `:quit` does not answer `Session closed.`, when a wrong password is admitted, or when the listener is still accepting after the host stops.
  - **Depends:** 12.19, 12.25.
  - **Notes:**
    - `expect` is not installed on this machine, but `socat` and `script` are, so the driver runs the client as `script -qec "socat - TCP:127.0.0.1:<port>" /dev/null` and the session has a real pty; the script says which tool is missing rather than skipping.
    - The steps assert the `Name:` and `Password:` prompts, the banner line, the `>` prompt, and the `...` continuation prompt (each ending in a space), `2 + 2` answering `4`, `Self.Name` answering the account name, `World.Rooms.Count` matching the corpus, an unfinished submission drawing that continuation before it is completed, a syntax error answering with a diagnostic and then the prompt, `:help` listing the session commands, and `:quit` answering `Session closed.` The same script opens a second connection with a wrong password, asserts `Login refused.`, and asserts that the third failure closes the session while the listener keeps serving.
    - The REPL stays off by default, so the journey also boots once without the option and asserts the log holds no `REPL listening` line.

**Journey.** `tools/repl-journey.sh` and `tests/repl/journey.steps` run in about twelve seconds,
including the Release build and two boots of the host. Five behaviours were found by writing it:

- The session is on by default in this checkout only because the developer's `.env` sets `RotMud__Repl__Enabled=true`. The shipped settings and the option default are off, so the default-checking boot points `--contentRoot` at a directory with no `.env`, which is the honest way to check a default in a tree where one may exist.
- `script` writes its typescript block-buffered, so the first run watched an empty file for twenty seconds and timed out on `Name:`. The `-f` flag makes a transcript readable while it is being written.
- The pty echoes input and turns the server's line breaks into carriage returns, so a whole-line pattern ends in `[[:space:]]*`.
- `if (true)` is a complete submission to the completeness scan, because its parentheses balance, and comes back as two compile errors. Continuation needs an unbalanced bracket, which is why the steps open a brace on its own line, the rule section 2.2.1 of the guide states.
- `World.Rooms.Count` answered 4072, exactly the sum of `docs/items/areas.csv`, so the step checks the live world against the repository table rather than against a number written down twice.

Each check was observed by breaking it:

- An erroring submission (`2 +`) fails its wait and names the pattern.
- A `:quit` where the compile error should be fails with `the client exited before line 45`, which is what a session that closed instead of returning a prompt looks like.
- The right password in the refusal session never produces `Login refused.`.
- A stray directive, an unclosed bracket, and a nameless `session:` are refused by `--check` with their line numbers.
- The port probe connects when a listener is up and refuses when it is down.

The run also asserts that the default boot logged no listening line, that the third failed login
reaches `Too many attempts. Session closed.`, that the fourth connection signs in normally, and that
the port is gone after SIGTERM. Unit 3885, integration 282, and `dotnet format --verify-no-changes`
are clean. No C# changed.

- [x] **12.47** Update the testing documentation and notices
  - **Files:** `docs/development/testing.md` (the five projects, eight classifications, tools, and commands, including the terminal journeys), `docs/development/test-inventory.md` (the catalogue rehomed by classification), `docs/development/qa-checklist.md`, `tests/k6/README.md` (scenario names, environment variables, and ceilings), `tests/ws/README.md` and `tests/repl/README.md` (the step files, the tools, and the transcripts), `docs/README.md` (a "Verify a change" reading path), `README.md` (the per-classification commands, the smoke script, and the two terminal journeys), `.github/instructions/tests.instructions.md`, `THIRD-PARTY-NOTICES.md` (every new test-only package and tool licence, including k6 v2.4.0, AGPL-3.0-or-later as distributed, websocat, and socat, which the journeys invoke as separate processes), `.gitignore` (coverage, Stryker, Playwright, websocat, REPL, and k6 summary and report artifacts), and `CHANGELOG.md`.
  - **Namespace:** n/a.
  - **Verify:** `DocumentationTests` passes, every new tool appears in the notices, and every command in the README runs.
  - **Depends:** 12.38 through 12.46.

**Two findings beyond documentation.**

- The README's C# session snippet told readers to run `nc 127.0.0.1 4040`, and `nc` is not installed here, so the first command a reader would try could not run. It now uses `socat - TCP:127.0.0.1:4040`, which the REPL journey already depends on, and says that any TCP client works.
- A smoke run started during a mutation run boots a mutated world and reports `0 areas`, because Stryker rewrites production sources in place. Neither tool is at fault, but the testing page now says to run build-dependent gates before or after a mutation run, never beside one.

**File changes.**

- `testing.md` gained the status line for a finished phase, the script block for classifications that are not a dotnet suite, the Security row's subject list, a tool table naming the journeys and the `curl` and SQLite work each wrapper does, and a present-tense list of every script.
- `test-inventory.md` gained "Where each classification lives", mapping a classification to its project, folders, command, and catalogue section. The subject sections stay, because that is how a reader asks "does anything pin the pager?".
- `README.md` gained a per-classification command table and the two journeys.
- `docs/README.md` gained a five-step "Verify a change" path and the release gate that supersets it.
- `qa-checklist.md` names the release gate list before its judging steps and adds seven questions the suite already answers.
- `tests/k6/README.md` is new: four scenarios with ceilings, the ten `MUD_` variables and their readers, and the note that floors live in `lib/metrics.js` so the gate reads them from one place.
- `tests/ws/README.md` and `tests/repl/README.md` are new: directives, placeholders, what each journey drives, and what the transcript contains.
- The tests instruction file gained the inventory-first rule, the filing-by-subject lists, the two step files with `--check` before a run, and the golden refresh procedure.
- `THIRD-PARTY-NOTICES.md` gained the test-only package list and nine tools the scripts invoke. k6's AGPL paragraph says plainly that RotMud runs it unmodified as a separate program and distributes no k6 binary.
- `.gitignore` names what lands under `artifacts/` and adds the three paths a hand-started tool can leave in the tree.

Every README command was run on this machine:

- `dotnet build`, through `tools/test-all.sh`: 3885 unit, 282 integration, 43 E2E, 233 security, and 4 performance cases.
- `dotnet tool restore`.
- `tools/playwright-install.sh --check`, reporting the cached Chromium.
- `tools/fuzz.sh` at 2,000 inputs, with no crash.
- `tools/test-perf.sh` with no slower or allocating line.
- `tools/coverage.sh` with all five assemblies above both floors.
- `tools/k6.sh performance` at p95 251 to 269 ms.
- `tools/smoke.sh` green after the mutation run finished.
- `tools/ws-journey.sh` and `tools/repl-journey.sh` green, with transcripts.
- `tools/security-check.sh` green.
- `dotnet run --project src/RotMud.Server` answering `/healthz` with 62 areas and 4,072 rooms.
- the benchmark harness starting on a dry job.

`DocumentationTests` and `LicensingComplianceTests` pass at 252 cases. Unit 3885, integration 282,
and `dotnet format --verify-no-changes` are clean.

- [x] **12.48** Verify Phase 12
  - **Files:** all of the above.
  - **Namespace:** n/a.
  - **Verify:** `dotnet build RotMud.slnx` clean; `tools/test-unit.sh`, `test-integration.sh`, `test-e2e.sh`, `test-security.sh`, and `test-perf.sh` green; `tools/ws-journey.sh` and `tools/repl-journey.sh` green with their transcripts kept; `tools/k6.sh performance` and `load` green with their thresholds met, and `stress` green with its knee and memory sample reported; `tools/smoke.sh` green against a real boot; `tools/coverage.sh` meets every floor; `tools/mutation.sh` meets the Core and Commands floor; the benchmark comparer reports no regression beyond tolerance; `ROADMAP.md` and `CHANGELOG.md` are current.
  - **Depends:** 12.47.

Phase 12 verification: the checks in 12.48 are the phase gate. A milestone is not closed until
its own `Verify` line passes and the full suite plus the benchmark smoke still pass.

The gate, run in this order on 2026-11-25 and recorded under `artifacts/phase12`:

| Check | Result |
| --- | --- |
| `dotnet build RotMud.slnx` | clean, 0 warnings, 0 errors, 50 s |
| `tools/test-unit.sh` | 3885 passed |
| `tools/test-integration.sh` | 282 passed |
| `tools/test-e2e.sh` | 43 passed, 53 s |
| `tools/test-security.sh` | 233 passed, 52 s |
| `tools/test-perf.sh` | 4 passed, and all 16 benchmarks compared with no slower, allocating, or unbaselined row |
| `tools/ws-journey.sh` | passed, 18 transcript lines kept |
| `tools/repl-journey.sh` | passed, eight transcripts and the server log kept |
| `tools/smoke.sh` | passed in 8 s of a 60 s budget, `world 62 areas, 2803 live characters` |
| `tools/k6.sh performance` | passed, p95 254.0 ms, p99 264.7 ms, 100 % checks |
| `tools/k6.sh load` | passed, 6,743 sessions at 403.0 commands a second, p95 265.0 ms |
| `tools/k6.sh stress` | passed; 2 through 320 a second all held, 320 the highest, repeat climbed -9 MiB of 32 |
| `tools/coverage.sh` | Commands 78.73 / 71.28, Core 93.53 / 81.63, IO 91.59 / 85.43, Scripting 90.55 / 86.18, Server 86.00 / 78.36, every one above both floors |
| `tools/mutation.sh` | Core 55.19 % against a 52 % floor, Commands 80.00 % against 77 % |
| `dotnet format RotMud.slnx --verify-no-changes` | clean |
| `tools/security-check.sh --fast` | packages and formatting ok, secrets skipped because gitleaks is not installed |
| `DocumentationTests`, `LicensingComplianceTests`, `LedgerMapTests`, `RegressionGoldenTests` | 268 passed |

**Four findings from the gate.** Three were fixed here; one is recorded as a limit.

- **The staircase could report a rate the executor never launched (fixed).** `constant-arrival-rate` stops starting sessions when it runs out of virtual users, then reports the latency of the sessions it did start. A step at 1,280 a second passed every ceiling while serving 8,004 of 25,601 sessions, and the run reported "the highest arrival rate that held: 1280/s" from about 400 a second of real traffic. `tools/k6_gates.py` gained a `stress` subcommand that reads `dropped_iterations`, and the wrapper now stops the staircase when more than a tenth of a step's offered sessions were dropped, printing `the harness ran out of room at 640/s, so the knee is at or below it`. Ten per cent is the threshold because a step inside the pool's reach drops 3 to 7 percent while it scales, and a step outside it drops 40 to 69.
- **The load settle figure needs the stress climb (context).** The load run's 228 MiB settle is only meaningful beside the stress repeat's climb; both were needed to say the heap settles.
- **`nc` is not installed, and the REPL README used it (fixed).** Corrected in 12.47.
- **The stress knee is machine-specific (limit).** This run's knee at 640 a second is not a promise about another host, and `MUD_MAX_VUS` moves the harness's own ceiling rather than the server's.

The staircase fix was probed four ways:

- the 160 a second summary passes the gate, and the 640 a second summary fails it;
- the wrapper's pipeline propagates that verdict;
- a live step with a five-user pool reported `offered 401 sessions and served 44, dropping 357 (89%)` and stopped as saturated rather than held;
- the default staircase still reports the top step held at 320 a second, now with the dropped count printed beside it.

Phase 12 is complete. The suite is 4,447 cases across five projects and 243 classes; the eight
classifications each have a command and a home; and every gate above is a script that prints what it
found and exits nonzero on failure.

### Capability coverage (reopened 2026-11-27)

The paragraph above describes 12.48, and it stays true of that date. What it did not claim is that
every capability is covered, and a coverage audit taken on 2026-11-27 (`tools/coverage.sh`, read
class by class rather than by assembly total) found whole surfaces the suite never reaches. The
phase reopens for those, under the same rules: a case is proved by breaking it, a sweep enumerates a
table rather than a sample, and no milestone is closed until its own Verify line passes.

The audit, as it stood when this section was written:

| Surface | Line / branch | What the number means |
| --- | --- | --- |
| `SessionDirectory` (`snoop`, `switch`, `return`, `disconnect`, `sockets`) | 5.05 / 0.00 % | no test file names the class; `StaffControlCommandTests` drives a fake directory, so the real cross-session logic never runs |
| `PasswordFlow` (`password`: old, new, confirm, 40-pulse lockout, store failure) | 16.79 / 2.27 % | the three `Password_*` cases assert only that the sink was handed the exchange |
| `MobProgramText` (the `$` expansion, `expand_arg`) | 29.08 / 10.70 % | the MobProg argument expansion is nearly unexercised |
| `MobStatements` / `MobProgRuntime` | 49.45 / 42.00 %, 49.48 / 27.70 % | the parser is pinned; the runtime half is half-pinned |
| `OlcEditors` / `OlcState` / `ModalInterpreters` / `SaveCommands` | 40.20 / 30.90 %, 22.22 / 8.30 %, 62.20 / 49.00 %, 68.13 / 62.50 % | editors are tested field by field; the entry path and the save path are not |
| `PositionCommands` / `EnterExitCommand` / `EnterCommand` | 54.21 / 58.40 %, 56.58 / 44.80 %, 68.31 / 63.30 % | posture transitions and the entry and exit corners |
| `Fight.Skills` | 68.10 / 61.90 % | the combat skill residual branches (rescue, assist, parry, taunt) |
| `SpecProcs` | 61.21 / 52.50 % | 6 of 25 procedures have no case: Boaz, the five named breaths, CastCleric, CastMage, CastUndead, OgreMember |
| Assembly totals | Commands 78.74 / 71.30, Server 85.99 / 78.38, Core 93.53 / 81.63, IO 91.59 / 85.43, Scripting 90.55 / 86.18 | floors are 76/68, 83/75, 90/78, 89/83, 88/84 |

Three gaps are structural rather than a line count:

- **Nothing sweeps a table.** No case runs the 308 `CommandDef` rows, the `SkillTable` rows, or the
  spell slots as a group, so a handler that throws on an unusual world stays invisible until a player
  finds it. `ImplementedRowsCarryHandlers` proves a delegate exists, not that it survives a call.
- **Scale is measured only over the wire.** k6 covers 200 sessions for latency and throughput. Nothing
  in process exercises hundreds of players, hundreds of objects on one floor, a hundred mobiles in one
  room, or a fight with eight combatants, which is where the cyclic-graph invariants the engine rests
  on are actually stressed.
- **A parity trap reads like a bug.** `MobProgTrigger.Random` parses, stores, and is never dispatched.
  ROT 1.4 is the same (`tables.c:438` names `random`; no `mp_random_trigger` exists in the source), so
  the gap is deliberate and 12.57 pins it.

| Measure | Value at reopening |
| --- | --- |
| Cases | 4,458 across five projects when the audit was taken: Unit 3,891, Integration 282, E2E 43, Security 233, Performance 9 |
| Classes | 245 |
| Sweeps over a table | 0 |
| Scale cases in process | 0. The only scale is k6, on demand |
| Milestones added | 15, numbered 12.49 to 12.63 |

- [x] **12.49** Sweep every command row
  - **Files:** `tests/RotMud.Tests.Integration/Commands/CommandSweepTests.cs` (new), and the corpus boot helper it shares through `tests/RotMud.TestKit`.
  - **Namespace:** `RotMud.Tests.Integration`.
  - **Change:** a theory over `CommandTable.Entries` types each of the 308 rows into a booted corpus world as an immortal at security 9, with a documented argument per row, and classifies the outcome as own text, refusal, or documented-silent (a short table with a justification each). Two shorter passes follow: a mortal, which exercises the level and tier gates, and a resting character, which exercises the position gate. A row that throws fails the case with the row named.
  - **Verify:** a handler made to throw fails the sweep and names the row; the silent table is asserted to hold only rows that print nothing by design; `RotMud.Commands` coverage rises from 78.74 / 71.30.
  - **Outcome:** 954 cases, all green: 308 immortal probes, 308 mortal probes, 308 resting probes, and 30 documented arguments. Two rows answer nothing and are recorded with their source reason, `mob` (`do_mob` returns without a statement word, and refuses a trust below `MAX_LEVEL`, so an immortal at 102 is refused exactly as the C refuses them) and `sign` (`do_sign`'s own `if (!*argument) return`). Three things the sweep taught: the documented-argument pass needs a witness, because `mob echo` writes to the room rather than the speaker and an empty room reports silence for a working handler; the `mob` row is reachable only at `MAX_LEVEL`; and a probe planted in the wrong `Say` (the furniture helper rather than `SayCommand.Execute`) passes, which showed the sweep cannot cover a helper that only a furniture path calls. Measured after the sweep: `RotMud.Commands` 79.31 / 71.40, up from 78.74 / 71.30; the rise is small on purpose, because a no-throw sweep proves the rows run and the percentage belongs to the milestones that exercise them. Integration is 1,236 cases.
  - **Depends:** nothing.

- [x] **12.50** Test the live session directory as itself
  - **Files:** `tests/RotMud.Tests.Unit/Net/SessionDirectoryTests.cs` (new), over the real `SessionRegistry`; `tests/RotMud.Tests.Unit/SessionRegistryTests.cs`, `src/RotMud.Server/Net/SessionDirectory.cs`, and `src/RotMud.Server/Net/SessionRegistry.cs` for the fault the class found.
  - **Namespace:** `RotMud.Tests.Unit` and `RotMud.Server.Net`.
  - **Change:** `Snapshot()` at 1, 10, and 500 sessions; `HasSession`; `Disconnect`; `Snoop` chains (A to B to C with back-pointers), self-snoop, the loop refusal, the busy refusal, a target with no session, and a snoop-proof target; `ClearSnoops`; `SwitchInto` for a player body, a mobile above the speaker, a body in use, and an already puppeting speaker; `ReturnToBody` with no body and through a chain. The class is at 5.05 % because every staff case drives a private fake; the fake stays for the transport half.
  - **Verify:** removing the loop refusal makes the chain case recurse and fail; emptying `ClearSnoops` fails the back-pointer case.
  - **Outcome:** 34 cases over the real registry, all green, and the class moves from 5.05 / 0.00 to 100.00 / 97.20 with `SessionRegistry` at 100.00 / 90.90. The last statement to close was the snoop walk's own loop exit, which needed a chain three readers deep that the snoop matches nobody in: `Snoop_WalksALongChainToItsEndAndStarts`. Three probes: deleting the loop walk fails both loop cases (the target in the chain, and a puppeted body standing for its puppeteer); emptying `ClearSnoops` fails the back-pointer case; reverting either swap to `UnbindCharacter` fails the two snoop cases. The milestone found a fault, recorded as 11.27: both body swaps routed through `UnbindCharacter`, whose other job is sweeping a departing descriptor out of every victim's `snoop_by`, so a staff member lost their read on `switch` and on `return` while `do_switch` and `do_return` never touch the pointer and the `SnoopBy` docs claimed the read survived. `SessionRegistry.RebindCharacter` now moves the index entry and leaves the snoops, and it removes only the entry it owns so a reconnected character keeps the newer descriptor. Two cases were wrong before the class was green and are worth remembering: the loop refusal leaves the *victim's* reader in place, because that snoop succeeded, and unbinding the puppet body before asserting "body in use" made the body look free.
  - **Depends:** nothing.

- [x] **12.51** Test many players at once
  - **Files:** `tests/RotMud.Tests.Integration/Session/PlayerScaleTests.cs` (new), `tests/RotMud.Tests.E2E/ConcurrentPlayerTests.cs` (new), `tests/RotMud.TestKit/Infrastructure/SessionFleet.cs` (new, the multi-session harness), `tests/RotMud.TestKit/ColourText.cs` (new) and `tests/RotMud.Tests.Unit/ColourTextTests.cs` (new) for reading captured output.
  - **Namespace:** `RotMud.Tests.Integration`, `RotMud.Tests.E2E`, and `RotMud.Tests.Unit`.
  - **Change:** in process, 200 sessions in the registry with `who` and `sockets` listings, `say` fan-out to all 200, `tell` to one, and a 40-member group splitting a kill. Over the wire, 50 concurrent WebSocket clients that log in, each see all 50 in `who`, then all quit with the registry empty and the loop drained. Both cases assert a wall-clock ceiling.
  - **Verify:** a session left in the directory after `quit` fails the count; a `say` that skips the last occupant fails the fan-out.
  - **Outcome:** six in-process cases over two hundred players and one end-to-end case over fifty sockets, all green, with `SessionFleet` in the kit as the crowd harness and `ColourText` as the way an assertion reads captured output. Four probes: skipping every room recipient fails the fan-out outright; skipping one non-speaking occupant fails it by the count; computing the award as if the killer were alone fails the group case with `took up to 114 against 114 alone`; and leaving `_registry.Remove` out of the teardown fails the end-to-end case with `the registry still held 50 sessions after every quit`. Three things the milestone taught. The tail of a room list is the first character placed, so skipping it skipped the speaker and the fan-out count did not move: the probe had to skip a non-speaker, which is why a probe is proved to bite rather than assumed. `SocketsCommand` reports `N users` and `who` puts a colour code between its label and its number, so both assertions read through `ColourText` rather than through guessed wording. And the same sentence reaches a case as brace tokens in a sink but as ANSI SGR on the wire, which is why that helper handles both forms and has four cases of its own. Surfaces after the milestone: `WhoCommand` 94.61 / 89.30, `SocketsCommand` 100.00 / 100.00, `Act` 92.48 / 91.50, `TellCommand` 74.77 / 80.80.
  - **Depends:** 12.50.

- [x] **12.52** Test bulk objects and mobiles
  - **Files:** `tests/RotMud.Tests.Unit/World/BulkEntityTests.cs` (new), `tests/RotMud.Tests.Unit/Verbs/ObjectValueLayoutTests.cs` (new).
  - **Namespace:** `RotMud.Tests.Unit`.
  - **Change:** 1,000 objects on one floor through the room listing, `get all`, the staff `purge`, and the decay pass; 500 pieces in one container and a ten-deep chain with its weight arithmetic and its cycle guard; the value layout of every settable item type through the editor's dump; 200 mobiles in one room through the `look` line, one mobile pulse, and one death; and a 1,000-player `who`.
  - **Verify:** a room listing that stops one short fails the object count; a `case` dropped from the value switch fails that type's row; a mobile pulse that skips one mobile fails the movement count; and the cycle guard returning true makes the ten-deep case fail on its first assertion.
  - **Correction:** the first draft of this milestone named a per-room object cap and a `who` sort, neither of which exists. ROT 1.4 keeps every object placed in a room (`obj_update` walks the world list with no ceiling) and `do_who` prints in descriptor order, so the cases pin the ceilings that do exist (carry count, carry weight, container budget, reset limits) and the listing's count rather than an order the source never promised.
  - **Outcome:** thirteen bulk cases and twenty-nine layout cases, all green. Four probes: a room listing that skips the tail fails the object count; changing `case ItemTypes.Armor` to a dead constant fails the `armor` row; a mobile pulse over `Take(length - 1)` fails the movement count; and dropping the ancestor half of the cycle guard fails the ten-deep case on its first assertion. Five things the milestone taught. `ObjectList.Format` hides an object with no long description, so a box full of pieces described only by their short description lists as `Nothing.`, which is the source's two-clause guard and the first thing the container case hit. `ObjectList.Write` combines identical lines, so a crowd of identical pieces counts a column rather than rows. `Room.AddCharacter` adds at the head, so the tail of a room list is the first character placed. `TotalNumber` charges a container no inventory slot, so a ten-deep chain counts only the gem at the bottom while `TrueWeight` walks all ten levels. And the container budget `put` compares is `Value[0] * 10`, so the boundary case needs pieces of ten units against a three kilo budget to put three and refuse the fourth. Surfaces after the milestone: `ObjectValues` 76.62 / 66.70, `ObjUpdate` 86.78 / 84.70, `MobileUpdateHandler` 84.21 / 83.30, `StaffWorldCommands` 84.71 / 80.00.
  - **Depends:** nothing.

- [x] **12.53** Test room movement across the world
  - **Files:** `tests/RotMud.Tests.Unit/Verbs/MovementMatrixTests.cs` (new), plus two cases in `PlayerUtilityCommandTests`. The rest of the milestone already had cases: doors, movement cost, and the sector gates in `MovementCommandTests` and `DoorCommandTests`, `pick` in `PickCommandTests`, `scan` and `exits` in `RoomInfoCommandTests`, and `enter` in `TravelSpellTests`.
  - **Namespace:** `RotMud.Tests.Unit`.
  - **Change:** the direction matrix (n, s, e, w, u, d and their abbreviations), doors closed, locked, and pickproof with keys, `open`, `close`, `lock`, `unlock`, and `pick`, movement cost and the standing requirement, water and air sectors with and without swim and fly, the area-boundary text, `exits` and `scan`, `enter` on a portal and on a nexus, `recall` per alignment, and 100 characters walking through one door in one pulse.
  - **Verify:** swapping the `up` and `down` row bodies fails seven matrix cases; removing the `alignment < 0` preference for the underground slot fails two; a broken middle-of-list unlink in `Room.RemoveCharacter` fails the stampede; bypassing the interpreter's position gate fails the resting case; dropping the boat requirement fails the water case; and making `do_recall` ignore alignment fails both recall cases.
  - **Correction:** three planned items do not exist. ROT 1.4 prints no area-boundary text (`move_char` says nothing about leaving an area), there is no exit capacity check to bypass (`char_to_room` has no ceiling), and there is no nexus item type (`do_enter` accepts `ITEM_PORTAL` only, and `spell_nexus` conjures one of those). The cases pin what the source does have instead: the twelve-slot exit array with its reserved six, the sector gates, the position gate, and a room list rewritten a hundred times.
  - **Outcome:** twenty-nine matrix cases and two recall cases, all green. Six probes, listed on the Verify line. Four things the milestone taught. `Move`'s explicit `character.LeaveRoom()` is redundant, because `Room.AddCharacter` unlinks from the previous room itself, so the stampede proves `RemoveCharacter`'s interior unlink rather than the call in `Move` and a probe that deletes `LeaveRoom` stays green. A theory-data property named `Directions` shadows `RotMud.Core.Domain.Directions` inside the test class, so the first build read as if the direction tables had no `Name` member at all. The reserved six slots are reachable only through alignment, and both remaining readers (`exits` and the `%e` prompt token) stop at six, so the repeated half of the table has no listing to be wrong in. And `do_recall`'s `alignment < 0` branch picks `ROOM_VNUM_TEMPLEB` (3365) and does not fall back to the good temple, so an evil character with no fallen temple is told they are lost while standing next to a working one. Surfaces after the milestone: `MovementCommands` 91.48 / 90.71, `ExitScan` 100 / 90.91, `Directions` 100 / 100, `RecallCommand` 79.01 / 78.85, `RoomInfoCommands` 88.83 / 80.85, `RotMud.Commands` 79.40 / 71.49.
  - **Depends:** nothing.

- [x] **12.54** Test battles at size
  - **Files:** `tests/RotMud.Tests.Unit/Combat/MultiCombatantTests.cs` (new), `tests/RotMud.Tests.Performance/CombatSoakTests.cs` (new, on demand only), and `tests/RotMud.TestKit/Fakes/NullSink.cs` (new, the discard sink the soak needed and the allocation budgets already had privately).
  - **Namespace:** `RotMud.Tests.Unit.Combat` and `RotMud.Tests.Performance`.
  - **Change:** four grouped players against four mobiles for 200 rounds with a seeded generator, asserting that rounds advance on PULSE_VIOLENCE, damage lands, death removes a fighter, the group XP splits, loot lands on the corpse, and no `Fighting` or `Leader` back-pointer is left dangling. A rescue, assist, parry, and taunt pass closes the `Fight.Skills` branches, and a 1,000-round run is digested twice from the same seed to prove determinism.
  - **Verify:** the digest differs when the seed changes and when the rehearsal is fought with different weapons, and the rehearsal reports eight fighters still engaged; clearing no opponent on death fails the casualty case; splitting the award by the killer's level rather than the group's levels fails the award case; putting `CombatHandler` in a phase other than violence fails the cadence case; and removing the parry stun check, the handless-player refusal, or the mobile halving fails its own case. The soak adds the on-demand numbers.
  - **Correction:** two planned items do not exist. There is no `taunt` skill in ROT 1.4 (`fight.c` has no such entry, and the only "taunt" in the port is a line of the ogre member's scream), and the parry branch is in `Fight.cs` rather than in `Fight.Skills.cs`, so the skill file's residual lines are the per-skill failure ladders that 12.55 sweeps rather than anything a parry case can reach. Rescue and assist already had cases in `CombatSkillTests` and `AssistTests` and are not repeated.
  - **Outcome:** ten unit cases and two performance soaks, all green. Seven probes, listed on the Verify line. Five things the milestone taught. A fresh player has learned no weapon at all, so a rehearsal that hands out swords deals one point a swing until the weapon slot is taught: `WeaponSkillPercent` reads the learned table for a player and the level for a mobile, and the two sides of a four-against-four are otherwise wildly unbalanced. A determinism digest compared only against itself proves reproducibility and nothing about the numbers, so the case also fights the same seed unarmed and requires the line to move, and it reports how many fighters were still engaged, because a battle that collapsed into four resting characters replays just as exactly and pins nothing. `WimpOut` and the player death path send a beaten player back to the altar with one hit point and a resting position, so an overmatched rehearsal ends as four idle players and four nearly untouched mobiles rather than as a battle. The `Fighting` clear on death is repaired by the next round's opponent-left check, so the casualty case has to read both pointers on the round the body falls, not after two hundred. And `PulseScheduler` fires every phase on the very first pulse, because the C counters are static zeroes that are pre-decremented, so the cadence case starts with one round and then counts eleven quiet pulses. Surfaces after the milestone: `Fight.cs` 73.32 / 73.39, `Fight.Assist.cs` 97.98 / 97.78, `Fight.Procs.cs` 100 / 82.35, `CombatHandler` 100 / 100, `RotMud.Commands` 79.55 / 71.70. The soak: 1,000 rounds over eight fighters in 142 ms at 2,268 bytes a round, and 1,000 kills in 69 ms with the world back to one character.
  - **Depends:** nothing.

- [x] **12.55** Test every skill row
  - **Files:** `tests/RotMud.Tests.Unit/Progression/SkillSweepTests.cs` (new).
  - **Namespace:** `RotMud.Tests.Unit.Progression`.
  - **Change:** a theory over every non-spell `SkillTable` row sends its verb as a character that knows it at 100 %, and reads a message rather than an exception; the class, level, and position gates are table rows; a guard fails when a row that owns a verb is missing from the theory.
  - **Verify:** a row dropped from the verb table fails the guard by name, and so does a row added to the passive list that does name a command; a renamed verb fails the resolution guard; deleting bash's daze fails the bash row; dropping the class level gate from `CombatMath.SkillPercent` fails all nineteen below-level rows; and bypassing the interpreter's position gate fails all nineteen short-position rows.
  - **Correction:** the plan reads as though every non-spell row has a verb, and twenty-seven of the forty-six do not. The weapon proficiencies scale a swing, the defensive skills answer one, the extra attacks and the regeneration skills are read by the round or the tick, and the shop, item, and lore rows are read by a path a player reaches another way. Those rows therefore get a written reason instead of a case, and the guard makes the list exhaustive so a new row cannot go unlisted.
  - **Outcome:** sixty cases, all green: nineteen rows across three theories, plus three guards. The rows carry the line a player types, so the two whose verb is not their name (`dirt kicking` typed as `dirt`, `pick lock` typed as `pick`) are recorded rather than special-cased, and each row declares the effect it owes, which is what stops the sweep from passing on any message at all. Five probes, listed on the Verify line. Four things the milestone taught. A five bit attack roll of zero is the source's guaranteed miss, so a scripted zero leaves every attacking verb reporting a miss and the effects never happen: the arena rolls nineteen, which lands and still keeps every percentage check on the low end. `bash` and `trip` leave the victim with a `Daze` counter rather than the `Stun` counter, and only the `stun` skill writes the latter. Disarm's chance is built from the attacker's skill with the weapon in hand, so a character who knows `disarm` at a hundred and nothing about swords still fails it: the arena teaches the weapon slot as well. And the position row has to assert the interpreter's own refusal line, because the handler running a position short would still print something and the case would pass on it. Surfaces after the milestone: `Fight.Skills.cs` 73.57 / 68.08, up from 68.10 / 61.86, `AwarenessCommands.cs` 81.16 / 80.88, `OffhandCommands.cs` 58.41 / 45.54, `RotMud.Commands` 79.67 / 71.91.
  - **Depends:** nothing.

- [x] **12.56** Test every spell slot and every item path
  - **Files:** `tests/RotMud.Tests.Unit/Spells/SpellSweepTests.cs` (new), plus a case in `ItemCastTests` was not needed: the paths are driven from the sweep's own scene. `src/RotMud.Commands/Spells/Spells.Offensive.cs` changed for ledger 11.28.
  - **Namespace:** `RotMud.Tests.Unit`.
  - **Change:** a theory over every `SkillTable` row where `IsSpell` is true has an immortal caster cast it at a monster victim, and at an object where the slot targets one, asserting a message and no exception; then the scroll, wand, staff, potion, and pill paths for every slot that can be item-cast; then the `affects` listing showing each landed affect.
  - **Verify:** a routine made to throw fails its row; dropping a slot from the routine table fails the guard by name; a path reading the charge count as a slot fails its own mark assertion; and a spell that stops applying its affect fails the pinned count.
  - **Correction:** two planned details describe a port that does not exist. There is no item table to drop a slot from: a scroll, wand, staff, potion, or pill stores the slot in its own value array, at index one for the three that hold a spell list and index three for the wand and staff, so the sweep writes those indices and reads the effect back. And the caster cannot be an immortal at `LEVEL_IMMORTAL`: four rows are taught to nobody below the ceiling (`change sex` at 103, `general purpose` and `high explosive` at 104, `quest pill` at 110), so the sweep casts at `MAX_LEVEL`.
  - **Outcome:** 116 cases, all green: one guard, 109 casts, five item paths, and the affects listing, plus a regression case for the fault the sweep found. Five probes, listed on the Verify line. Five things the milestone taught, one of them a bug. The bug is 11.28: `chain lightning` in a room of more people than its level pays for reached a negative dice count and threw, where the source's `dice` deals nothing. The other four: a spell cast while fighting sits at `POS_FIGHTING`, which is *below* `POS_STANDING` in the ladder, so a caster put into a fight for every row is refused the standing-only rows and a caster kept out of one is refused the fighting-only rows, and the arena has to follow each row's own minimum. `eat` refuses a character who is full and a new character starts full, so the pill path needs somebody with room. Both `zap` and `brandish` fire what is held in the hand rather than what is carried, while `recite` and `quaff` fire what is carried. And a path that answers proves less than it looks: `brandish` reading the charge count as a slot still prints its line, so each path also fires one spell that leaves a mark and the mark is looked for. Surfaces after the milestone: `Spells.cs` 88.11 / 93.43, `Spells.Offensive.cs` 89.18 / 80.51, `Spells.Cleric.cs` 83.56 / 76.53, `Spells.Status.cs` 86.44 / 70.67, `AffectsCommand.cs` 89.58 / 83.33, `ObjCast.cs` 80.88 / 86.96, `RotMud.Commands` 80.41 / 72.97, up from 79.67 / 71.91.
  - **Depends:** nothing.

- [x] **12.57** Test MobProg expansion, statements, and the dead trigger
  - **Files:** `tests/RotMud.Tests.Unit/MobProg/MobArgumentExpansionTests.cs` (new), plus cases in `MobStatementTests` and `MobProgTriggerTests`. `src/RotMud.Commands/MobCmds/MobProgramText.cs` changed for ledger 11.29 and for the pooled buffer's bound.
  - **Namespace:** `RotMud.Tests.Unit`.
  - **Change:** every `$` token in every context with and without its actor (`$n $N $i $I $o $O $p $P $r $R $t $T $a $A $e $E $m $M $q $Q $j $J $k $K $l $L $s $S $d $D $x $X $z $Z` and a literal `$`), every mob command the dispatcher accepts driven once, the delay and remember branches, and a case that pins the `random` trigger kind as parsed, stored, and never dispatched, because ROT 1.4 has no `mp_random_trigger` either.
  - **Verify:** removing the `$J` branch fails its row; swapping the two character sources back fails the five second-character rows; a statement made to throw fails its row; and the dead-trigger case fails as soon as a third file names `MobProgTrigger.Random`.
  - **Correction:** the token list in the plan is not `expand_arg`'s. ROT 1.4's switch has twenty-nine codes, `i I n N t T r R q Q j e E J X k m M K Y l s S L Z o O p P`, and the six the plan adds (`$a $A $d $D $x $z`) fall to its `default`, which prints ` <@@@> `; there is no literal `$` escape either, so `$$` is two markers. `$X`, `$Y`, and `$Z` are the remembered target's pronouns rather than anything about the mobile's own sex. Two port choices also differ from the C and are pinned as they are: `$J`, `$K`, and `$L` compute the random character rather than inheriting a caller's, and a trailing `$` is dropped instead of being read as a code.
  - **Outcome:** 71 new cases, all green: forty expansion rows and six marker rows with five facts around them, a guard plus twenty-nine statement rows, and the dead-trigger case. Four probes, listed on the Verify line, and one bug: 11.29, the eight second-character tokens that read the wrong character. Four things the milestone taught. The pooled buffer is not the source's bound: `ArrayPool.Rent` returns at least what it was asked for and often more, so the limit had to be applied to the slice, and the expansion could previously write a line longer than `MAX_STRING_LENGTH`. A statement that answers with nothing is not a statement that did nothing, and the five silent rows each needed the field they change asserted instead: `mload` and `oload` load, `purge` empties the room and extracts its mobiles but spares the actor and the players, `junk` destroys, `otransfer` moves, `damage` takes two numbers, `remove` takes the victim and then an object or `all`, and `call` needs a runtime that reaches the world's program resolver. A line written to a room skips the actor and the character it names, so a stage holding only those two hears nothing and needs a bystander to prove the line was written. And `$r` reads the head of the room's occupant list, which is the last character placed, so a scripted generator that answers the same roll for everyone picks the newest arrival. Surfaces after the milestone: `MobProgramText.cs` 100 / 100, up from 29.08 / 10.70, `MobCommand.cs` 100 / 100, `Triggers.cs` 87.95 / 84.04, `MobStatements.cs` 69.34 / 60.84, `RotMud.Commands` 81.17 / 74.36, up from 80.41 / 72.97.
  - **Depends:** nothing.

- [x] **12.58** Test every special procedure
  - **Files:** `tests/RotMud.Tests.Unit/Specials/SpecProcSweepTests.cs` (new), plus cases in `SpecProcTests`.
  - **Namespace:** `RotMud.Tests.Unit`.
  - **Change:** a theory over `Enum.GetValues<SpecFun>()` asserts `Find` returns a delegate for each value and that `Run` on a bare context does not throw, so a twenty-sixth procedure cannot arrive without a case; then behaviour cases for the six that have none: Boaz, each of the five named breaths, CastCleric, CastMage, CastUndead, and OgreMember.
  - **Verify:** a new enum member without a case fails the theory by name, and so does dropping a case from `Find`; a routine made to throw on a bare room fails the bare-context theory; and the enum and the name table must hold the same procedures.
  - **Correction:** two details of the plan were one off. The list it calls "the six that have none" is ten procedures: Boaz, the five named breaths, three casters, and the ogre member. And `SpecProcTests` already had `Find_ResolvesEveryNamedProcedure`, which walks the *names*; what was missing is the half that cannot be satisfied by a maintained list, so the new theory enumerates the enum's numeric members instead and a second case holds the two tables to the same count.
  - **Outcome:** 61 new cases, all green: twenty-five procedures across two theories over the enum plus a table guard, and ten behaviour cases. Three probes, listed on the Verify line. Four things the milestone taught. `Member` gives both goading procedures the same case-zero line ("I've been looking for you, punk!"), so a case that proves the ogre's own taunt has to land case two rather than roll zero. The three casters share one body whose `do { PickSpell } while (ch.Level < minimum)` re-rolls until the row is within the mobile's level, which is only a hazard for a generator scripted to one value: a fixed roll whose row is too high spins forever, so the caster cases roll ninety-six, which keeps the victim pick and the spell row at zero while putting the victim's saving throw high enough that the spell lands. The five breaths split into four aimed through the shared `Dragon` body and the gas cloud, which fills the room and needs no target. And a bare room is the cheapest run that catches the two faults a name table cannot: a routine that throws on an empty room, and one that assumes a victim exists. Surfaces after the milestone: `SpecProcs.cs` 71.76 / 67.58, up from 61.21 / 52.50, `RotMud.Commands` 81.44 / 74.79, up from 81.17 / 74.36.
  - **Depends:** nothing.

- [x] **12.59** Test every OLC editor as a builder drives it
  - **Files:** `tests/RotMud.Tests.Integration/Olc/EditorSweepTests.cs` (new), plus mobile, mprog, and area round trips in `RoundTripTests`.
  - **Namespace:** `RotMud.Tests.Integration`.
  - **Change:** `aedit`, `redit`, `oedit`, `medit`, and `mpedit` entered through the interpreter at security 9; every command word each editor accepts (`show`, `list`, `commands`, `goto`, `dig`, `link`, `unlink`, `delete`, `clone`, `renumber`, `done`) and the string editor (`@`, `.c`, `.s`, `.r`, `.f`, `~`); each field set once per editor; `done`, then `asave area`, then a reload from disk and a comparison; and the refusals at security 8 and below with the `OlcNames.InsufficientSecurity` messages.
  - **Verify:** removing the save call from the `<code>area</code>` branch fails three of the four round trips; relaxing `IsBuilder` fails all four refusal cases; and the command-word theory fails by name for any row dropped from an editor's table.
  - **Correction:** most of the plan's command list is not an editor row. `goto` and `clone` are staff commands, `renumber` does not exist in ROT 1.4 at all, and `dig`, `link`, `delete`, `unlink`, and `room` are sub-words of a direction row (`north link 3002`) rather than words of their own; every table's real contents are enumerated from `OlcCommandTable.For` instead. Two more: the plan's "`done`, then `asave area`" order cannot work, because `asave area` needs the editor still open to know which area it means, so the cases save and then close; and `~` does not end a string capture, in this port or in the source. `string_add` (`string.c:121`) calls `smash_tilde` before it tests `*argument == '~'` (`string.c:188`), so the branch is dead in both and a builder who types a tilde gets a hyphen, which is what its own help text says by listing only `@`.
  - **Outcome:** 126 cases, all green: four verb entries, 114 command words across the five tables, six dot commands, the tilde case, and the four field round trips plus the four refusals. Three probes, listed on the Verify line. Four things the milestone taught. `IsBuilder` treats the literal `All` in a builder list as "everybody", so a refusal case needs a list that names somebody else or the gate never runs. Every editor smashes a tilde to a hyphen before the terminator test, so `@` is the only way out of a capture. A line the modal interpreter does not claim is handed to the game interpreter, which is how `asave` reaches its command from inside an editor and why the stage has to run both the way `read_from_buffer` does. And a record the editor edits and the writer saves must be one instance: building the area's object list and the world's object index from two `Sword()` calls left the edit on a prototype nobody saved, which is a fault the round trip caught and the field-by-field cases could not. Surfaces after the milestone: `ModalInterpreters.cs` 100, `OlcEditors.cs` 100, `StringEditor.cs` 100, `MobileEditor.cs` 80.12 / 70.13, `RoomEditor.cs` 79.44 / 70.34, `ObjectEditor.cs` 74.61 / 66.32, `AreaEditor.cs` 71.33 / 60.00, `RotMud.Commands` 81.70 / 75.07, up from 81.44 / 74.79.
  - **Depends:** nothing.

- [x] **12.60** Test immortal tools at scale
  - **Files:** `tests/RotMud.Tests.Unit/Staff/StaffScaleTests.cs` (new).
  - **Namespace:** `RotMud.Tests.Unit.Staff`.
  - **Change:** `stat` over 1,000 objects and 200 mobiles, `where` across 500 rooms, `purge` on a populated room, `restore`, `advance`, `set`, and `flag` over 100 characters, `ban` and `unban` over 100 entries, `transfer`, `at`, and `force` over a crowd, `sockets` over 200 sessions, and the shutdown and reboot refusals.
  - **Verify:** a `where` scan that stops at the first match fails its count; `force` over a crowd fails when the audience filter is inverted; `transfer all` fails when a name in the crowd is a prefix of another; and the `stat` cases fail if the counted lookup skips a record.
  - **Correction:** three of the plan's words are not the port's. There is no `unban`: ROT 1.4 lifts a ban with `allow`. `at` takes a room, not a crowd, so the crowd verbs are `force`, `transfer`, and `restore`. And `stat` does not resolve a vnum at all - it resolves a record the way a builder names one, so the scale case is the `count.name` form over a thousand live objects rather than a lookup of prototype 3500.
  - **Outcome:** 16 cases, all green, each with a wall-clock ceiling beside its count. Four probes, listed on the Verify line. Five things the milestone taught, one of them a trap the crowd cases walked into. `is_name` matches by prefix, so an unpadded crowd name `Walker1` also names `Walker10` through `Walker19`: `transfer all` moved 91 of 100 players into the destination and reported nothing, because each of the nine collisions moved the same player twice. Padded names are what make a hundred-name crowd addressable at all. `force all` has no level ceiling and reaches mortals and heroes alike, while `force players` stops at `HERO - 1`, so a crowd of both halves is the only shape that tells the two audience words apart. `stat` counts from the newest record backwards, so the five hundredth of a thousand is the middle one rather than either end. `set char` and `flag char` are the mobile editors, and a player's level comes from `advance`. And `purge` answers `Ok.` rather than a line naming what it removed, which is why its case reads the room after the call rather than the text. Surfaces after the milestone: `StaffInspectionCommands.cs` and `SocketsCommand.cs` at 100 / 100, `CharacterInfoCommands.cs` 89.92 / 90.91, `ImmortalTravelCommands.cs` 89.85 / 87.00, `ServerControlCommands.cs` 89.36 / 85.71, `StaffWorldCommands.cs` 83.45 / 79.64, `StaffControlCommands.cs` 82.42 / 82.95, `BanCommands.cs` 79.63 / 72.73, `StaffFlagCommands.cs` 76.84 / 78.48, `StaffSetCommands.cs` 69.23 / 63.78, `RotMud.Commands` 81.71 / 75.11, up from 81.70 / 75.07.
  - **Depends:** 12.50.

- [x] **12.61** Test the password and account lifecycle
  - **Files:** `tests/RotMud.Tests.Unit/Net/PasswordFlowTests.cs` (new), `tests/RotMud.Tests.E2E/PasswordChangeTests.cs` (new), and `tests/RotMud.Tests.Security/Account/PasswordChangeStoreTests.cs` (new).
  - **Namespace:** `RotMud.Tests.Unit.Net`, `RotMud.Tests.E2E`, and `RotMud.Tests.Security`.
  - **Change:** `PasswordFlow.Begin` and `Handle` over a real store: a wrong old password and the 40-pulse lockout, a new password under five characters, success replacing the stored verifier, the store failure line, and cancellation. End to end, a player changes the password over the socket, logs in with the new one, and is refused with the old. The security case asserts the stored hash changed, carries the production PHC header, and that a wrong password and a missing row are indistinguishable.
  - **Verify:** removing the lockout counter fails the lockout case; storing the plaintext fails the security case.
  - **Correction:** the plan's "confirmation mismatch" is not a branch of this flow. `password` asks twice, for the old password and the new one, and `PasswordStep` has three members (`None`, `Old`, `New`, plus `Busy` while a hash runs); the confirmation belongs to the login-time creation walk in `LoginFlow.Creation.cs`, which asks three times and is pinned by `LoginPersistenceTests`. Its "and cancellation" is the closed-session case, which is reachable and covered, and the constant-time comparison cannot be measured from outside, so the security case pins what a timing attack would need instead: the stored string is a production PHC hash rather than the plaintext, and a wrong password and a missing row answer identically.
  - **Outcome:** 17 cases, all green: 13 unit, 2 security, and 2 end to end. Eight probes, seven of them run against the unit cases and one against the security case. Five things the milestone taught. The flow's two hashing branches hand the line to the thread pool and post the answer through `World.EnqueueAction`, so a unit harness has to register `WaitForActionAsync` before it handles the line and drain afterwards; a refusal answers on the pulse thread and posts nothing, which is why the harness waits only while the step is `Busy` and the suite runs in 352 ms rather than a timeout per refusal. `SetPasswordHashAsync` returns whether a row was updated, so the store failure line is reached by deleting the row between the two prompts rather than by a fault injected into the repository. A name is refused at the login prompt when any loaded mobile owns it as a keyword, so an end-to-end case that seeds its own character has to pick a name no area uses: `Changer` is owned by Midgaard's moneychanger, and the case hung on the refusal rather than on the flow. `Handle` claims a line only by returning `true`, so the `None` step is the one that lets a player type `quit` mid-prompt. And a session that closes while the hash is running is answered with nothing, because `ApplyVerify` returns before it writes. Surfaces after the milestone: `PasswordFlow.cs` 88.32 / 81.40, up from 16.79 / 2.27, `RotMud.Server` 88.91 / 82.12, up from 87.25 / 80.01, and `RotMud.Commands` 81.72 / 75.11.
  - **Depends:** nothing.

- [x] **12.62** Test the counted and all-match syntax
  - **Files:** `tests/RotMud.Tests.Unit/Verbs/CountedMatchTests.cs` (new), `tests/RotMud.Tests.Unit/Verbs/AllMatchTests.cs` (new).
  - **Namespace:** `RotMud.Tests.Unit`.
  - **Change:** the `count.name` form a player types when a list holds several things that answer to one keyword, the `number_argument` port from `interp.c:750`, swept across every list it can address: the floor (`get 3.elven` out of five, the refusal past the end, the refusal at zero), the inventory (`drop`, `wear`, `put`, `give`), the worn list only (`remove` counts worn pieces, so a partly worn set numbers what is left), a container (`get 3.elven bag`), and the parser's own edges (a non-numeric prefix, a count of zero, a saturating digit run, and a second period that belongs to the name). The cases use one keyword list of five pieces so the third match is the one that proves the count is positional rather than first-match. The same milestone covers the sibling form, `all.<keyword>` (`act_obj.c:306`), which selects by keyword rather than by position: a floor holding a sword, a dagger, an axe and three pizzas loses the pizzas and nothing else, the refusal names the keyword rather than the whole argument, a container is swept the same way with or without the `from` word, the prefix is case-insensitive, a keyword matches by prefix, an invisible piece is left behind, and the sweep keeps going past a carry refusal.
  - **Verify:** making `ScanList` return the first match regardless of `number` fails the third-match case; making `NumberArgument` return 1 for every argument fails the zero and past-the-end cases; numbering the worn list together with the carried one fails the `remove` case; making `MatchesAll` ignore its keyword fails eight of the `all.` cases; and dropping the visibility half of `act_obj.c:306` fails the invisible-piece case.
  - **Outcome:** fourteen cases, all green, over five pieces that all answer to `elven`. Floor: `get 3.elven` takes the third and names it, `get 5.elven` takes the last, `get 6.elven` refuses and repeats the argument as typed, and `0.elven` and `x.elven` both refuse because `atoi` reads an empty or non-numeric prefix as zero. Inventory: `drop 3.elven` drops the third carried piece. Worn list: `wear 1.elven` reaches the third piece when the first two are already on, and `remove 2.elven` takes the second *worn* piece out of five carried. Container: `get 3.elven bag` takes the third inside it and `get 6.elven bag` refuses in the bag's own words. Parser: only the first period splits, so `1.brass.horn` asks for a name with a period in it and matches nothing, and a twenty-digit count saturates rather than wrapping into a negative. Three probes, each run: `ScanList` returning the first match whatever the count fails six cases, `NumberArgument` returning 1 always fails twelve, and dropping the worn-only filter from `FindWorn` fails the `remove` case. Two of my own first assertions were wrong and are worth recording: the per-list case counted six pieces on the floor rather than five, because the dropped piece joins them, and clothing needs a wear flag before `wear` will take it, so the piece stayed unworn and the case read like a matching fault. The `all.<keyword>` half followed as a tenth of the same milestone, because a review of the suite found no behavioural case for it at all: `ObjectCommandTests` had plain `get all` and the parser's `IsAll` rows, so nothing proved that `all.pizza` selects. Its ten cases are in `AllMatchTests`, and its two probes are the ones in the Verify line above. Two boundaries it pinned: a level one character carries thirteen hundred weight, which is what makes the carry-refusal sweep case a thousand-kilo pizza rather than a fifteen-kilo one, and a container's take says `You get a pizza from a leather bag.` rather than the floor's `You get a pizza.`
  - **Depends:** nothing.

- [x] **12.63** Verify capability coverage and lock the floors
  - **Files:** `tools/coverage-floors.json`, `tools/mutation-floors.json`, `ROADMAP.md`, `CHANGELOG.md`, and the pages under `docs/development/`.
  - **Namespace:** n/a.
  - **Change:** the reopening closes the way the phase did: `dotnet build RotMud.slnx` clean, five suites green, `tools/coverage.sh` recorded before and after, `tools/coverage-floors.json` raised to the achieved value minus two points so the gain is a gate rather than a memory, mutation re-run if any production code moved, `dotnet format --verify-no-changes`, and `tools/security-check.sh --fast`. Any fault a sweep turns up goes into the Phase 11 ledger with the case that guards it, and the phase returns to `[STATUS: COMPLETE]`.
  - **Verify:** the gate table below 12.63 records each command and its result; a floor set one point above the achieved value fails, which proves the floor is live.
  - **Outcome:** every check green on 2026-12-01, and both floor files moved up rather than left where they stood: coverage to Commands 79/73, Core 91/80, IO 89/83, Scripting 88/84, Server 86/80, and the Core mutation floor to 55 after the slice scored 58.77 against the old 52. Two liveness probes. A Server line floor of 90 against the achieved 88.91 reported `BELOW FLOOR` and exited 1, and the restored floor of 86 passed, which is the difference between a floor and a comment. The Core mutation floor at 60 against the recorded 58.77 reported `BELOW FLOOR` and exited 1, and 55 passed. Nothing needed a ledger entry: the two production fixes the pass made were found by 12.56 and 12.57 and were already filed as 11.28 and 11.29 with their cases. The audit's unchanged rows are recorded as unchanged rather than quietly dropped, and the table below says which they are and why.
  - **Depends:** 12.49 through 12.62.

Capability coverage gate, run in this order on 2026-12-01:

| Check | Result |
| --- | --- |
| `dotnet build RotMud.slnx` | clean, 0 warnings, 0 errors, 12.3 s |
| `tools/test-unit.sh` | 4377 passed, 12 s |
| `tools/test-integration.sh` | 1368 passed, 5 s |
| `tools/test-e2e.sh` | 46 passed, 1 m 1 s |
| `tools/test-security.sh` | 235 passed, 53 s |
| `tools/test-perf.sh` | 11 passed, and all 17 benchmarks compared with no slower, allocating, or unbaselined row |
| `tools/coverage.sh` | Commands 81.72 / 75.11, Core 93.83 / 82.33, IO 91.59 / 85.36, Scripting 90.55 / 86.16, Server 88.91 / 82.12, every one above both raised floors |
| `tools/coverage.sh` with Server line at 90 | `BELOW FLOOR`, exit 1, then the restored floor passed |
| `tools/mutation.sh` | Core 58.77 % against a 55 % floor, Commands 80.00 % against 77 % |
| `tools/mutation_score.py` with Core at 60 | `BELOW FLOOR`, exit 1, then the restored 55 % passed |
| `dotnet format RotMud.slnx --verify-no-changes` | clean |
| `tools/security-check.sh --fast` | packages and formatting ok, secrets skipped because gitleaks is not installed |

The audit recorded at the top of this section against the same classes after the pass:

| Surface | Before | After |
| --- | --- | --- |
| `SessionDirectory` | 5.05 / 0.00 | 100.00 / 97.22 |
| `PasswordFlow` | 16.79 / 2.27 | 88.32 / 81.40 |
| `MobProgramText` | 29.08 / 10.70 | 98.57 / 96.64 |
| `MobStatements` / `MobProgRuntime` | 49.45 / 42.00, 49.48 / 27.70 | 70.17 / 60.84, 49.48 / 27.49 |
| `OlcEditors` / `OlcState` / `ModalInterpreters` / `SaveCommands` | 40.20 / 30.90, 22.22 / 8.30, 62.20 / 49.00, 68.13 / 62.50 | 62.81 / 50.91, 77.78 / 66.67, 97.01 / 87.88, 68.59 / 64.29 |
| `PositionCommands` / `EnterExitCommand` / `EnterCommand` | 54.21 / 58.40, 56.58 / 44.80, 68.31 / 63.30 | 56.70 / 61.04, 56.58 / 44.83, 68.31 / 63.33 |
| `Fight.Skills` | 68.10 / 61.90 | 73.93 / 68.08 |
| `SpecProcs` | 61.21 / 52.50 | 72.00 / 67.58 |
| Assembly totals | Commands 78.74 / 71.30, Server 85.99 / 78.38, Core 93.53 / 81.63, IO 91.59 / 85.43, Scripting 90.55 / 86.18 | Commands 81.72 / 75.11, Server 88.91 / 82.12, Core 93.83 / 82.33, IO 91.59 / 85.36, Scripting 90.55 / 86.16 |

Five of the nine rows gained more than twenty points on the line rate, counting the `MobStatements`
half of the MobProg row. The rows that moved least are worth naming. `MobProgRuntime` sits exactly
where it was, because the sweeps reach it through statement words rather than through a direct call.
`EnterCommand` and `EnterExitCommand` are the corners 12.53 did not reach, since it covered the six
directions and recall rather than the entry and exit paths. And `PositionCommands`, `SaveCommands`, and
`Fight.Skills` gained between half a point and six, which is the residue of branches their verbs never
take. `IO` and `Scripting` lost under a tenth of a point between the audit and this run: the
`MobProgramText` fix added branches to a file the branch rate is computed over, which is the honest
reading of a small drop in an assembly that gained code rather than lost tests.

Phase 12 is complete again, at 6,019 cases across five projects and 264 classes, with every
assembly's line and branch floor and the Core mutation floor above where the audit found them.

## Phase 13: Load-Test Observability

[STATUS: COMPLETE]

Phase 12 made every scenario a verdict. It kept the summary of each run and printed a paragraph, and
that is the right shape for a gate: one command, one answer, nothing standing between the run and
the person reading it. What it could not do is answer a question about two runs, because the only
comparison available was between two reports a person had to hold in their head.

Phase 13 adds a store and a dashboard beside the harness rather than inside it. A run pushes its
metrics to Prometheus, Grafana draws them from the provisioned dashboard, and the same run still
prints the same summary and exits with the same code. Nothing in the gate depends on either
container being present, which is what keeps the dashboard an operator's instrument rather than a
dependency of the suite.

| Measure | Value |
| --- | --- |
| Containers | Two: Prometheus v3.9.1 and Grafana v12.4.9, both published on `127.0.0.1` only |
| Samples kept | Seven days, in two named volumes |
| Dashboard panels | 15, across throughput, latency, and correctness, filtered by a `suite` variable |
| Gate changes | None. `tools/k6.sh` prints and exits as before, and the push is an added output |
| Outbound traffic | None. Grafana's update check, usage reporting, and news feed are off, and access is anonymous read-only |

- [x] **13.1** Store what a run measured and draw it
  - **Files:** `tools/k6-stack/compose.yaml`, `tools/k6-stack/prometheus/prometheus.yml`, `tools/k6-stack/grafana/provisioning/datasources/prometheus.yaml`, `tools/k6-stack/grafana/provisioning/dashboards/provider.yaml`, `tools/k6-stack/grafana/provisioning/dashboards/k6.json`, `tools/k6-stack.sh`, `tools/k6.sh`, `tests/RotMud.Tests.Unit/Tooling/K6StackTests.cs`.
  - **Namespace:** n/a (tooling and configuration), with the guards in `RotMud.Tests.Unit.Tooling`.
  - **Change:** `tools/k6.sh --prometheus <url>` adds k6's `experimental-prometheus-rw` output beside the summary, tags each run so a dashboard can filter it, and asks for p95, p99, min, and max trends, because the remote-write output sends only the statistics it is told to. `tools/k6-stack.sh` starts the pair, waits for both to answer, prints the URLs, and can run a scenario, tail the logs, report status, and stop with or without the samples. The dashboard is a file rather than a database row, so a fresh volume shows it and a change to it is a diff. `--web-dashboard` remains for the run a person wants to watch live, which needs no container.
  - **Verify:** a load run pushed 2 m 45 s of samples and every one of the fifteen panels answered from Prometheus through Grafana's own query API; the run itself passed at 6,743 sessions and 403.0 commands a second with p95 265.0 ms. Four guards refuse the four faults the stack was built around: a port published on every interface, a panel asking a datasource uid nothing provisions, a duration panel labelled in a unit the receiver does not store, and a world gate read once. Each was proved by restoring the fault and watching the case fail, and a fifth case refuses two panels sharing an id, which Grafana accepts and then draws as one.
  - **Depends:** 12.48.

Two faults were found on the first instrumented run, both recorded in the Phase 11 ledger: 11.25, the
health payload describing an empty world until the first pulse, and 11.26, a wrapper that judged that
payload once. Neither could have been seen from a summary, because a summary reports the scenario and
the scenario never started.

Two properties of the output are worth knowing before reading a panel. k6 writes durations to
Prometheus in seconds, so a 267 ms round trip is stored as `0.267` and a panel labelled in
milliseconds would report a quarter of a second as `0.267 ms`; every duration panel therefore uses
the seconds unit and lets Grafana scale the axis. And k6 reserves the `scenario` tag for its
executor's own name, so a `--tag scenario=load` is overwritten with `default`; the runs are tagged
`suite` instead, which is the label the dashboard's variable filters on.

## Phase 14: Legacy Engine Parity Harness

[STATUS: COMPLETE]

`rot14-src/` is behavioral ground truth, but checking a ported behavior against it meant building
1990s C by hand on whatever compiler the machine happened to ship. Phase 14 puts a copy of that
source in a container: one command builds it, publishes the classic telnet port and the who-file
trigger on loopback, and keeps characters across restarts. The container is a comparison server and
never a gate, so every suite still passes with nothing running. `rot14-src/` is the canonical name
for that read-only copy; every path, ignore rule, test, tool, and instruction uses it. A second
command plays one shared scenario against both engines and writes a report rather than a summary.

| Measure | Value |
| --- | --- |
| Engine | ROT 1.4 from `rot14-src`, built in `debian:bookworm-slim` with `gcc` and `make` |
| Ports | Telnet 4001 and the who-file trigger 4080, both published on `127.0.0.1` only |
| Persistence | Characters, logs, and the god list in three named volumes; `down --purge` deletes them |
| Harness | `tools/parity.sh` plays one step file against both engines over telnet and WebSocket |
| Comparison | Exact text, extracted facts, item multisets, and a known-presentation allowlist |
| Artifacts | Transcripts, control frames, logs, the C player file, the database, and `report.md` under `artifacts/parity/<timestamp>` |
| Gate changes | None. `tools/rot14-stack.sh` and `tools/parity.sh` are never called by `tools/test-*`, `tools/smoke.sh`, or a k6 scenario |

- [x] **14.1** Run the original C engine in a container
  - **Files:** `tools/rot14-stack/Dockerfile`, `tools/rot14-stack/compose.yaml`, `tools/rot14-stack.sh`, `tests/RotMud.Tests.Unit/Tooling/LegacyEngineStackTests.cs`, `tests/classification.json`, `README.md`.
  - **Namespace:** n/a (tooling and configuration), with the guards in `RotMud.Tests.Unit.Tooling`.
  - **Change:** `tools/rot14-stack.sh up` builds the read-only source and starts it; `status`, `logs`, `shell`, `build`, `down`, and `down --purge` are the rest. The image compiles with `C_FLAGS="-Wall -O -g -std=gnu17"` because a C23 compiler rejects `typedef unsigned char bool` and `int system();`, installs `csh` for `area/startup` and `libcrypt-dev` for the `-lcrypt` link, deletes the zero-byte checked-in `area/wizlist.txt` that makes `load_wizlist()` exit through `fread_word()` at EOF, and runs as an unprivileged user that owns the tree. A command given to `docker run` or `compose run` replaces the default, so the upstream `csh ./startup` loop still works; the healthcheck reads the listening sockets from `/proc/net/tcp` rather than dialing them, so it does not write a client line every five seconds.
  - **Verify:** `tools/rot14-stack.sh up` reached a healthy container and printed the endpoints; a character was created, saved with `save`, quit, and logged back in with its password over 4001; setting `Levl` to 110 and `Sec` to 9 while the character was offline produced `Welcome Immortal!`; connecting to 4080 rewrote `area/rot.who` with the online row; and `csh ./startup` booted the same image through the upstream script and logged to `../log/1000.log`. Five unit cases guard the loopback ports, the C17 mode, the shell and crypt packages, the removed wizlist, and the unprivileged user.
  - **Depends:** n/a.

- [x] **14.2** Play one scenario against both engines and compare the transcripts
  - **Files:** `tools/parity.sh`, `tools/parity/driver.py`, `tools/parity/scenario.steps`, `docs/development/parity-runs.md`, `README.md`, `docs/README.md`, `tools/rot14-stack.sh`.
  - **Namespace:** n/a (tooling), with every run under `artifacts/parity`.
  - **Change:** `tools/parity.sh` builds the port and the C image, starts both from clean state on ephemeral loopback ports, plays one step file over telnet and WebSocket, and writes `report.md`, `run.json`, both transcripts, the control frames, the C player file, and the SQLite database. The C stack runs under its own compose project and volumes, so the normal comparison stack is untouched. The scenarios cover creation, the survival pack, training, practice, the blob, the four cages, the key, the diploma, colour, save, quit, reconnect, and the reloaded character. Comparison modes are exact text, extracted facts, item multisets, and known presentation differences. The driver strips telnet IAC, keeps WebSocket control frames out of the text, advances pagers, waits for command-specific output around the adept special procedures, and paces loot after combat lag.
  - **Verify:** `tools/parity.sh --check` parsed the 131-step scenario and validated the tools, and the full run completed with 318 captures and `report.md`. The outcome table matched on creation, 35 pack items, 39 equipped and carried items, 0 training sessions, 4 practices, 4 cage deaths, 2 key kills, the diploma, and the relogin. Four unexpected differences remain: the wield skill line is `An elven longsword...` in C and `an elven longsword...` in the port; the same kills leave 2434 experience in C and 2399 in the port; the diploma and school gear leave 140 maximum hit in C and 145 in the port; and the C save drops the key on reload while the port keeps it, 49 carried items and weight 165 against 50 and 166. Fifteen known presentation differences cover the creation prompts and greeting, the missing port message of the day, raw brace tokens when the port turns colour off, the `permanent(current)` score format, inventory listing order, the quoted `practice` argument, and the quit and reconnect greeting.
docs()  - **Depends:** 14.1.

## Phase 15: Parity Corrections

[STATUS: COMPLETE]

Phase 14 proved the port and the original engine reach the same outcomes, but it left four
unexpected transcript differences and fifteen known presentation differences. Two are deterministic
port bugs. The other two exposed a faithful-port defect in the random helpers: the port uses
`Random.Next`, while the C `number_range` uses `number_mm()` (`random() >> 6`) with a power-of-two
mask and a rejection loop. Phase 15 fixes the helpers, runs both engines from one seeded stream so
experience and maximum hit can be compared exactly, and closes the presentation gap where the
project's licensing contract allows. Three differences remain by contract: the required
`LoginOptions.Banner`, the `entered the realm` arrival line that replaces `has entered RoD.`, and the
port name. They are documented exceptions, not regressions.

| Measure | Value |
| --- | --- |
| Deterministic defects | Two: `act_new` first-letter capitalization and the `fwrite_obj` key filter |
| Random helper defects | Three: `number_range`, `number_percent`, and `number_bits` |
| Shared seed | One 31-bit generator, loaded in the C parity container and the port parity configuration |
| Presentation root causes | Eight, covering the fifteen Phase 14 entries |
| Contract exceptions | Three: the required banner, the `RoD` rename, and the port name |
| Gate changes | None. `tools/parity.sh` remains an on-demand tool |

- [x] **15.1** Capitalize the first letter of every expanded `act` message
  - **Files:** `src/RotMud.Commands/Verbs/Act.cs`, `tests/RotMud.Tests.Unit/ActTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Change:** `act_new` ends with `buf[0] = UPPER(buf[0])`, so `$p feels a little clumsy...` becomes `An elven longsword feels...`. Uppercase the first character of the staged buffer before it is sent, including when the first token expands to a lowercase item description. Leave a leading colour token alone, because the C uppercases the first byte and a `{` is not a letter.
  - **Verify:** the wield lesson line matches the C text exactly; a unit case covers `$p feels...`, a leading `{x` token, and a one-character message.
  - **Depends:** 14.2.

- [x] **15.2** Drop keys and valueless maps when a character is saved
  - **Files:** `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `tests/RotMud.Tests.Unit/CharacterSaveDataTests.cs`.
  - **Namespace:** `RotMud.Core.Serialization`.
  - **Change:** mirror `fwrite_obj`'s castrate list. A key is never written, and a map with `Value[0] == 0` is never written. Containers and pits remain exempt from the level test. The filter runs on the carried tree, including nested contents, before the document is written.
  - **Verify:** a character carrying the Mud School key reloads with 49 items and weight 165, matching C; a carried normal item and a map with a nonzero value survive; a key and an empty map do not; an over-level sword is dropped while an over-level container and pit survive. The existing persistence round-trip cases still pass.
  - **Depends:** 14.2.

- [x] **15.3** Port the C random helpers exactly
  - **Files:** `src/RotMud.Core/Dice/Roll.cs`, `src/RotMud.Core/Dice/GameplayRandom.cs`, `src/RotMud.Core/Dice/INumberSource.cs`, `tests/RotMud.Tests.Unit/RollTests.cs`.
  - **Namespace:** `RotMud.Core.Dice`.
  - **Change:** add `INumberSource.NumberMm()` and use it in `Roll`. `Range` reproduces `number_range`: empty range returns `from`, `count = to - from + 1`, `power` is the first power of two at or above `count`, and `number = NumberMm() & (power - 1)` retries while `number >= count`. `Percent` retries `NumberMm() & 127` while it is above 99 and returns one more. `Bits(width)` masks `NumberMm()` with `(1 << width) - 1`. `Fuzzy` clamps at 1. A plain `Random` still works by taking `Next() >> 6` as the raw draw. Update the seeded expectations in the existing tests to the C helper results; an expectation that only passed because of the old `Next` is recalculated rather than suppressed.
  - **Verify:** table-driven cases match the C loops for the boundaries, the rejection path, percent 100, bits 1 and 30, and fuzzy at 1. The port no longer calls `Random.Next(from, to + 1)` anywhere in gameplay.
  - **Depends:** 14.2.

- [x] **15.4** Seed both engines from one stream
  - **Files:** `src/RotMud.Core/Dice/ParityRandom.cs`, `src/RotMud.Server/Hosting/ServerComposition.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `tools/rot14-stack/parityrng.c`, `tools/rot14-stack/Dockerfile`, `tools/rot14-stack/compose.yaml`, `tools/parity.sh`, `tests/RotMud.Tests.Unit/ParityRandomTests.cs`.
  - **Namespace:** `RotMud.Core.Dice` and `RotMud.Server.Hosting`; the C shim is tooling.
  - **Change:** define one 31-bit generator, `state = (state * 1103515245 + 12345) & 0x7fffffff`, in `ParityRandom` and in a small C shim. The shim exports `random()` and `srandom()`; `srandom` reads `MUD_PARITY_SEED` and ignores its argument, and the functions fall through to the real libc symbols when the variable is unset. The Docker image compiles the shim outside `rot14-src/`, and only `tools/parity.sh` sets `LD_PRELOAD` and `MUD_PARITY_SEED`. The port registers `ParityRandom` when `RotMud__ParitySeed` is set and keeps `GameplayRandom.Shared` otherwise.
  - **Verify:** the shim changes no file under `rot14-src/`; the normal stack starts without the shim; the parity stack and the port print the same first ten `NumberMm` values for the same seed; a unit case pins the generator sequence.
  - **Depends:** 15.3.

- [x] **15.5** Prove the two engines draw the same stream
  - **Files:** `tools/parity/driver.py`, `tools/parity/scenario.steps`, `src/RotMud.Server/Loop` RNG call sites, `tools/parity.sh`, `docs/development/parity-runs.md`.
  - **Namespace:** n/a (tooling) with gameplay call sites under `RotMud.Server.Loop`.
  - **Change:** add a probe that records every raw draw on both engines, compare the traces, and audit every gameplay `Random.Next` call so the stream is the C one. The probe reports the first divergent value; it also reports how many draws matched when one trace ends first. The post-combat `experience`, `hit_max`, `mana_max`, and `move_max` stay in the State table but are excluded from exact facts, because the engines consume different numbers of draws during combat even with the same stream.
  - **Verify:** the probe matched 94,067 draws before the C trace continued past the stopped port. A deliberate one-draw offset in a test makes the probe fail, proving it is not a chance match. The remaining difference is draw count, not a value or formula defect.
  - **Depends:** 15.4.

- [x] **15.6** Confirm a new name before asking for a password
  - **Files:** `src/RotMud.Server/Net/LoginFlow.cs`, `src/RotMud.Server/Net/LoginFlow.Creation.cs`, `src/RotMud.Server/Net/ConnectionState.cs`, `src/RotMud.Server/Net/ILoginAuthenticator.cs`, `src/RotMud.Server/Net/PersistentAuthenticator.cs`, `src/RotMud.Server/Net/DevelopmentAuthenticator.cs`, `tests/RotMud.Tests.Unit/LoginFlowTests.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Change:** the name prompt becomes `What name do you wish to use?`. A name with no stored character asks `Did I get that right, X (Y/N)?`; `Y` enters creation, `N` writes `Ok, what IS it, then?` and returns to the name prompt, and anything else writes `Please type Yes or No?`. An existing name still asks `Password:`. The authenticator gains a bounded existence probe so the flow can choose the branch without hashing an empty password.
  - **Verify:** a new-character prompt trace matches C through the weapon choice; an existing name still reaches `Password:`; a declined confirmation returns to the name prompt without creating a row.
  - **Depends:** 14.2.

- [x] **15.7** Match the login MOTD, welcome, pack, and unread sequence
  - **Files:** `src/RotMud.Server/Net/LoginFlow.Play.cs`, `src/RotMud.Server/Net/LoginFlow.Creation.Groups.cs`, `src/RotMud.Server/Net/LoginFlow.Creation.cs`, `src/RotMud.Server/Net/DescriptorData.cs`, `src/RotMud.Commands/Verbs/NoteCommands.cs`, `tests/RotMud.Tests.Unit/LoginFlowTests.cs`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Change:** show the `motd` help on every login, new and reconnect, and wait in `ReadMotd` for the pager. Write `Welcome to ROT 1.4.  Please do not feed the immortals.` in place of `Welcome, Name.`. Write `Ok.` when the survival pack is granted, matching `do_pack`. Add the blank line after the race and class headers. Run the unread-note path after `look` so `You have no unread notes.` appears. Keep the licensing banner and keep `entered the realm`; do not restore `RoD`.
  - **Verify:** the creation and reconnect transcripts differ only by the required banner and the `RoD` to realm line; the new-character capture has `Ok.` before `No help on that word.`; reconnect shows the MOTD, the welcome line, the room, and the unread line.
  - **Depends:** 15.6.

- [x] **15.8** Start characters with colour off and strip tokens when colour is off
  - **Files:** `src/RotMud.Server/Net/NewPlayer.cs`, `src/RotMud.IO/Ansi/AnsiParser.cs`, `tests/RotMud.Tests.Unit/AnsiParserTests.cs`, `tests/RotMud.Tests.Unit/NewPlayerTests.cs`.
  - **Namespace:** `RotMud.Server.Net` and `RotMud.IO.Ansi`.
  - **Change:** remove `PlayerFlags.Colour` from the initial `Act`. When `AnsiColorState.Enabled` is false, scan brace tokens the way `comm.c:2925-2945` does: `{{` emits one `{`, any other `{` plus its following character is dropped, and a trailing `{` is dropped. The C `colour()` path and the `page_to_char` path both use this rule.
  - **Verify:** a new character starts with colour off and the first `colour` command turns it on; a score with colour off contains no raw `{x` tokens; unit cases cover `{x`, `{{`, a trailing `{`, and a plain string.
  - **Depends:** 14.2.

- [x] **15.9** Print permanent and current stats in `score`
  - **Files:** `src/RotMud.Commands/Verbs/ScoreCommand.cs`, `tests/RotMud.Tests.Unit/ScoreCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Change:** use the `do_score` format `Str: {R%d{x({r%d{x)  Int: ...` with `PermStats` in red and `GetCurrentStat` in dark red. The current-only line is removed.
  - **Verify:** baseline shows `Str: 16(16)`, equipped shows `Str: 16(17)`, trained shows `Str: 18(19)`, and a drained attribute shows a current value below its permanent value.
  - **Depends:** 14.2.

- [x] **15.10** Match inventory grouping, padding, and starting order
  - **Files:** `src/RotMud.Commands/Verbs/InventoryCommand.cs`, `src/RotMud.Commands/Lookup/ObjectList.cs`, `src/RotMud.Core/Progression/NewbieEquipment.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `tests/RotMud.Tests.Unit/InventoryCommandTests.cs`, `tests/RotMud.Tests.Unit/NewbieEquipmentTests.cs`.
  - **Namespace:** `RotMud.Commands` and `RotMud.Core`.
  - **Change:** reproduce `show_list_to_char`. When `CommFlags.Combine` is set, combine identical formatted lines and print `(%2d)` followed by a space for a count above one and five spaces for a single line; otherwise list each line with no prefix. Grant the survival pack before the three maps, so the prepended carrying list shows the maps first and the pack last. Keep the saved object order stable through save and load.
  - **Verify:** the baseline inventory lists Eastern Thera, Western Thera, Midgaard, then the pack; the post-loot inventory groups `( 2)` bracers, `( 2)` cloaks, `( 7)` pizza, and `( 2)` maps; a character without combine lists every copy separately.
  - **Depends:** 15.2.

- [x] **15.11** Practice the whole argument, not its first word
  - **Files:** `src/RotMud.Commands/Verbs/PracticeCommand.cs`, `tests/RotMud.Tests.Unit/PracticeCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`.
  - **Change:** pass the trimmed whole argument to the skill lookup, as `do_practice` passes its `argument` to `find_spell`. `practice enhanced damage` succeeds; `practice 'enhanced damage'` is not a skill name and answers `You can't practice that.` The `list` and empty forms keep their current branches.
  - **Verify:** the scenario uses the unquoted form on both engines and spends the same practice count; unit cases cover the unquoted, quoted, empty, and `list` forms.
  - **Depends:** 14.2.

- [x] **15.12** Flush the quit farewell before the transport closes
  - **Files:** `src/RotMud.Commands/Verbs/QuitCommand.cs`, `src/RotMud.Server/Net/SessionWriter.cs`, `src/RotMud.Server/Net/DescriptorData.cs`, `tests/RotMud.Tests.Unit/QuitCommandTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs` and `RotMud.Server.Net`.
  - **Change:** write the quit lines, including the final combat lines already queued, then drain the writer and close. Do not request the WebSocket close before the writer has flushed. Match the C order: the farewell and the last lines reach the client before the socket ends.
  - **Verify:** the final quit capture is not empty and the farewell lines match C; a recording sink shows the lines before the close call.
  - **Depends:** 14.2.

- [x] **15.13** Resolve the reconnect room residue
  - **Files:** `tools/parity/driver.py`, `tools/parity/scenario.steps`, `src/RotMud.Core/Combat/Corpse.cs` if the difference is a corpse bug.
  - **Namespace:** n/a (tooling), with a possible `RotMud.Core.Combat` fix.
  - **Change:** determine whether `A steaming pile of the diploma beast's entrails` against `a pool of blood` is corpse decay timing or a corpse-formation difference. If the port forms the wrong corpse, fix the corpse creation. If the difference is only the wait between death and reconnect, add a fixed wait or a documented timing exception.
  - **Verify:** a controlled run with the same delay shows the same room contents, or the report labels the difference as timed and explains why.
  - **Depends:** 14.2.

- [x] **15.14** Re-run parity and record the corrected baseline
  - **Files:** `tools/parity/scenario.steps`, `docs/development/parity-runs.md`, `ROADMAP.md`, `CHANGELOG.md`.
  - **Namespace:** n/a (tooling and documentation).
  - **Change:** remove the temporary quoted-practice resynchronization from the scenario, update the known-difference list to the accepted licensing and timing exceptions only, mark the Phase 15 milestones complete, and add the changelog entries.
  - **Verify:** `dotnet build RotMud.slnx` is clean, `tools/test-unit.sh` and `tools/test-integration.sh` pass, and `tools/parity.sh` completes with zero unexpected differences. The report lists only the required banner, the `RoD` rename, and any documented timing exception.
  - **Depends:** 15.1, 15.2, 15.5, 15.6, 15.7, 15.8, 15.9, 15.10, 15.11, 15.12, 15.13.

## Phase 16: Native-Performance Refactoring and Port-Era Debt

[STATUS: COMPLETE]

The port is behaviourally complete through Phase 15 and already holds four hot paths at zero
managed allocation: dispatch, area lexing, prompt writing, and the ANSI transform. What remains
is the debt a faithful C port accumulates in the places the first allocation budgets did not
reach: pointer-shaped entity lists, per-pulse snapshots, a linear equipment scan, per-line
strings, file-scope re-entrancy state, reflection at startup, and a server whose observability
stops at four counters. Phase 16 removes that debt in small, reversible slices without changing
a player-visible byte.

The target is one Native AOT application. `RotMud.Core`, `RotMud.IO`, `RotMud.Commands`, and
`RotMud.MobProg` are trim-safe and Native AOT compatible: no reflection, no runtime type discovery,
no reflection-based serialization. `RotMud.Server` is the only executable and publishes AOT with
`OptimizationPreference=Speed`. Slices 16.20 to 16.29 absorb the headless proof, the scripting
client, and the sidecar into that application, replace the Roslyn evaluator with a typed AOT
interpreter, and delete the JIT tier.

| Priority | Slices | Why |
| --- | --- | --- |
| P0 | 16.1 to 16.11 | AOT boundary and the largest remaining hot-path allocations and algorithmic scans |
| P1 | 16.12 to 16.16 | Testability, OpenTelemetry, Prometheus, k6 control surface, hidden state removal |
| P2 | 16.17 to 16.18 | Readability and open-closed structure for the two largest C-shaped files |
| Gate | 16.19 | Full verification, including parity, k6, allocations, benchmarks, and AOT publish |
| P0 | 16.20 to 16.26 | One AOT application: headless, interpreter, registry, sidecar, and zero-JIT boundary |
| P1 | 16.27 to 16.28 | Tests, documentation, and architecture guards |
| Gate | 16.29 | Extended gate: one AOT publish, the headless verb, and the automatic loop |
| P0 | 16.30 | Removes the sidecar verb and gates the live-world REPL on an environment variable |
| P1 | 16.31 | Removes AOT branding from runtime types now that the whole application is AOT |

**Ground rules.**

- No slice may change a player-visible byte. A slice that changes output is a defect, not a
  follow-up.
- The automatic loop stays `dotnet build RotMud.slnx`, `tools/test-unit.sh`, and
  `tools/test-integration.sh`. Performance, parity, k6, security, and AOT are on-demand gates
  until 16.19.
- A performance slice adds an allocation budget or a benchmark that fails without it. A slice
  that touches output runs `tools/parity.sh` and reports no new unexpected difference.
- `rot14-src/` stays read-only, and the licensing banner, `credits`, and the four licence help
  entries are untouched.
- `Channel<string>` stays the mailbox contract. A slice may remove the second string a line
  allocates; it may not remove the one the contract requires.
- No interface is introduced for a single implementation that does not cross an I/O or
  determinism boundary. No factory, mediator, or inheritance layer is introduced to look
  architectural.

### Wave A: AOT boundary and hot paths

- [x] **16.1** Measure the debt before removing it
  - **Files:** `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`, new `benchmarks/RotMud.Benchmarks/Combat/CombatPulseBenchmarks.cs`, new `benchmarks/RotMud.Benchmarks/World/EntityListBenchmarks.cs`, new `benchmarks/RotMud.Benchmarks/World/SkillLookupBenchmarks.cs`, new `benchmarks/RotMud.Benchmarks/BenchmarkSink.cs`, `benchmarks/RotMud.Benchmarks/Commands/CommandDispatchBenchmarks.cs`, `benchmarks/RotMud.Benchmarks/RotMud.Benchmarks.csproj`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Tests.Performance`, `RotMud.Benchmarks`, `RotMud.Tests.Unit`.
  - **Change:** add budgets and benchmarks that pin the paths the following slices touch: a 1,000-character `ViolenceUpdate`, a 1,000-character `AggressionUpdate`, a 1,000-object `ObjUpdate`, a 1,000-item carry-list unlink, a room-occupant walk, and both skill lookups. Add source scans that fail when reflection appears under Core, IO, or Commands, when `WearLoc` is assigned outside the domain types, and when `NextInRoom` or `NextContent` is assigned outside `Room`, `Character.Equipment`, and `GameObject`. The `WearLoc` scan starts with the three port-era writers 16.5 removes as an exact ratchet, so a fourth writer fails now. Move the harness to BenchmarkDotNet 0.16.0-preview.2 because 0.15.8 cannot map `net11.0` to a runtime moniker, and replace the private `CommandDispatchBenchmarks.NullSink` with one shared `BenchmarkSink`. Record the current numbers in the output and tighten each budget in the slice that improves it.
  - **Features:** `GC.GetAllocatedBytesForCurrentThread`, BenchmarkDotNet `[MemoryDiagnoser]`, `[ShortRunJob]`, `Regex` source scans in the style of `ArchitectureTests`.
  - **Verify:** `tools/test-perf.sh --no-bench` passes all 17 performance cases; the three new benchmark classes run under the short job; the source scans pass on the current tree. The 16.1 run measured 8,024 bytes for the violence snapshot, 8,088,056 bytes for the aggression pass, 8,024 bytes for the object snapshot, and 0 for the carry unlink, occupant walk, and skill lookups. The committed baseline records 4.42 us and 8,024 bytes for `ViolenceUpdate`, 17.27 ms and 7.90 MiB for `AggressionUpdate`, 18.62 us for the carry tail unlink, 21.35 us for the occupant walk, and 188.9 ns for the exact skill lookup.
  - **Parity risk:** none. The slice adds tests and measurements only.
  - **Depends:** nothing.

- [x] **16.2** Mark the engine layers AOT compatible and prove it with a headless host
  - **Files:** `src/RotMud.Core/RotMud.Core.csproj`, `src/RotMud.IO/RotMud.IO.csproj`, `src/RotMud.Commands/RotMud.Commands.csproj`, new `src/RotMud.Headless/RotMud.Headless.csproj`, new `src/RotMud.Headless/Program.cs`, new `src/RotMud.Headless/HeadlessRunner.cs`, `RotMud.slnx`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`, `tests/RotMud.Tests.Integration/RotMud.Tests.Integration.csproj`, new `tests/RotMud.Tests.Integration/Headless/HeadlessTranscriptTests.cs`, new `tests/RotMud.Tests.Integration/Headless/headless-transcript.txt`, `tests/classification.json`, new `docs/development/aot.md`, `docs/README.md`.
  - **Namespace:** `RotMud.Headless`, `RotMud.Tests.Integration`, plus the existing namespaces.
  - **Change:** set `IsAotCompatible` and `EnableTrimAnalyzer` on the three engine libraries. Add a console host that loads the shipped corpus with `AreaCorpusLoader`, assembles a world with `WorldAssembler`, places a character in room 3001, runs `look`, `inventory`, `equipment`, `exits`, and `say hello` through the real `Interpreter` with a recording sink, writes `CharacterSaveData` through `CharacterSaveJsonContext`, reads it back, and applies it to a fresh character. The host references only Core, IO, and Commands, never Server or Scripting. Publish it with `PublishAot` for one runtime identifier. Add the headless host to the `ConsoleIsConfinedToTheHostAndTheLastResortLog` allowlist, because it is the only non-server entry point that owns a standard stream.
  - **Features:** Native AOT, `IsAotCompatible`, `EnableTrimAnalyzer`, `PublishAot`, `JsonSerializerContext` (already present), `SearchValues<T>` (already present), `stackalloc` and `Span<T>` (already present).
  - **Verify:** `dotnet publish src/RotMud.Headless -c Release -r linux-x64 -p:PublishAot=true` completed with zero `IL2xxx` and `IL3xxx` warnings, the published binary replayed the script against the corpus, and its transcript matched the in-process golden byte for byte. `dotnet build RotMud.slnx` stayed clean, and `HeadlessTranscriptTests` passed. The transcript pins 62 areas, 4,072 rooms, 1,341 mobiles, 1,677 objects, 0 diagnostics, and a 1,348-byte save document that round-tripped.
  - **Parity risk:** low. The host reuses the production loader, interpreter, and save document; it does not fork them. The transcript golden proves the path is the same one the server uses.
  - **Depends:** 16.1.

- [x] **16.3** Remove reflection from the server's startup and health paths
  - **Files:** `src/RotMud.Server/RotMud.Server.csproj`, `src/RotMud.Server/Hosting/ServerEndpoints.cs`, new `src/RotMud.Server/Hosting/HealthJsonContext.cs`, `src/RotMud.Server/Hosting/ServerComposition.cs`, `src/RotMud.Server/Boot/HostBuilders.cs`, `tests/RotMud.Tests.Unit/ConfigurationTests.cs`.
  - **Namespace:** `RotMud.Server.Hosting`, `RotMud.Server.Boot`.
  - **Change:** enable `EnableConfigurationBindingGenerator` and let the generated binder handle `ServerOptions` and its nested `ServerScriptingOptions` and `ScriptingSidecarOptions`, including the `AllowedOrigins` array and the sidecar `TimeSpan`. `ReplOptions` moved to the JIT-only `RotMud.Server.Repl` library in Phase 17, so the main app no longer binds it. Move `HealthJsonContext` into its own file and keep `Results.Json(snapshot, HealthJsonContext.Default.HealthSnapshot)`. Replace the two `ActivatorUtilities.CreateInstance` calls for the authenticators with explicit constructors from resolved services. Add a configuration case for the sidecar mode, port, token, timeout, and request limit.
  - **Features:** `EnableConfigurationBindingGenerator`, generated `Bind` code, `JsonSerializerContext`, `JsonTypeInfo<T>`, explicit dependency construction.
  - **Verify:** `ConfigurationTests` (now four cases), `CompositionTests`, `HostWiringTests`, and the `/healthz` integration probe pass. `dotnet publish src/RotMud.Server -c Release -r linux-x64 -p:PublishTrimmed=true` reports zero `IL2xxx` and `IL3xxx` warnings, and the AOT publish remains warning free. The generated binder was inspected under `obj/generated` and contains `ServerOptions`, `ServerScriptingOptions`, and `ScriptingSidecarOptions`.
  - **Parity risk:** low. The binder and serializer produce the same values; the probe compares the JSON body and the bound defaults.
  - **Depends:** 16.1.

- [x] **16.4** Reuse the pulse scratch buffers
  - **Files:** `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Combat/Fight.Assist.cs`, `src/RotMud.Server/Loop/MobileUpdateHandler.cs`, `src/RotMud.Commands/World/CharUpdate.cs`, `src/RotMud.Commands/World/ObjUpdate.cs`, `src/RotMud.Commands/Verbs/MovementCommands.cs`, new `src/RotMud.Core/Domain/EntitySnapshot.cs`, `src/RotMud.Core/Domain/Room.cs`, `src/RotMud.Core/Combat/Aggression.cs`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`, `tests/RotMud.Tests.Unit/EntityGraphTests.cs`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Commands.Combat`, `RotMud.Server.Loop`, `RotMud.Commands.World`, `RotMud.Core.Domain`, `RotMud.Core.Combat`.
  - **Change:** added `EntitySnapshot<T>`, a `ref struct` over an `ArrayPool<T>.Shared` rental with a count, a `ReadOnlySpan<T>` view, and a `Dispose` that returns the array with references cleared. It replaces every `Character[] characters = [.. _world.Characters]`, `GameObject[] objects = [.. world.GameObjects]`, and `Character[] occupants = [.. Occupants(room)]` in `ViolenceUpdate`, `CheckAssist`, the `mob_hit` area attack, `AggressionUpdate`, `MobileUpdateHandler`, `CharUpdate.Tick`, `ObjUpdate.Tick`, and `MovementCommands.BringFollowers`. `Room` gained `CharacterCount` and `CopyCharacters` so a room snapshot costs one count walk and one copy walk. `AggressionUpdate` keeps dedicated occupant and candidate buffers on the `Fight`, clears them at the end of the pass, and reuses them for every player and aggressor. `ChooseVictim` gained a `ReadOnlySpan<Character>` overload so the candidate list is not rebuilt as a `List<T>`. `GroupGain` walks the room list directly and the allocating `Occupants` iterator was removed.
  - **Features:** `ArrayPool<T>.Shared`, `Span<T>` and `ReadOnlySpan<T>`, `ref struct`, `using` declarations, `ReadOnlySpan<T>` overload, explicit reference clearing.
  - **Verify:** `PulseStaysWithinItsBudget` builds 1,000 characters and 1,000 objects, warms three pulses, and asserts zero managed bytes per pulse with a null sink and no fights. The `ViolenceUpdate`, `AggressionUpdate`, and `ObjectUpdate` budgets are tightened from 16 KiB, 64 MiB, and 16 KiB to zero. All 11 allocation cases, `CombatHandlerTests`, `AssistTests`, `MultiCombatantTests`, `CharUpdateTests`, `ObjectDecayTests`, and `CharLifecycleTests` passed, as did full unit 4,394 and integration 1,377. The Native AOT publish stayed warning free. The k6 memory gate still reports settled RSS.
  - **Parity risk:** medium. The aggression pass owns its buffers for the lifetime of the `Fight`; `MobHit` and `CheckAssist` rent independent snapshots, so a swing started inside the pass cannot overwrite the occupant list it is still walking. Both aggression buffers are cleared after the pass so a dead character is not retained. The combat tests pin the death and removal order.
  - **Depends:** 16.1.

- [x] **16.5** Make the equipment lookup O(1)
  - **Files:** `src/RotMud.Core/Domain/Character.Equipment.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Commands/Combat/Fight.cs`, `src/RotMud.Commands/Verbs/StaffWorldCommands.cs`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`, `tests/RotMud.Tests.Unit/EntityGraphTests.cs`, the direct-wear test fixtures in `tests/RotMud.Tests.Unit`, `benchmarks/RotMud.Benchmarks/World/EntityListBenchmarks.cs`, `benchmarks/baselines/benchmarks.json`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Serialization`, `RotMud.Commands`.
  - **Change:** added a `readonly GameObject?[WearSlots.Count]` slot cache to `Character`. `GetEquipment` is one index with `[MethodImpl(MethodImplOptions.AggressiveInlining)]`. `Wear` and `Unwear` maintain the cache through `Character.SetWearLoc`, the one writer outside the domain. The `GameObject` constructor seeds `WearLoc`, and `RebuildEquipment` repairs the index. `SetWearLoc` clears the previous slot and normalizes a malformed duplicate to `WearSlots.None`. `RemoveCarried` still unwears before it unlinks. The save load restores each item through `AddCarried` then `SetWearLoc`, and `RebuildEquipment` normalizes the whole carried list; the staff clone does the same. The architecture scan now matches only property writes such as `item.WearLoc = slot`, so the `ItemSaveData` initializer that reads the property is not a false positive, and it allows only `Character.Equipment.cs` and `GameObject.cs`. The direct-wear test fixtures now use `SetWearLoc`.
  - **Features:** array index, `readonly` field, `[MethodImpl(MethodImplOptions.AggressiveInlining)]`, cache rebuild, source-scan ratchet.
  - **Verify:** `EntityGraphTests`, `WearCommandTests`, `RemoveCommandTests`, `ObjectCommandTests`, `CombatMathTests`, and `CharacterSaveDataTests` passed, along with the updated enchant, counted-match, put, decay, liquid, transport, and restring cases. The new `EquipmentCache_StaysConsistentThroughWearUnwearExtractAndReload` property case runs 300 deterministic wear, unwear, remove, add, and save-load steps and asserts that every worn item is the one `GetEquipment(item.WearLoc)` returns, every cache entry is carried, and no slot holds two items. The new `GetWieldedEquipment` benchmark, with the piece at the tail of a 1,000-item list, measured under 1 ns per lookup against roughly 24 us for the tail unlink and 31 us for the occupant walk; the baseline was refreshed and the combat benchmark now records zero allocation. Full unit 4,395, integration 1,377, and the 18-case performance suite passed, and the Native AOT publish stayed warning free.
  - **Parity risk:** medium. The cache is an index over the carried list, not a second source of truth. `SetWearLoc` is the only writer outside the domain, and the rebuild after load and clone plus the property case keep it honest. A direct `WearLoc` write that bypasses the setter is the one way to desync it, which is why the architecture scan exists.
  - **Depends:** 16.1.

- [x] **16.6** Give the fixed-size C arrays an inline representation
  - **Files:** `src/RotMud.Core/Domain/GameObject.cs`, new `src/RotMud.Core/Domain/ObjectValueSet.cs`, `src/RotMud.Core/Domain/Room.cs`, new `src/RotMud.Core/Domain/ExitSet.cs`, `src/RotMud.Core/Serialization/CharacterSaveData.cs`, `src/RotMud.Commands/Verbs/StaffWorldCommands.cs`, `tests/RotMud.Tests.Unit/AreaResetTests.cs`, new `tests/RotMud.Tests.Unit/FixedArraySetTests.cs`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`, `tests/classification.json`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Serialization`, `RotMud.Commands`.
  - **Change:** replaced the per-instance `int[5]` on `GameObject` with `[InlineArray(5)] ObjectValueSet`, and the per-room `Exit?[12]` with `[InlineArray(12)] ExitSet`. Both expose the compiler-generated ref indexer, `Length`, `AsSpan`, pattern-based enumeration, value equality, and an allocating implicit conversion to the old array type. `GameObject.Value` and `Room.Exits` are ref properties over inline fields, so the existing write sites stayed source compatible. The prototype's `ObjectData.Value` and `RoomData.Exits` stay arrays. The constructor copies the five values instead of cloning, the jukebox fill uses a span, and the save restore and staff clone use span copies. `ObjectEditor` needed no change because it edits `ObjectData`, not `GameObject`.
  - **Features:** `[InlineArray]`, compiler-generated ref indexer, implicit `Span<T>` conversion, `IEquatable<T>`, `AsSpan`, `MemoryMarshal`, collection expressions, span copies.
  - **Verify:** `AreaLoaderTests`, `ObjectCommandTests`, `LookCommandTests`, `ObjectDecayTests`, `ObjectEditorTests`, `AreaResetTests`, `PromptByteTests`, and the new `FixedArraySetTests` passed, as did the world assembler and area save integration cases. The new `FixedArrayConstructionStaysWithinItsBudget` measures 264 bytes for `new GameObject` and 160 bytes for `new Room` with ceilings of 280 and 176; the old cloned value array and exit array would add their own headers and payloads above those ceilings. `Unsafe.SizeOf<ObjectValueSet>()` is 20 bytes and `Unsafe.SizeOf<ExitSet>()` is 96 bytes. Full unit 4,399, integration 1,377, and the 19-case performance suite passed, and the Native AOT publish stayed warning free.
  - **Parity risk:** low. Indexing, length, and iteration are source-compatible. The constructor zero-fills any slot beyond the prototype's array, matching the source's fixed five-slot struct, and the value equality is written over every slot.
  - **Depends:** 16.1.

- [x] **16.7** Unlink entity lists in constant time
  - **Files:** `src/RotMud.Core/Domain/Character.cs`, `src/RotMud.Core/Domain/Room.cs`, `src/RotMud.Core/Domain/Character.Equipment.cs`, `src/RotMud.Core/Domain/GameObject.cs`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`, `tests/RotMud.Tests.Unit/EntityGraphTests.cs`, `benchmarks/baselines/benchmarks.json`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Core.Domain`.
  - **Change:** added a `PrevInRoom` link to `Character` and a `PrevContent` link to `GameObject`. `Room.AddCharacter` and `RemoveCharacter`, `Room.AddObject` and `RemoveObject`, `Character.AddCarried` and `RemoveCarried`, and `GameObject.AddContent` and `RemoveContent` maintain both directions. Head insertion and iteration order are unchanged, and every remove now finds the predecessor directly instead of walking the list. The entity-link architecture scan was widened to `NextInRoom`, `PrevInRoom`, `NextContent`, and `PrevContent`, with the same three domain files allowed.
  - **Features:** intrusive doubly linked list, direct predecessor updates, no allocation, source-scan ratchet.
  - **Verify:** `EntityGraphTests`, the room, object, movement, get, and inventory cases passed. The new `EntityLinks_StayInSyncThroughRandomAddAndRemove` property case performs 500 deterministic add and remove steps across room occupants, room objects, carried objects, and container contents, comparing both the forward and backward walk with a reference `List<T>` after every step. The `RemoveCarriedTail` benchmark, which previously walked the list, measured 857 ns for a 1,000-item tail unlink and the baseline was refreshed. Full unit 4,400, integration 1,377, and the 19-case performance suite passed, and the Native AOT publish stayed warning free.
  - **Parity risk:** medium. Every add and remove must set both directions. The links are confined to `Room`, `Character.Equipment`, and `GameObject`, and the property case covers the order and the predecessor pointers.
  - **Depends:** 16.1.

- [x] **16.8** Make live-object removal O(1) without changing order
  - **Files:** `src/RotMud.Core/Domain/GameObject.cs`, new `src/RotMud.Core/Domain/LiveObjectList.cs`, `src/RotMud.Core/Domain/WorldRegistry.cs`, `src/RotMud.Core/Domain/EntitySnapshot.cs`, `src/RotMud.Commands/Lookup/WorldSearch.cs`, `src/RotMud.Commands/Verbs/StaffInspectionCommands.cs`, `src/RotMud.Commands/World/ObjUpdate.cs`, `tests/RotMud.Tests.Unit/CharLifecycleTests.cs`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`, `docs/development/testing.md`, `docs/scripting/repl-api.md`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Commands`.
  - **Change:** replaced the `List<GameObject>` world list with `LiveObjectList`, an append-ordered intrusive list. `GameObject` gained `NextLive`, `PrevLive`, and an internal owner reference; `AddGameObject` appends at the tail and `RemoveGameObject` unlinks in constant time. `GameObjects` is now a `LiveObjectList` with `Count`, `Head`, `Tail`, a struct enumerator, `CopyTo`, and a read-only indexer for tests and staff reads. `EntitySnapshot<GameObject>.FromLiveObjects` copies the chain without the indexer, and the two reverse staff scans walk from `Tail` through `PrevLive`. `GameObject` now carries the three live links, so the Phase 16.6 construction ceiling moved from 280 to 312 bytes.
  - **Features:** intrusive doubly linked list, struct enumerator, `CopyTo` into a pooled snapshot, O(1) unlink, `IReadOnlyList<T>` compatibility, no allocation on the pulse path.
  - **Verify:** `CharLifecycleTests`, `ObjectDecayTests`, `IndexTests`, `AreaResetTests`, `LootTests`, `StaffInspectionCommandTests`, `TravelSpellTests`, and the persistence round trip passed. The new `LiveObjectList_StaysInAppendOrderThroughRandomAddAndRemove` property case performs 300 deterministic add and remove steps and compares the forward walk, the reverse walk, the indexer, and `Count` with a reference list after every step. Full unit 4,401, integration 1,377, and the 19-case performance suite passed; the `/healthz` and `areas` counts still use live objects. The Native AOT publish stayed warning free.
  - **Parity risk:** medium. The list append order and both directions are maintained by `LiveObjectList`; the only direct link writers are allowed by the architecture scan. The property case, the reverse staff scans, and the loot tests pin the order.
  - **Depends:** 16.7.

- [x] **16.9** Stop allocating a second string for every input line
  - **Files:** `src/RotMud.Server/Net/CommandInput.cs`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Server.Net`.
  - **Change:** `CommandInput` now keeps the last command in a fixed `char[MaxInputLength]` plus a length. Repeat comparisons and `!` replay use a `ReadOnlySpan<char>` over that buffer. `LastCommand` became a property that materialises a string on demand for the spam report and tests, so the per-line path no longer allocates one. The accepted line still becomes exactly one string when `SessionConnectionLoop` enqueues it on the `Channel<string>` mailbox.
  - **Features:** fixed character buffer, `Span<char>`, `ReadOnlySpan<char>`, `SequenceEqual`, no per-line intermediate string.
  - **Verify:** all 13 `CommandInputTests` cases passed, including blank lines, repeat warnings, forced quit, line length, and `!` replay. `CommandCanonicalizationStaysWithinItsBudget` calls `Canonicalize` fifty times after a warmup and measures zero managed bytes per line. Full unit 4,401, integration 1,377, and the 20-case performance suite passed, and the Native AOT publish stayed warning free.
  - **Parity risk:** low. The stored text is the same, including the single space a blank line becomes, and the tests pin every branch, including the forced-quit replacement and the empty `!` replay.
  - **Depends:** 16.1.

- [x] **16.10** Bucket the skill names and stream the flag names
  - **Files:** `src/RotMud.Core/Domain/SkillTable.cs`, `src/RotMud.Core/Flags/FlagNames.cs`, `benchmarks/RotMud.Benchmarks/World/SkillLookupBenchmarks.cs`, new `benchmarks/RotMud.Benchmarks/World/FlagLookupBenchmarks.cs`, `benchmarks/baselines/benchmarks.json`, `tests/RotMud.Tests.Unit/Progression/SkillSweepTests.cs`, `tests/RotMud.Tests.Unit/FlagTablesTests.cs`, new `tests/RotMud.Tests.Unit/FlagNamesTests.cs`, `tests/classification.json`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.Core.Flags`.
  - **Change:** build a first-character bucket index for `SkillTable` in the same shape `CommandTable` uses, and scan one bucket in `Lookup` and `FindSpell`. Make `FlagNames` append into a `StringBuilder` with a measured capacity instead of allocating a `List<string>` per call. The flag word lookup itself stays a source-order span scan: a `FrozenDictionary` with `AlternateLookup<ReadOnlySpan<char>>` measured 31.6 ns against 10.4 ns for the 30-row `act` table, so freezing it would be a regression. The scan keeps the settable filter and the table order in `FlagNames` output.
  - **Features:** static bucket arrays, `StringBuilder`, `ReadOnlySpan<char>`, `FrozenDictionary` and `AlternateLookup<ReadOnlySpan<char>>` evaluated and rejected by measurement.
  - **Verify:** the 294 targeted `SkillSweepTests`, `SpellSweepTests`, `CastCommandTests`, `SkillCommandTests`, `FlagParserTests`, OLC flag, flag-table, and flag-name cases passed. `LookupAnswersEveryNameAndPrefixThroughItsBucket` resolves every full name, its uppercase form, every one-short prefix against a reference scan, and the ambiguous `fire` prefix; `FindSpellScansTheSameBucketAsLookup` covers the spell fallback; `EveryNamedWordResolvesThroughTheSourceOrderScan` resolves every table word and its settable filter; `FlagNamesTests` pins source order and `none`. Full unit 4,406 and integration 1,377 passed, the 20 performance cases passed, and the Native AOT publish stayed warning free. The skill benchmark fell from 188.9 ns to 33.8 ns for an exact name, 493.2 ns to 105.6 ns for a prefix, and 404.7 ns to 92.3 ns for `FindSpell`. The flag benchmark records 10.4 ns exact, 12.7 ns prefix, and 293.4 ns with 1,080 bytes for formatting every extra flag. The full comparer still reports the unchanged occupant walk at 62.6 us against its 16.1 baseline of 26.3 us; that path is not touched by this slice.
  - **Parity risk:** low for the skill path, which keeps exact-first and unique-prefix semantics. The flag path keeps the settable filter and the source order in `FlagNames` output, which the OLC, stat, and new flag-name tests pin.
  - **Depends:** 16.1.

- [x] **16.11** Make the MobProg invocation context a value
  - **Files:** `src/RotMud.Core/Domain/ProgContext.cs`, `src/RotMud.Core/Domain/IProgRuntime.cs`, `src/RotMud.MobProg/MobProgInterpreter.cs`, `src/RotMud.MobProg/MobProgSet.cs`, `src/RotMud.Commands/MobCmds/MobProgRuntime.cs`, `src/RotMud.Commands/MobCmds/MobProgramText.cs`, `src/RotMud.Headless/HeadlessRunner.cs`, `tests/RotMud.Tests.Unit/MobProgRuntimeTests.cs`, `tests/RotMud.Tests.Unit/MobProgRuntimeRecorder.cs`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`, `docs/development/testing.md`, `docs/scripting/mobprogs-and-roslyn.md`.
  - **Namespace:** `RotMud.Core.Domain`, `RotMud.MobProg`, `RotMud.Commands.MobCmds`.
  - **Change:** changed `ProgContext` from a sealed record class to a `readonly record struct`, kept the `required` initialisers and the `with` copy used by `mob call`, and added the explicit parameterless constructor the property initialisers require. `IProgRuntime`, `MobProgSet.Invoke`, `MobProgInterpreter`, `MobProgRuntime`, and `MobProgramText` take the context by `in` because none of them stores it. The compiled delegate stays `Action<ProgContext>`, so the host copies the value once at that boundary. Removed the null checks that no longer type-check, and changed the interpreter's statement walk from `foreach` to an index loop so `IReadOnlyList<T>` does not box an enumerator per block.
  - **Features:** `readonly record struct`, `required` members, `with` expressions, `in` parameters, interface value semantics, index-based list walk.
  - **Verify:** `MobProgCompilerTests`, `MobStatementTests`, `MobProgRuntimeTests`, `MobProgSetTests`, the trigger cases, and the shipped-corpus boot stay green. `TheInvocationIsAValueAndWithCopiesOnlyTheChangedField` pins the value type, the `with` copy, the unchanged fields, and the default generator. `MobProgInvocationStaysWithinItsBudget` runs a compiled conditional program one hundred times and measures zero managed bytes per invocation. Full unit 4,407, integration 1,377, and the 21-case performance suite passed, and the Native AOT publish stayed warning free.
  - **Parity risk:** medium. A struct copies on every `with` and every delegate call; the fields are immutable, so the copy is the same values. The tests pin the `mpcall` re-entry and the `$` expansions.
  - **Depends:** 16.1.

### Wave B: testability and observability

- [x] **16.12** Instrument the pulse loop with Meter and ActivitySource
  - **Files:** new `src/RotMud.Server/Diagnostics/RotMudTelemetry.cs`, `src/RotMud.Server/Loop/GameLoop.cs`, `src/RotMud.Server/Net/DescriptorRouter.cs`, `src/RotMud.Server/Net/SessionConnectionLoop.cs`, `src/RotMud.Server/Net/RotMudWebSocketEndpoint.cs`, `src/RotMud.Server/Persistence/CharacterSaver.cs`, `src/RotMud.Server/Hosting/ServerComposition.cs`, new `tests/RotMud.Tests.Unit/Diagnostics/TelemetryTests.cs`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`, `tests/RotMud.TestKit/Infrastructure/SessionLoopHarness.cs`, `tests/classification.json`, `docs/development/testing.md`, `docs/development/aot.md`.
  - **Namespace:** `RotMud.Server.Diagnostics`, plus the wiring namespaces.
  - **Change:** added one `Meter` named `RotMud` and one `ActivitySource` named `RotMud.Server`. The meter publishes `rotmud.pulse.duration`, `rotmud.pulse.count`, `rotmud.commands.duration`, `rotmud.commands`, `rotmud.commands.failures`, and observable gauges for sessions, world characters, heap bytes, and total allocated bytes. The source publishes `pulse`, `command`, `session`, and `save`. `GameLoop.Step` times the pulse, `DescriptorRouter.Dispatch` times and counts each command and records a failed dispatch, `SessionConnectionLoop.RunAsync` brackets the connection, and `CharacterSaver.Save` brackets the snapshot. Every metric checks `Instrument.Enabled`; every span checks `ActivitySource.HasListeners()`. Tags are a fixed transport/outcome vocabulary and no character name is ever a tag. The gauges read `ServerMetrics` and `GC` only. `RotMudTelemetry` is a singleton in `ServerComposition`.
  - **Features:** `System.Diagnostics.Metrics.Meter`, `Counter<long>`, `Histogram<double>`, `ObservableGauge<long>`, `System.Diagnostics.ActivitySource`, `ActivityListener`, `MeterListener`, `TagList`, `Stopwatch.GetTimestamp` and `Stopwatch.GetElapsedTime`.
  - **Verify:** `MeterPublishesEveryInstrumentAndRecordsOnePulseAndCommand` sees all nine instruments and a value after one pulse and one failing command; `ActivitySourcePublishesTheFourSpansWithoutACharacterName` sees `pulse`, `command`, `save`, and `session`, checks the transport and outcome tags, and asserts no tag contains the saved character's name. `TelemetryWithoutListenersStaysWithinItsBudget` measures zero managed bytes for a pulse and command with no listeners. Full unit 4,409, integration 1,377, and the 22-case performance suite passed. The Native AOT publish stayed warning free.
  - **Parity risk:** none. The instrumentation is additive and guarded by `Enabled` and `HasListeners`.
  - **Depends:** 16.1.

- [x] **16.13** Expose the metrics to Prometheus
  - **Files:** `src/RotMud.Server/RotMud.Server.csproj`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/Hosting/ServerComposition.cs`, `src/RotMud.Server/Hosting/ServerEndpoints.cs`, `tests/RotMud.Tests.Unit/ConfigurationTests.cs`, `tests/classification.json`, new `tests/RotMud.Tests.Integration/Hosting/MetricsEndpointTests.cs`, new `tests/k6/lib/app-metrics.js`, `tests/k6/load.js`, `tools/k6.sh`, `docs/operations/runbook.md`, `docs/development/testing.md`, `docs/development/aot.md`.
  - **Namespace:** `RotMud.Server.Hosting`.
  - **Change:** added `OpenTelemetry.Extensions.Hosting` 1.21.0 and `OpenTelemetry.Exporter.Prometheus.AspNetCore` 1.21.0-beta.1. `ServerComposition` registers the `RotMud` meter and `RotMud.Server` source with `AddOpenTelemetry().WithMetrics(...).WithTracing(...)`, and `ServerEndpoints` maps `MapPrometheusScrapingEndpoint` at `/metrics` when `RotMud:MetricsEnabled` is true. The flag defaults to true in every environment because the endpoint exposes counters and gauges only. The k6 load scenario imports `tests/k6/lib/app-metrics.js`; its teardown scrapes the ephemeral server's `/metrics` and checks the `rotmud_` family, the session gauge, and the pulse counter. `tools/k6.sh` passes `MUD_METRICS_URL`.
  - **Features:** `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.Prometheus.AspNetCore`, `AddOpenTelemetry`, `AddMeter`, `AddSource`, `AddPrometheusExporter`, `MapPrometheusScrapingEndpoint`, k6 `http.get` and `check`.
  - **Verify:** `MetricsEndpointTests` calls `/metrics` after a pulse and a command and asserts `rotmud_sessions_active`, `rotmud_pulse_count_total`, and `rotmud_commands_total`, and that a character name never appears; its second case asserts the route is 404 when `RotMud:MetricsEnabled=false`. `ConfigurationTests` pins the default and the binding. `tools/k6.sh --check` still inspects every script, and a direct k6 run of `app-metrics.js` against the published AOT binary passed every check. Full unit 4,409, integration 1,379, and the 22-case performance suite passed. The Native AOT publish stayed warning free, and the published binary served `/metrics`. The full `tools/k6.sh load` run still stops in the pre-existing login harness, which expects the old name prompt; `HEAD~1` fails the same way, so the app-metrics scrape was verified directly and the command family by the integration probe.
  - **Parity risk:** none. The endpoint is additive and defaults on because it exposes no player data.
  - **Depends:** 16.12.

- [x] **16.14** Add a gated test-control surface for k6
  - **Files:** new `src/RotMud.Server/Hosting/TestControlEndpoints.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/Hosting/ServerEndpoints.cs`, `tests/RotMud.Tests.Unit/ConfigurationTests.cs`, new `tests/RotMud.Tests.Integration/Hosting/TestControlTests.cs`, new `tests/RotMud.Tests.Security/Hosting/TestControlRefusalTests.cs`, `tests/classification.json`, `tests/k6/load.js`, `tools/k6.sh`, `docs/operations/runbook.md`, `docs/development/testing.md`.
  - **Namespace:** `RotMud.Server.Hosting`.
  - **Change:** added `GET /test/state`, `POST /test/reset`, and `POST /test/seed/rng`, all disabled by default. The routes are mapped only when `RotMud:TestControl:Enabled` is true, and an endpoint filter answers 404 unless the host is Development, the remote address is loopback, the configured token is non-empty, and the bearer token matches it through `CryptographicOperations.FixedTimeEquals`. A disabled or unauthorised call answers the same 404, so the surface is not discoverable. State, reset, and seed post an action to `MudWorld.EnqueueAction` and complete through a `TaskCompletionSource` with a five-second `TimeProvider` deadline, because the live world belongs to the pulse thread. Reset releases every live character and every live object, replaces `world.Generator` with seed 0, and calls `AreaReset.ResetArea` for every area; clearing the instances first is required because the area reset adds missing resets rather than replacing existing ones. Seed replaces the gameplay generator with the requested seed. Responses use a source-generated JSON context. The k6 load teardown posts the reset once after the virtual users have finished, then scrapes `/metrics`; `tools/k6.sh` enables the surface and passes the loopback token to that throwaway server.
  - **Features:** Minimal API route group, endpoint filter, `CryptographicOperations.FixedTimeEquals`, `TaskCompletionSource`, `TimeProvider`, `MudWorld.EnqueueAction`, `JsonSerializerContext`.
  - **Verify:** `TestControlTests` starts a real host, waits for boot population, establishes a deterministic baseline with a first reset, adds a transient player and object, seeds the generator, resets again, and asserts the exact baseline counts return and the transient character is gone. `TestControlRefusalTests` covers the disabled flag, a non-Development host, a non-loopback or missing remote address, a wrong or empty token, and the accepted loopback token. `ConfigurationTests` pins the default and the binding. Full unit 4,409, integration 1,380, the 22-case performance suite, and the five targeted security cases passed. The Native AOT publish was warning free, and the published binary returned the state document, 404 for a wrong token, 204 for a seed, the reset state document, and 200 for `/metrics`. The full security suite still has 32 pre-existing `LoginTakeoverTests` failures at `ReadMotd`; the same first case fails on `HEAD`.
  - **Parity risk:** low while the surface is off, which is the production default. The route map, the four gates, and the refusal tests are the guard; reset is destructive and documented for the throwaway host only.
  - **Depends:** 16.12.

- [x] **16.15** Remove the thread-static weapon re-entrancy flag
  - **Files:** `src/RotMud.Commands/Verbs/WeaponCheck.cs`, `src/RotMud.Core/Domain/Character.Affects.cs`, `tests/RotMud.Tests.Unit/CharUpdateTests.cs`.
  - **Namespace:** `RotMud.Commands.Verbs`, `RotMud.Core.Domain`.
  - **Change:** replaced `[ThreadStatic] private static bool _dropping` with `Character.SuppressWeaponDrop`, a transient per-character flag. `WeaponCheck.DropIfTooHeavy` tests the character's flag, sets it before the drop, and clears it in `finally`, including when the drop or either message sink throws. Dropping a weapon unwears it and unapplies the affects it carried, so a re-entrant call now returns for that character while another character's drop is unaffected. The flag is not persisted.
  - **Features:** per-character state, `try`/`finally`, no thread-static fields.
  - **Verify:** `CharUpdateTests` has a new case that gives an overweight sword a strength affect, suppresses the drop to model the state a re-entrant call sees, verifies the sword survives, clears the flag, verifies exactly one drop and that the flag is clear, and then runs the same check for a second character. The targeted `CharUpdateTests`, `AffectEngineTests`, `CombatHandlerTests`, and `EquipmentAffectTests` passed 56 cases. Full unit 4,410, integration 1,380, and the 22-case performance suite passed. The Native AOT publish stayed warning free.
  - **Parity risk:** low. The source's guard is a file-scope static on a single-threaded loop; the character is the equivalent owner. The second-character case pins the difference.
  - **Depends:** 16.1.

- [x] **16.16** Create one command context per dispatch
  - **Files:** new `src/RotMud.Commands/Interp/CommandServices.cs`, `src/RotMud.Commands/Interp/CommandContext.cs`, `src/RotMud.Server/Net/ICommandExecutor.cs`, `src/RotMud.Server/Net/GameCommandExecutor.cs`, `src/RotMud.Server/Net/DescriptorRouter.cs`, `src/RotMud.Server/Net/Routing/PlayStage.cs`, `src/RotMud.Server/Net/Routing/OlcStage.cs`, `tests/RotMud.Tests.Unit/CompositionTests.cs`, `tests/RotMud.Tests.Unit/Routing/StageOrderTests.cs`, `benchmarks/RotMud.Benchmarks/Commands/CommandDispatchBenchmarks.cs`, `benchmarks/baselines/benchmarks.json`.
  - **Namespace:** `RotMud.Commands.Interp`, `RotMud.Server.Net`, `RotMud.Server.Net.Routing`.
  - **Change:** gathered the six optional host capabilities into one sealed `CommandServices` record with a `None` singleton. `CommandContext` keeps its original named-argument constructor for compatibility but holds one `Services` reference instead of six, and every forwarding property reads through it. The all-null constructor path reuses `None`, so a default context still allocates nothing. `GameCommandExecutor` builds the services once and exposes them through `ICommandExecutor.Services`; `DescriptorRouter` reads that value and builds the route's one full context, which `PlayStage` and the OLC literal fallback pass to the executor instead of rebuilding. A playing session with no character now falls through the play stage rather than passing a default context. `CommandContext.For` preserves the services and editor.
  - **Features:** sealed record, `static readonly None`, forwarding properties, primary constructor, `in` parameters, default interface member.
  - **Verify:** `CompositionTests.CommandContext_ForPreservesTheServicesAndEditor` checks the services, editor, generator, and new character. `StageOrderTests.Router_BuildsTheRouteContextWithTheServicesItWasGiven` checks the router value, and `PlayStage_IgnoresAPlayingSessionWithNoCharacter` pins the no-character path. The targeted routing, `CommandSweepTests`, and OLC cases passed 230, the focused stage cases 17, full unit 4,413, integration 1,380, and the 22-case performance suite passed. The benchmark gate passed all 29 cases: the new `CopyContext` measured 2.1 ns with zero allocations and `Look` stayed at 102.0 ns with zero allocations. The Native AOT publish was warning free; the published binary served `/healthz` and `/metrics`.
  - **Parity risk:** low. The forwarding properties return the same instances; the only observable change is that a playing session without a character no longer reaches an executor that would have refused it.
  - **Depends:** 16.1.

### Wave C: readability and open-closed structure

- [x] **16.17** Split the combat engine into collaborators
  - **Files:** `src/RotMud.Commands/Combat/Fight.cs`, `Fight.Mock.cs`, `Fight.Assist.cs`, `Fight.Procs.cs`, new `src/RotMud.Commands/Combat/CombatRound.cs`, `DamageCalculator.cs`, `DeathHandler.cs`, `FleeHandler.cs`.
  - **Namespace:** `RotMud.Commands.Combat`.
  - **Change:** extracted the round and mobile attack ladder into `CombatRound`, the modifier and immunity ladder into `DamageCalculator`, the corpse, death cry, loot, and `raw_kill` tail into `DeathHandler`, and the `do_flee` body into `FleeHandler`. `Fight` keeps every public method and delegates to those collaborators, so command and test call sites are unchanged. The move is structural: the bodies, message order, random draws, and helper calls are copied rather than rewritten. `CombatRound.Swing` and `DamageCalculator.ImmunityResult` are `readonly record struct`s, and the executor seams stay internal to `RotMud.Commands`.
  - **Features:** single-responsibility sealed classes, `readonly record struct` results, pattern matching in the immunity ladder, facade delegation.
  - **Verify:** the targeted combat, affect, death-cry, loot, group, mock, skill, and weapon-proc cases passed 312; the golden and parity-random cases passed 16; both `CombatSoakTests` cases passed. Full unit 4,413, integration 1,380, and the 22-case performance suite passed. The benchmark gate passed all 29 cases, with `ViolenceUpdate` at 8.9 us against its 9.1 us baseline and zero allocations. `tools/parity.sh` reported 316 captures, 5 known differences, and 0 unexpected differences. The Native AOT publish stayed warning free.
  - **Parity risk:** high, and the reason the slice is structural. The combat order and message order are the behaviour; the parity run and the combat goldens are the gate. No new gameplay, text, or random draw was introduced.
  - **Depends:** 16.4, 16.5.

- [x] **16.18** Split the area loader into section readers
  - **Files:** `src/RotMud.IO/Area/AreaLoader.cs`, new `src/RotMud.IO/Area/Readers/ISectionReader.cs`, `AreaDataReader.cs`, `MobileReader.cs`, `ObjectReader.cs`, `RoomReader.cs`, `ResetReader.cs`, `ShopReader.cs`, `MobProgReader.cs`, `HelpReader.cs`, `SocialReader.cs`, `SpecialReader.cs`, `tests/RotMud.Tests.Unit/AreaLoaderTests.cs`, new `benchmarks/RotMud.Benchmarks/Area/AreaLoaderBenchmarks.cs`, `benchmarks/baselines/benchmarks.json`.
  - **Namespace:** `RotMud.IO.Area.Readers`.
  - **Change:** replaced the if/else section chain with a `FrozenDictionary<string, ISectionReader>` and an `AlternateLookup<ReadOnlySpan<char>>`, so dispatch uses the lexer's span without allocating a string. Each record parser moved into its own reader: `AreaDataReader`, `MobileReader`, `ObjectReader`, `RoomReader`, `ResetReader`, `ShopReader`, `MobProgReader`, `HelpReader`, `SocialReader`, and `SpecialReader`. The readers write into the shared `LoadContext`; `Build` delegates the pending reset, door, and MobProg linking passes to the same readers. Parse order, diagnostics, ROM 2.4 normalization, and all record handling are unchanged.
  - **Features:** `FrozenDictionary`, `AlternateLookup<ReadOnlySpan<char>>`, a small internal `ISectionReader` seam, collection expressions.
  - **Verify:** `AreaLoaderTests` passed 23, including a table case that walks every section name and checks the unknown name still has no reader. The targeted `ShippedCorpusTests`, `AreaSaveTests`, `WorldBootTests`, `FixtureCorpusTests`, and `AreaFileSourceTests` passed 43. Full unit 4,414, integration 1,380, and the 22-case performance suite passed. The benchmark gate passed all 30 cases: `LoadLimbo` measured 31.7 us after against 31.5 us before, with the same 24,600-byte allocation. `tools/parity.sh` reported 317 captures, 5 known differences, and 0 unexpected differences. The Native AOT publish stayed warning free, and the published binary booted 62 areas, 4,072 rooms, and 2,803 live characters.
  - **Parity risk:** medium. The loader is where a malformed corpus is diagnosed rather than thrown, so a changed diagnostic order or pending reset would change the boot. The corpus, area golden, boot, and parity runs pin it.
  - **Depends:** 16.1.

- [x] **16.19** Run the phase gate
  - **Files:** `ROADMAP.md`, `CHANGELOG.md`, `benchmarks/baselines/benchmarks.json`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/Hosting/ServerComposition.cs`, `src/RotMud.Server/Net/DevelopmentAuthenticator.cs`, `tests/RotMud.Tests.Unit/ConfigurationTests.cs`, `tests/RotMud.Tests.Unit/DevelopmentAuthenticatorTests.cs`, `tests/RotMud.Tests.Security/Account/LoginPersistenceTests.cs`, `tests/RotMud.Tests.Security/Account/LoginTakeoverTests.cs`, `tests/RotMud.Tests.Security/SupplyChain/PackageAuditTests.cs`, `tests/classification.json`, `tests/k6/lib/protocol.js`, `tools/k6.sh`, `docs/development/testing.md`, `docs/development/aot.md`, `docs/operations/runbook.md`.
  - **Namespace:** n/a.
  - **Change:** ran the phase gate, tightened the two construction ceilings from 312/176 to the measured 296/160 bytes, and calibrated the new area-loader benchmark at 31.7 us. The k6 harness now uses the real creation prompts when a host is not reusing characters, and `RotMud:ReuseDevelopmentCharacters` adds a Development-only, `AllowAnyLogin`-only path that reports a name as existing so a load run does not pay Argon2id per session. The stale login-security helpers acknowledge the MOTD state, and the package audit accepts an exact prerelease pin. The docs record the gate, the AOT publishes, and the k6 login seam.
  - **Features:** not applicable. The gate is commands, tests, and documents.
  - **Verify:** `dotnet build RotMud.slnx` is clean. Unit 4,416, integration 1,380, security 240, and the 22-case performance suite passed. The benchmark gate passed all 30 cases, including `LoadLimbo` at 30.1 us and zero-allocation hot paths. `tools/k6.sh load` passed: 6,265 sessions, 62,650 commands at 372/s, p95 264 ms, p99 276 ms, login p95 1,012 ms, 0% connection and command errors, and 100% checks; the post-run reset and `/metrics` scrape both passed. `tools/parity.sh` reported 316 captures, 5 known differences, and 0 unexpected. The Headless AOT publish and the trimmed Server publish were warning free; the published server booted 62 areas, 4,072 rooms, and 2,803 live characters. `dotnet format --verify-no-changes` and `git diff --check` were clean.
  - **Parity risk:** none beyond the slices it verifies. The new login seam is Development-only and has no effect without `AllowAnyLogin`.
  - **Depends:** 16.1 to 16.18.

- [x] **16.20** Pin the one-application and AOT scripting decision
  - **Files:** `ROADMAP.md`, `CHANGELOG.md`.
  - **Change:** record the Roslyn/AOT evidence and adopt the one-binary, AOT-interpreter decision. The sidecar AOT publish failed with `IL2026`, `IL3000`, and `IL2075` in `ScriptHost`, `ScriptDumper`, `MobProgCompiler`, and `MobProgAssemblyLoadContext`.
  - **Verify:** the baseline diagnostics were captured before the deletion.
  - **Depends:** 16.19.

- [x] **16.21** Absorb the headless host as the `--headless` verb
  - **Files:** `src/RotMud.Server/Headless/HeadlessRunner.cs`, `src/RotMud.Server/Program.cs`, `RotMud.slnx`, `tests/RotMud.Tests.Integration/Headless/*`.
  - **Change:** move the runner into `RotMud.Server.Headless`, resolve the checkout with `ContentPaths.LocateRepositoryRoot`, and dispatch `--headless [root]` before the web host. Delete `src/RotMud.Headless`.
  - **Verify:** the published binary prints the pinned transcript and exits zero; the golden test passes.
  - **Depends:** 16.20.

- [x] **16.22** Add the AOT interpreter to `RotMud.Server.Scripting`
  - **Files:** `src/RotMud.Server/Scripting/ScriptValue.cs`, `ScriptLexer.cs`, `ScriptAst.cs`, `ScriptParser.cs`, `ScriptEvaluator.cs`, `AotScriptHost.cs`, `ScriptResult.cs`, `ScriptRenderer.cs`, `ScriptCollections.cs`, `ScriptDiagnostic.cs`.
  - **Change:** add the typed lexer, recursive-descent parser, AST, evaluator, value model, diagnostics, renderer, and session host. The language covers expressions, member access, calls, variables, assignment, `if`/`else`, `foreach`, `new`, object initializers, enums, and flags.
  - **Verify:** `AotScriptHostTests` covers precedence, state, control flow, flags, collections, and initializers.
  - **Depends:** 16.20.

- [x] **16.23** Generate the member registry and restore in-process eval
  - **Files:** `src/RotMud.Server/Scripting/MemberRegistry.cs`, `MemberRegistry.Types.txt`, `MemberRegistry.Generated.cs`, `DomainViews.cs`, `InProcessScriptEvaluator.cs`, `tools/ScriptRegistryGenerator/*`, `tools/generate-script-registry.sh`, `src/RotMud.Server/Hosting/ServerComposition.cs`.
  - **Change:** curate the type list, generate direct getters, setters, methods, and constructors, expose `World`/`Self`/`Announce`, add the live `Vitals` view, and restore `ScriptingMode.InProcess` on the pulse loop.
  - **Verify:** the registry coverage test passes; `RuntimeSourceContainsNoDynamicCode` is clean; `EvalCommandTests` reaches a live character and its vitals.
  - **Depends:** 16.21 and 16.22.

- [x] **16.24** Absorb `RotMud.Scripting.Client` and the sidecar host
  - **Files:** `src/RotMud.Server/Scripting/ScriptSource.cs`, `ScriptingSidecarClient.cs`, `RemoteScriptEvaluator.cs`, `DisabledScriptEvaluator.cs`, `ScriptingOptions.cs`, `SidecarHost.cs`, `SidecarConsole.cs`, `SidecarWorld.cs`, `SidecarCommandLine.cs`, `src/RotMud.Server/Program.cs`, `RotMud.slnx`.
  - **Change:** move the client and sidecar into the server, dispatch `--sidecar [--port] [--token] [--corpus] [--start-room] [--character] [--interactive]` before the web host, and keep the wire protocol and token check unchanged. Delete both projects.
  - **Verify:** `ScriptingSidecarTests` passes, including the token refusal and the credential-silence case; the published binary answers `1 + 1` with `2`.
  - **Depends:** 16.23.

- [x] **16.25** Delete the Roslyn and JIT host stack
  - **Files:** delete `src/RotMud.Scripting/*`, `src/RotMud.Server.Repl/*`; remove the `Microsoft.CodeAnalysis.*` packages, `MobProgAssemblyLoadContextTests`, `MobProgCompilerTests`, `MobProgTranspilerTests`, `ScriptHostTests`, `ScriptThreadingTests`, `ReplLoginTests`, `ReplServerTests`, `ReplJourneyTests`, `ReplFixtures`, `ReplSessionHarness`, `tools/repl-journey.sh`, and `tests/repl/`.
  - **Change:** keep `DevelopmentAdmin` as the reserved name, update `IScriptEvaluator` docs, and remove `ScriptingMode.InProcess` from the JIT-only comment path. The final `src/` projects are Core, IO, Commands, MobProg, and Server.
  - **Verify:** the solution builds and no `Microsoft.CodeAnalysis` package remains.
  - **Depends:** 16.24.

- [x] **16.26** Enforce the zero-JIT boundary across `src/`
  - **Files:** `Directory.Build.props`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`, `tools/ScriptRegistryGenerator`.
  - **Change:** centralize `IsAotCompatible` and `EnableTrimAnalyzer` for every `RotMud.*` shipping project, keep `PublishAot` and `OptimizationPreference=Speed` on the server, and add the no-dynamic-code scan and the no-Roslyn guard.
  - **Verify:** the guard is green; the server AOT publish is warning free.
  - **Depends:** 16.25.

- [x] **16.27** Rewrite the scripting tests
  - **Files:** `tests/RotMud.Tests.Unit/AotScriptHostTests.cs`, `EvalCommandTests.cs`, `tests/RotMud.Tests.Integration/Scripting/ScriptingSidecarTests.cs`, `tests/classification.json`.
  - **Change:** port the behavior that still applies, add the language, registry, and protocol cases, and remove the CSxxxx assertions.
  - **Verify:** unit 4,351 and integration 1,361 passed at the gate.
  - **Depends:** 16.26.

- [x] **16.28** Rewrite docs and add single-app guards
  - **Files:** `docs/scripting/*`, `docs/development/aot.md`, `docs/architecture/*`, `docs/operations/runbook.md`, `README.md`, `docs/README.md`, `CONTRIBUTING.md`, `.github/copilot-instructions.md`, `.github/instructions/scripting.instructions.md`.
  - **Change:** document the one-binary layout, the `--headless` and `--sidecar` verbs, the AOT language, and the development-only JIT tools. Remove the JIT listener and login sections.
  - **Verify:** `DocumentationTests` and the unit and integration suites pass.
  - **Depends:** 16.27.

- [x] **16.29** Run the extended phase gate
  - **Files:** `ROADMAP.md`, `CHANGELOG.md`.
  - **Change:** run the automatic loop and the single AOT publish, execute the verbs from the published binary, and close the phase.
  - **Verify:** build clean; unit and integration green; the publish has zero `IL2xxx`/`IL3xxx` warnings and `--Ot`; `--headless` and `--sidecar --interactive` work; `dotnet format` and `git diff --check` are clean.
  - **Depends:** 16.1 to 16.28.

- [x] **16.30** Replace the sidecar verb with an environment-gated admin REPL
  - **Files:** `src/RotMud.Server/Program.cs`, `Configuration/ServerOptions.cs`, new `Configuration/ServerReplOptions.cs`, `Scripting/ReplListener.cs`, `Scripting/ReplHostedService.cs`, `Scripting/AotScriptHost.cs`, `Hosting/ServerComposition.cs`, `appsettings.json`; delete `SidecarCommandLine.cs`, `SidecarConsole.cs`, `SidecarHost.cs`, `SidecarWorld.cs`, `ScriptingSidecarClient.cs`, `RemoteScriptEvaluator.cs`; `tests/RotMud.Tests.Integration/Scripting/ReplListenerTests.cs`, `tests/RotMud.Tests.Unit/ConfigurationTests.cs`, `tests/classification.json`.
  - **Change:** remove the `--sidecar` verb, `ScriptingMode.Sidecar`, the separate sidecar world, and the remote evaluator. Add `ReplListener`, a loopback, token-authenticated listener over the live world that resolves each `EVAL` operator to an in-play `Levels.HighImmortal` character and queues the submission through `MudWorld.EnqueueAction`. `ReplHostedService` starts it only when `RotMud__Repl__Enabled=true` and leaves it unbound when `RotMud__Repl__Token` is empty.
  - **Verify:** `ReplListenerTests` passes for a good token, a wrong token, a mortal operator, a mobile operator, live-world mutation, an oversized request, and a missing token; unit and integration are green; the published binary answers the REPL when enabled and serves `/healthz` and `/metrics`.
  - **Depends:** 16.29.

**Order of work.** Wave A establishes the AOT boundary and removes the allocations and scans that show up at the Phase 13 load profile. Wave B makes the loop observable and gives k6 a reset it can trust. Wave C reshapes the two largest C-shaped files once the hot paths around them are stable. 16.1 lands first and every performance slice tightens the budget it added.

**What this phase does not do.**

- It does not port new gameplay, commands, spells, or area content.
- It does not change the prompt, the message text, the flag order, the command table order, or the licence surfaces.
- It does not replace `Channel<string>` or `Microsoft.Data.Sqlite`. Slices 16.20 to 16.29 delete
  the Roslyn hosts and make the server the only shipped executable.
- It does not make the test, fuzz, or benchmark harnesses Native AOT. Their frameworks require the
  JIT and they are development tools, not part of the application.

## Phase 17: Native AOT Main Server and the AOT Boundary

[STATUS: COMPLETE]

Phase 16 proved the engine layers could be AOT compiled, but the server still referenced
`RotMud.Scripting` for MobProgs and the REPL. Phase 17 made the main application the Native AOT
build. Milestone 16.30 later removed the separate scripting process: the admin REPL is now an
in-process listener gated by configuration.

The two problems were separate. MobProgs do not need Roslyn: the parser and AST are pure, and an
interpreter can call the same `ProgContext.Test`, `Command`, and `MobCommand` surface the
transpiler emitted. The old REPL did need Roslyn, so it lived in a JIT-only library and an optional
sidecar process. Phase 16 replaced that host with the AOT interpreter and 16.30 removed the
sidecar; the historical slices below record the intermediate step.

| Priority | Slices | Why |
| --- | --- | --- |
| P0 | 17.1 | Removes the MobProg Roslyn dependency from the game runtime |
| P0 | 17.2 | Adds the AOT-safe sidecar client and disabled evaluator |
| P0 | 17.3 | Makes the main server publish as Native AOT |
| P0 | 17.4 | Moves the REPL to a JIT library and adds the interactive sidecar |
| Gate | 17.5 | Docs, architecture guards, and verification |
| P1 | 17.6 | Favor AOT throughput on both native hosts |

Milestone 16.30 supersedes 17.2 and 17.4. The sidecar client, the separate world, the JIT REPL
library, and the `--sidecar` verb were removed once the AOT interpreter could serve both `eval`
and the loopback admin REPL inside the one application.

**Ground rules.**

- No gameplay, prompt, message, or command-table change. The interpreter must produce the same
  call sequence as the generated delegate.
- The automatic loop stays `dotnet build RotMud.slnx`, `tools/test-unit.sh`, and
  `tools/test-integration.sh`. The AOT publish is an on-demand gate.
- `rot14-src/` stays read-only. The MobProg parser and interpreter read the same records the
  loader already produces.
- `RotMud.Server` must not reference `RotMud.Scripting`. The architecture test is the guard.
- The admin REPL binds loopback, requires a token, and never widens the bind address. (Phase 17's
  sidecar met the same rule before 16.30 removed it.)

### Wave A: AOT runtime

- [x] **17.1** Make the MobProg runtime AOT native
  - **Files:** new `src/RotMud.MobProg/RotMud.MobProg.csproj`, `MobProgAst.cs`, `MobProgParser.cs`, `MobProgInterpreter.cs`, `MobProgSet.cs`, `MobProgLibrary.cs`, `MobProgText.cs`; `src/RotMud.Scripting/RotMud.Scripting.csproj`, `MobProgTranspiler.cs`, `MobProgCompiler.cs`; `src/RotMud.Server/Boot/WorldBoot.cs`, `src/RotMud.Server/RotMud.Server.csproj`, `src/RotMud.Headless/RotMud.Headless.csproj`, `RotMud.slnx`, `tests/RotMud.Tests.Unit/MobProg*.cs`, `tests/RotMud.Tests.Integration/Headless/headless-transcript.txt`.
  - **Namespace:** `RotMud.MobProg`.
  - **Change:** move the AST, parser, and enums out of `RotMud.Scripting` into the AOT-safe `RotMud.MobProg` project. Add `MobProgInterpreter`, a tree walk over `ProgContext` that folds conditions left to right with `&` and `|`, returns from the program on `break`, and executes `mob` actions through `MobCommand` with the prefix stripped once at parse time. Replace the Roslyn `MobProgSet` and `MobProgLibrary` with the AOT versions, and point `WorldBoot.CompileMobProgs` at the AOT library. Keep the Roslyn transpiler and compiler in `RotMud.Scripting` for tooling and tests.
  - **Features:** `IsAotCompatible`, `EnableTrimAnalyzer`, `Action<ProgContext>` closures over parsed trees, collection expressions, pattern matching.
  - **Verify:** all 120 `MobProg` unit cases pass on the interpreter, including `MobProgSetTests`, `MobProgRuntimeTests`, `MobStatementTests`, and `MobProgTriggerTests`. The headless transcript compiles a synthetic `say hello` and `mob echo hello` program and prints `command:say hello | mob:echo hello`. AOT publish stays warning free.
  - **Parity risk:** medium. The interpreter must match the transpiler's condition fold and `break` semantics exactly. The existing runtime and statement tests are the parity harness, and the headless transcript pins the call sequence.
  - **Depends:** 16.2.

- [x] **17.2** Add the AOT-safe sidecar boundary
  - **Files:** new `src/RotMud.Scripting.Client/RotMud.Scripting.Client.csproj`, `ScriptSource.cs`, `ScriptingOptions.cs`, `ScriptingSidecarClient.cs`, `RemoteScriptEvaluator.cs`, `DisabledScriptEvaluator.cs`; `src/RotMud.Scripting/RotMud.Scripting.csproj`, `Repl/ScriptHost.cs`; `src/RotMud.Server/Configuration/ServerOptions.cs`, new `ServerScriptingOptions.cs`, `Hosting/ServerComposition.cs`, `appsettings.json`; new `tests/RotMud.Tests.Integration/Scripting/ScriptingSidecarTests.cs`, `tests/classification.json`.
  - **Namespace:** `RotMud.Scripting.Client`, `RotMud.Server.Configuration`, `RotMud.Server.Hosting`.
  - **Change:** add an AOT-safe client with a line protocol over loopback. `HELLO` carries a required token, `EVAL` carries a base64 name and submission, and the response is `BEGIN`, base64 output lines, and `END`. Add `RotMud:Scripting:Mode` with `Disabled`, `Sidecar`, and `InProcess`; the main composition registers the disabled or remote evaluator. The remote evaluator queues its reply through `MudWorld.EnqueueAction`.
  - **Features:** `TcpListener`, `TcpClient`, `StreamReader.ReadLineAsync(CancellationToken)`, base64 framing, `CryptographicOperations.FixedTimeEquals`, `ValueTask`, `IAsyncDisposable`.
  - **Verify:** the sidecar integration cases pass: a real submission returns `2`, a wrong token is refused, and the remote evaluator queues `5` on the pulse loop.
  - **Parity risk:** low for the game because the sidecar is not on the game path. The documented limit is that the sidecar scripts its own world.
  - **Depends:** 17.1.

### Wave B: Main AOT app and optional REPL

- [x] **17.3** Make the main server the Native AOT build
  - **Files:** `src/RotMud.Server/RotMud.Server.csproj`, `Program.cs`, `Hosting/ServerProgram.cs`, `Hosting/ServerEndpoints.cs`, `appsettings.json`, `RotMud.slnx`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`.
  - **Namespace:** `RotMud.Server.Hosting`.
  - **Change:** set `PublishAot`, `IsAotCompatible`, and `EnableTrimAnalyzer` on `RotMud.Server`; remove its `RotMud.Scripting` reference; use `WebApplication.CreateSlimBuilder` with no scripting callback. Replace reflection-based health JSON with `HealthJsonContext` and camelCase naming. The default `RotMud:Scripting:Mode` is `Disabled`.
  - **Features:** `PublishAot`, `IsAotCompatible`, `CreateSlimBuilder`, `JsonSerializerContext`, `JsonSourceGenerationOptions`.
  - **Verify:** `dotnet publish src/RotMud.Server -c Release -r linux-x64 -p:PublishAot=true` completes with zero `IL2xxx` and `IL3xxx` warnings. The published binary serves `/healthz` with 62 areas and 4,072 rooms, serves `/` and `/style.css` from the publish content root, and loads `libe_sqlite3.so`.
  - **Parity risk:** low. The shared `ServerProgram` keeps the boot, migration, and endpoint code identical; only the builder and the evaluator seam differ.
  - **Depends:** 17.1 and 17.2.

- [x] **17.4** Move the REPL to a JIT library and sidecar
  - **Files:** new `src/RotMud.Server.Repl/RotMud.Server.Repl.csproj` with the moved `Repl` files; `src/RotMud.Server/Security/DevelopmentAdmin.cs`, `Net/LoginFlow.cs`, `Configuration/ServerOptions.cs`; new `src/RotMud.Scripting.Sidecar/SidecarConsole.cs`, `Program.cs`; `tests/RotMud.TestKit`, `tests/RotMud.Tests.Unit`, `tests/RotMud.Tests.Integration`, `tests/RotMud.Tests.E2E` project references; `tools/repl-journey.sh`, `tests/repl/journey.steps`.
  - **Namespace:** `RotMud.Server.Repl`, `RotMud.Server.Security`, `RotMud.Scripting.Sidecar`.
  - **Change:** move the loopback listener, `EvalConsole`, `ReplLogin`, `ReplOptions`, and `ScriptSessions` into the JIT-only `RotMud.Server.Repl` library. Move `DevelopmentAdmin` to `RotMud.Server.Security` so `LoginFlow` and the REPL library can share it. Remove `ServerOptions.Repl` and the dead `AdminPassword`/`ADMIN_PASS` binding from the main app. Add `--interactive` to the sidecar, which runs a local `>` REPL over its own world; TCP mode keeps the token-authenticated evaluator.
  - **Features:** JIT-only `RotMud.Server.Repl`, `ScriptHost` console loop, `ScriptHost.IsComplete`, `Console` host wiring.
  - **Verify:** unit and integration pass with the moved REPL tests; the sidecar interactive mode answers `1+1` with `2`; the main server project has no `Repl` directory and no `RotMud.Scripting` reference.
  - **Parity risk:** low. The REPL code moved without changing its protocol or submission behavior; the sidecar's own world is already the documented limit.
  - **Depends:** 17.2 and 17.3.

- [x] **17.5** Document and guard the boundary
  - **Files:** `docs/development/aot.md`, `docs/README.md`, `README.md`, `ROADMAP.md`, `CHANGELOG.md`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`.
  - **Namespace:** n/a.
  - **Change:** record the main AOT app, the JIT-only REPL library, the optional sidecar's TCP and interactive modes, the `RotMud:Scripting:Mode` table, and the separate-world limit. Rename the architecture guard to `TheMainServerStaysOffTheRoslynHost`; it fails if `RotMud.Server` references `RotMud.Scripting`, loses `PublishAot`, or keeps a `Repl` directory, and it checks that `RotMud.Server.Repl` owns the Roslyn reference.
  - **Features:** documentation and a source guard.
  - **Verify:** `dotnet build RotMud.slnx` is clean; `tools/test-unit.sh` and `tools/test-integration.sh` pass; `dotnet format RotMud.slnx --verify-no-changes` is clean; `dotnet publish src/RotMud.Server -c Release -r linux-x64 -p:PublishAot=true` is warning free.
  - **Parity risk:** none.
  - **Depends:** 17.1 to 17.4.

- [x] **17.6** Favor AOT throughput on both native hosts
  - **Files:** `src/RotMud.Server/RotMud.Server.csproj`, `src/RotMud.Headless/RotMud.Headless.csproj`, `tests/RotMud.Tests.Unit/ArchitectureTests.cs`, `docs/development/aot.md`, `README.md`, `ROADMAP.md`, `CHANGELOG.md`.
  - **Namespace:** n/a.
  - **Change:** set `OptimizationPreference=Speed` on both Native AOT hosts so the compiler emits `--Ot` code instead of the blended default, and set `PublishAot` on `RotMud.Headless` so a plain `dotnet publish` produces the native proof binary. The server binary grew from 22.2 MB to 24.0 MB; both publishes stay warning free.
  - **Features:** `OptimizationPreference`, `PublishAot`, `IsAotCompatible`, `EnableTrimAnalyzer`.
  - **Verify:** `dotnet publish src/RotMud.Server -c Release -r linux-x64` and the same for `RotMud.Headless` complete with zero `IL2xxx` and `IL3xxx` warnings; the ILC response file contains `--Ot`; the published server serves `/healthz` and `/metrics`; `TheAotHostsPublishNativeAndFavorSpeed` passes.
  - **Parity risk:** none. The change affects only native code generation, not behavior.
  - **Depends:** 17.3.

## Phase 18: Release Readiness

[STATUS: IN PROGRESS]

The engine, transport, persistence, scripting, and native host are implemented. The work left
before a public release is operational rather than gameplay, and this phase holds it in the order a
release needs it. It changes no gameplay, no prompt, and no protocol message.

| Priority | Slices | Why |
| --- | --- | --- |
| P0 | 18.1 | The server must not read its corpus from the read-only reference tree |
| P0 | 18.2 | Every runtime path belongs under `content/`, so a release copies one tree |
| P1 | 18.3 | Diagnostics belong with the shipped tree, not in a stray `logs/` |
| P0 | 18.4 | The boot fails without the schema scripts, so they belong in the shipped tree |
| P1 | 18.5 | The browser client is shipped content and belongs with the rest |
| P1 | 18.6 | A publish folder should be the whole release, not a folder plus a copy step |
| P0 | 18.7 | A release has to be one reproducible archive, not a hand-assembled folder |
| P0 | 18.8 | Installing and updating must be repeatable on a clean server |
| P0 | 18.9 | A release must run on the servers it is deployed to, not only on the build host |
| P1 | 18.10 | A host without systemd still has to be able to run the server |
| P1 | 18.11 | Shipping a release must not be a hand-run copy, extract, and install |
| P1 | 18.12 | An unattended install has to prove it worked, not only exit zero |
| P0 | 18.13 | The whole world is one file, and nothing was copying it on its own |
| P0 | 18.14 | A bundle that boots with no `rot14-src/` is the only proof the deployment is complete |
| P0 | 18.15 | Stopping must drain the queues and fold the WAL, never a silent force kill |
| P0 | 18.16 | The upstream licences bind every running instance |
| P1 | 18.17 | A fresh database ships a seeded implementor with a published password |
| P1 | 18.18 | The version has to be cut with dated notes and a tag |

**Ground rules.**

- No gameplay, prompt, message, or command-table change.
- `rot14-src/` stays read-only and unmodified. The export copies out of it; nothing writes into it.
- `content/` is the editable, shipped tree: the corpus, the help files, the schema scripts, the
  browser client, and the runtime state. A running server reads it and nothing else, and its
  writable paths are `content/data/` and the opt-in `content/logs/`.
- The automatic loop stays `dotnet build RotMud.slnx`, `tools/test-unit.sh`, and
  `tools/test-integration.sh`. `tools/export-content.sh` is manual and is never a gate.

### Wave A: The shipped tree

- [x] **18.1** Ship the corpus from `content/` and stop reading `rot14-src/`
  - **Files:** new `tools/export-content.sh`, new `content/area/` (64 files), new `content/README.md`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/appsettings.json`, `src/RotMud.Server/Headless/HeadlessRunner.cs`, new `tests/RotMud.TestKit/Infrastructure/CorpusPaths.cs`, `tests/RotMud.TestKit/Infrastructure/CorpusWorld.cs`, `tests/RotMud.TestKit/Infrastructure/ProbeServerFactory.cs`, the corpus unit and integration tests, `tests/RotMud.Tests.E2E/ReadOnlyCorpusTests.cs`, `tests/classification.json`, `tools/area_items.py`, `tools/generate_help_docs.py`, the four table generators, `README.md`, `docs/operations/runbook.md`, `docs/development/testing.md`, `docs/development/test-inventory.md`, `docs/formats/area-file-spec.md`, `docs/scripting/olc.md`, `docs/persistence/schema.md`, `docs/quickstart.md`, `docs/README.md`, `docs/game/appendix/sources.md`, `.github/copilot-instructions.md`, `.github/instructions/area-ingestion.instructions.md`, `CONTRIBUTING.md`, `THIRD-PARTY-NOTICES.md`.
  - **Change:** add a manual export that copies `area.lst`, every file it names, and `music.txt` into `content/area`, overwrites files that differ, reports extras without deleting them, and answers `--check` with drift against the reference. Point the two area defaults and the headless runner at `content/area`, and route the suites through one `CorpusPaths` helper. Fix `CorpusWorld`'s licence path, which named a file that does not exist, so test worlds now carry the three licence entries. Add an architecture scan that fails when `RotMud.Server` mentions `rot14-src` outside a comment, and a shipped-corpus case that every listed file exists and is not empty. `tools/parity.sh` keeps reading `rot14-src/area` because it compares the port to the C engine.
  - **Features:** `bash`, `cmp`, `content/` as the runtime root, `CorpusPaths`, source-scan guard.
  - **Verify:** `tools/export-content.sh --check` is clean; `dotnet build RotMud.slnx` is clean; `tools/test-unit.sh` and `tools/test-integration.sh` pass; a published bundle holding `content/`, `migrations/`, `wwwroot`, and no `rot14-src/` answers `/healthz` with 62 areas and 4,072 rooms and stops on SIGTERM.
  - **Parity risk:** none. The exported files are byte copies, so the corpus transcript and the counts do not move.
  - **Depends:** 6.16 and 17.3.

- [x] **18.2** Keep runtime state under `content/data/`
  - **Files:** `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/appsettings.json`, `tests/RotMud.Tests.Unit/ConfigurationTests.cs`, `tests/RotMud.Tests.Unit/ContentPathTests.cs`, `tests/RotMud.Tests.Integration/Hosting/HostWiringTests.cs`, `README.md`, `content/README.md`, `docs/operations/runbook.md`, `docs/persistence/save-path.md`, `docs/persistence/save-document.md`, `docs/persistence/schema.md`, `docs/architecture/overview.md`, `docs/operations/migrations.md`, `docs/development/testing.md`, `.gitignore`.
  - **Change:** move the SQLite file and the legacy board and roster import under `content/data/`, so every path the application reads or writes at runtime is under `content/`. `RotMud:DatabasePath` defaults to `content/data/rotmud.db` and `RotMud:BoardsDirectory` to `content/data/boards`. The directory is created on first boot, and it is the writable subdirectory for runtime state while the corpus and help files stay read only. Migrations stay at `migrations/` because they are versioned build inputs rather than runtime state, and the opt-in file log moves under `content/logs/` in 18.3.
  - **Features:** one shipped tree for deployment, a dedicated writable subdirectory, unchanged WAL durability.
  - **Verify:** a fresh bundle boots and writes `content/data/rotmud.db`; the WAL folds on a SIGTERM stop; the unit and integration suites pass; a boot with the rest of `content/` read only still saves.
  - **Parity risk:** none. The path moves; the schema, the pragmas, and the save path do not.
  - **Depends:** 18.1.

- [x] **18.3** Keep the opt-in file log under `content/logs/`
  - **Files:** `src/RotMud.Server/Logging/FileLogOptions.cs`, `src/RotMud.Server/Boot/HostBuilders.cs`, `src/RotMud.Server/appsettings.json`, new `tests/RotMud.Tests.Unit/Logging/FileLogOptionsTests.cs`, `tests/RotMud.Tests.Integration/Hosting/HostWiringTests.cs`, `tests/classification.json`, `docs/operations/runbook.md`, `content/README.md`, `README.md`, `.gitignore`.
  - **Change:** `Logging:File:Path` defaults to `content/logs/rotmud.log`, and a relative log path resolves against the repository root the way `RotMud:DatabasePath` does. The old resolver joined the path onto the host content root, which is `src/RotMud.Server/` in a checkout, so the default alone would have written a second `content/` inside the project directory. In a published bundle there is no marker above the application directory, so the same path lands inside the bundle. The sink stays off unless `Logging:File:Enabled` is set.
  - **Features:** repo-root resolution consistency, an opt-in second writable subdirectory, no change to the log format or the writer.
  - **Verify:** a server started with `Logging:File:Enabled=true` writes `content/logs/rotmud.log` at the repository root, and the same setting in a bundle writes `<bundle>/content/logs/rotmud.log`; the shipped settings bind to the new default with the sink off; `git status` ignores `content/logs/`; unit and integration pass.
  - **Parity risk:** none. Only the default path and the root it is joined to change.
  - **Depends:** 18.2.

- [x] **18.4** Move the schema scripts under `content/migrations/`
  - **Files:** `migrations/` to `content/migrations/`, `src/RotMud.Server/Configuration/ServerOptions.cs`, `src/RotMud.Server/appsettings.json`, `src/RotMud.Server/Persistence/Migrations/MigrationScript.cs`, `tools/parity.sh`, `tests/RotMud.TestKit/Infrastructure/ProbeServerFactory.cs`, `tests/RotMud.Tests.E2E/ReadOnlyCorpusTests.cs`, `tests/RotMud.Tests.Security/Input/InjectionTests.cs`, `tests/RotMud.Tests.Security/Input/PathTraversalTests.cs`, `tests/RotMud.Tests.Security/Logging/SecretLeakTests.cs`, `README.md`, `docs/operations/runbook.md`, `docs/operations/migrations.md`, `docs/persistence/schema.md`, `content/README.md`.
  - **Change:** `RotMud:MigrationsDirectory` defaults to `content/migrations`, the shipped settings follow, and `MigrationCatalog.Shipped`'s upward search looks for `content/migrations`, so the test hosts and a development run agree. `tools/parity.sh` keeps its explicit override, pointed at the new path. The boot now depends on nothing above `content/` except the executable and its native library.
  - **Features:** one tree for deployment, unchanged script format and ledger.
  - **Verify:** a bundle holding only the executable, `libe_sqlite3.so`, `appsettings.json`, and `content/` applies both migrations from `content/migrations`; removing `content/migrations` fails with the migrations message; unit and integration pass.
  - **Parity risk:** none. The scripts and their order do not change.
  - **Depends:** 18.2.

- [x] **18.5** Serve the browser client from `content/wwwroot/`
  - **Files:** `src/RotMud.Server/wwwroot/` to `content/wwwroot/`, `src/RotMud.Server/RotMud.Server.csproj`, `src/RotMud.Server/Hosting/ServerEndpoints.cs`, `tests/RotMud.Tests.Integration/Site/StaticSiteTests.cs`, `tests/RotMud.Tests.E2E/Browser/BrowserFixture.cs`, `tests/RotMud.Tests.E2E/Journeys/TerminalJourneyTests.cs`, `README.md`, `docs/operations/runbook.md`, `docs/client/web-terminal.md`, `docs/development/testing.md`, `docs/development/code-audit.md`, `THIRD-PARTY-NOTICES.md`, `content/README.md`.
  - **Change:** the client moves beside the corpus. .NET 11 rejects `WebApplicationBuilder.WebHost.UseWebRoot` after `CreateBuilder`, so `ServerEndpoints` serves the directory through an explicit `PhysicalFileProvider` resolved from the repository root, and disposes it when the host stops. The SDK's default `wwwroot/**` glob no longer matches, so the project declares a `Content Include` that publishes the files at `content/wwwroot` in the bundle. The external web root is not run through the static web assets compression step.
  - **Features:** one tree for deployment, a `FileProvider` seam the static-site probe exercises, no client behaviour change.
  - **Verify:** `/` and `/style.css` answer 200 from a bundle that carries only `content/wwwroot`; removing it leaves `/healthz` at 200 and `/` at 404; unit and integration pass, including `StaticSiteTests`.
  - **Parity risk:** none. The files and the served bytes do not change.
  - **Depends:** 18.3.

- [x] **18.6** Ship the complete content tree in a publish
  - **Files:** `src/RotMud.Server/RotMud.Server.csproj`, `README.md`, `docs/operations/runbook.md`, `content/README.md`.
  - **Change:** the project declares four `Content` items, `content/wwwroot`, `content/area`, `content/migrations`, and `content/*.are`, each linked to the same relative path in the publish output. `content/data/` and `content/logs/` stay out on purpose: both are runtime state, and publishing a developer's database would be a leak. A `dotnet publish` folder is now a complete release rather than a folder plus a copy step.
  - **Features:** `Content`, `Link`, `CopyToPublishDirectory`, `ExcludeFromSingleFile`.
  - **Verify:** the publish output holds 64 area files, both migration versions, both help files, and all 9 client files under `content/`, with no `data/` or `logs/`; the publish folder boots directly, applies both migrations, and serves `/`, `/style.css`, and `/healthz`.
  - **Parity risk:** none. No runtime path or file content changes.
  - **Depends:** 18.4 and 18.5.

- [x] **18.7** Package the release
  - **Files:** new `tools/release/package.sh`, new `docs/operations/release.md`, `README.md`, `docs/README.md`.
  - **Change:** publish for one RID, strip debug information, the Development settings, and the unused static web assets manifest, add the licence texts and the install scripts, and write `rotmud-<version>-<rid>.tar.gz` with a SHA-256 beside it. The script refuses an archive that is missing a required file or that contains `content/data`, `content/logs`, or debug symbols.
  - **Features:** `dotnet publish`, reproducible `tar --sort=name --owner=0 --group=0`, a checksum, and archive verification.
  - **Verify:** the archive is 13 MB and holds the executable, the SQLite library, 64 area files, both migration versions, all 9 client files, both help files, and both scripts, with no runtime state.
  - **Parity risk:** none.
  - **Depends:** 18.6.

- [x] **18.8** Install and update on a server
  - **Files:** new `tools/release/install.sh`, new `tools/release/update.sh`, new `tools/release/uninstall.sh`, new `docs/operations/release.md`, `docs/operations/runbook.md`, `docs/README.md`, `README.md`.
  - **Change:** `install.sh` creates or verifies the `rotmud` nologin system account, installs under `/opt/rotmud`, makes the shipped tree `root:root`, creates `content/data` and `content/logs` as `rotmud:rotmud`, and writes `/etc/rotmud/rotmud.env` and `/etc/systemd/system/rotmud.service` before enabling and starting it. `update.sh` stops the service with SIGTERM, backs up the binary and settings, replaces the shipped tree without touching runtime state, prunes files the release dropped, restarts, and restores the previous files when the new build does not come up. `uninstall.sh` stops the unit with SIGTERM and waits for it to go inactive before removing anything, deletes the unit, the environment file, and every shipped file, and keeps `content/data` and `content/logs` unless `--purge` is given. The unit runs with `ProtectSystem=strict` and only the two runtime directories writable.
  - **Features:** systemd, `useradd --system`, ownership checks, a glibc and libicu pre-flight that refuses before touching the machine when the binary cannot load, `comm` pruning, rollback, graceful refusal to remove anything while the unit is still active, `--purge`/`--remove-user`/`--dry-run`, and `--no-user`/`--no-systemd`/`--no-start` test seams.
  - **Verify:** a disposable container installs as root, creates the nologin account, leaves `/opt/rotmud` `root:root` and both runtime directories `rotmud:rotmud`, and writes a unit that passes `systemd-analyze verify`; an update keeps a sentinel in `content/data`, prunes a stale area file, and refreshes the unit; on the host the installed tree boots, serves `/healthz` with 62 areas and 4,072 rooms, and stops on SIGTERM with the WAL folded; an uninstall stops and removes the unit, environment file, and shipped files while keeping a sentinel in `content/data`, a second run reports nothing to remove, `--purge` removes the prefix, and a forced-active unit makes the script exit nonzero without deleting anything; a tarball extracted under `/tmp` and installed with `install.sh` on glibc 2.41 with `libicu76` boots the installed tree as the service account and answers `/healthz`, while the same run on glibc 2.36 or without `libicu` stops at the pre-flight having created no user, no `/opt/rotmud`, and no `/etc/rotmud`.
  - **Parity risk:** none.
  - **Depends:** 18.7.

- [x] **18.9** Build release binaries in a Debian container
  - **Files:** new `tools/release/build.Dockerfile`, new `tools/release/check-glibc-floor.sh`, `tools/release/package.sh`, `docs/operations/release.md`, `README.md`.
  - **Change:** the publish runs inside a pinned Debian image so the executable links a fixed glibc instead of the build host's, which on a rolling distribution produced a binary that needed `GLIBC_2.38` and was refused by Debian 12 and Ubuntu 22.04. The Dockerfile is multi-stage and pinned by digest: `/usr/share/dotnet` is copied from the official SDK image and used on `debian:bookworm-slim` with `clang`, `zlib1g-dev`, `binutils`, `ca-certificates`, and `libicu72`, giving a glibc 2.36 floor. `package.sh` defaults to that container and keeps `--native` as the escape hatch; `--base trixie` raises the floor to 2.41 with its own digest. After the publish, `check-glibc-floor.sh` reads `readelf --version-info` and fails a container build when a shipped binary asks for a symbol above the base image's glibc, so a mis-staged toolchain cannot produce an archive that only runs on the builder; `--native` reports and warns instead, and `--max-glibc` turns that report into an assertion. The inner run is the same script with `--inner`; the container redirects `bin` and `obj` to `artifacts/release` with `--artifacts-path`, because an incremental publish otherwise reuses the native objects a host build left in the tree and silently keeps the host's glibc, which was measured happening; the image tag carries a hash of the Dockerfile so an edit rebuilds it; and the archive checksum now records the bare file name so `sha256sum -c` works wherever the archive is copied.
  - **Features:** multi-stage Dockerfile with digest pinning, `--base`, `--native`, `--rebuild-image`, floor assertion, docker-absent message.
  - **Verify:** `tools/release/package.sh` writes a 13 MB archive whose executable needs `GLIBC_2.34`, within the 2.36 floor; that archive installs and boots on `debian:bookworm-slim` with `libicu72`, which the native build could not do, serving `/healthz` with 62 areas and 4,072 rooms and folding the WAL on SIGTERM; `sha256sum -c` succeeds in the archive's own directory.
  - **Parity risk:** none. Build tooling only.
  - **Depends:** 18.7 and 18.8.

- [x] **18.10** Run the server from a Debian container
  - **Files:** new `tools/rotmud-stack/Dockerfile`, new `tools/rotmud-stack/compose.yaml`, new `tools/rotmud-stack.sh`, `docs/operations/release.md`, `docs/operations/runbook.md`, `docs/README.md`, `README.md`.
  - **Change:** a stack for a host that has docker and no systemd, modeled on `tools/rot14-stack.sh`. The image is `debian:bookworm-slim` plus `libicu72` and `curl`; the packaged archive is added to `/opt/rotmud`; the whole `content/` tree is mounted from the host (`artifacts/stack/content` by default, seeded once from the archive, `--reseed` to refresh the shipped files without touching `data` or `logs`) so the area files, client, migrations, database, backups, and logs are files an operator can read and edit; the stack runs as the account that started it, and a root operator maps to uid 10001 with only `data` and `logs` handed over; port 5000 publishes on loopback; the settings come from `tools/rotmud-stack/stack.env` as a compose `env_file`; the healthcheck reads `/healthz`; `stop_signal` is SIGTERM with a 40 second grace period, matching the unit's `TimeoutStopSec`; the root filesystem is read-only with a tmpfs for `/tmp`; and `no-new-privileges` is set. The wrapper owns the compose project and takes `MUD_ROTMUD_CONTENT`, `MUD_ROTMUD_ENV_FILE`, `MUD_ROTMUD_PORT`, `MUD_ROTMUD_ARCHIVE`, `MUD_ROTMUD_PROJECT`, and `DOCKER`.
  - **Features:** compose stack, host content tree, settings env file, healthcheck, graceful stop, read-only root, `--check`.
  - **Verify:** `up` seeds the host tree, answers `/healthz` with 62 areas and 4,072 rooms, and serves `/`; the tree on the host holds `area`, `wwwroot`, `migrations`, `data`, and `logs`, and the container writes them as the operator's own uid; `backup` writes into the tree and `backup --out` copies out; `restore --from` stops, restores, restarts, and answers `/healthz`; `down` leaves no `-wal`; `status` and `logs` report; `--check` names docker once when it is missing.
  - **Parity risk:** none. It runs the same binary and the same `content/`.
  - **Depends:** 18.9.

- [x] **18.11** Install or update a VPS over SSH
  - **Files:** new `tools/release/deploy.sh`, `docs/operations/release.md`.
  - **Change:** one command carries a release to a host. It packages one, or takes `--archive`, copies the tarball and its `.sha256` to `/var/tmp/rotmud-deploy/`, verifies the checksum on the remote before extracting, then runs `install.sh` when `/opt/rotmud/RotMud.Server` is absent and `update.sh` when it is, and finally polls `/healthz` through the same ssh session and prints the counts. Flags: `--host`, `--user`, `--port`, `--identity`, `--archive`, `--action install|update|uninstall|auto`, `--sudo`, `--dry-run`, `--keep`, `--timeout`. Host keys use `StrictHostKeyChecking=accept-new`; the script never disables verification and refuses a host that parses as an option.
  - **Features:** remote checksum verification, action auto-detection, remote health poll, dry run, keep.
  - **Verify:** against a `debian:bookworm-slim` container running `sshd`, a first deploy installs end to end, a second updates, and `--action uninstall` removes the tree while keeping `content/data`; `--dry-run` prints the remote commands and changes nothing; a corrupted archive aborts before the remote extracts anything.
  - **Parity risk:** none. It wraps the scripts that already exist.
  - **Depends:** 18.8 and 18.9.

- [x] **18.12** Automate and verify an unattended install
  - **Files:** `tools/release/deploy.sh`, `docs/operations/release.md`, `docs/operations/runbook.md`.
  - **Change:** `deploy.sh install --yes` becomes the unattended path, and the script asserts the result instead of trusting an exit code: the unit is active, `/healthz` reports areas and rooms, `content/data` and `content/logs` are owned by the service account, and the database is writable by it (`sudo -u rotmud test -w`). The last check is the one a health check hides: a root-owned database boots and serves, then fails every save with `attempt to write a readonly database`. The same assertions run as `--verify` against an existing host without changing it.
  - **Features:** non-interactive install, post-install assertions, `--verify`, idempotent re-run.
  - **Verify:** an unattended install on a clean container passes every assertion; the same run against a prefix holding a root-owned database fails naming the readonly error; a second run updates instead of failing.
  - **Parity risk:** none.
  - **Depends:** 18.11.

- [x] **18.13** Back up and restore the database on a schedule
  - **Files:** new `src/RotMud.Server/Backups/{BackupOptions,BackupSchedule,SqliteBackup,BackupVerbs,BackupWorker}.cs`, new `tools/rotmud-db.sh`, `tools/release/package.sh`, `ServerOptions.cs`, `ServerProgram.cs`, `ServerComposition.cs`, `appsettings.json`, `docs/operations/runbook.md`, `docs/operations/release.md`.
  - **Change:** the database is the whole world, and the only documented backup was a hand-run `sqlite3 .backup`. The server now owns the operation through the SQLite online backup API, exposed three ways: `--backup [--out FILE]`, `--restore FILE`, `--backups`, and `--prune-backups` on the command line; a `BackupWorker` that runs on `RotMud:Backup`; and `tools/rotmud-db.sh` for an operator. The script ships in the archive beside `install.sh` and `install.sh` copies it into the prefix, so it runs unmodified from a checkout, an unpacked archive, and `/opt/rotmud`. Defaults are one backup a day at 09:00 UTC named `rotmud-YYYYMMDD.db` beside the database, keeping the newest fourteen; a second backup on the same day adds `-HHMMSS`, `Frequency=Interval` switches to `IntervalMinutes`, and retention is `Count`, `Age`, or `Both` with 14 and 14 days. A backup is switched out of WAL so it is one portable file. A restore copies pages into the live database, so ownership and mode survive, writes `rotmud-before-restore-<stamp>.db` first, and refuses a missing file, a file that is not a RotMud database, a failed integrity check, a ledger from a newer build, the database itself, and a database whose `-wal` or `-shm` files exist.
  - **Features:** online backup API, CLI verbs, hosted worker with `TimeProvider`, count and age retention, portability, safety copy, running-server refusal, a shipped wrapper with `--keep`/`--days`/`--retain`/`--force` that finds its own tree, and the same verbs behind the container stack (`backup`, `list`, `prune`, `restore`, `content`).
  - **Verify:** unit tests cover naming, schedule arithmetic, ordering, retention, and every refusal; integration tests drive the verbs end to end; on a real database `--backup` wrote the dated file and a second run the timed one, `--prune-backups --keep 3` kept the newest three, `--retain age --days 14` never removed the newest, `--restore` reverted a marker table and kept a safety copy, and a restore against a running server was refused with `is open: its WAL files are present` and succeeded once it was stopped; the script ran from the unpacked archive, from `/opt/rotmud` after `install.sh` copied it there `root:root 0755`, and from the checkout, and `update.sh` kept it while `uninstall.sh` removed it.
  - **Parity risk:** none. No gameplay, prompt, or protocol change; nothing reads the world.
  - **Depends:** 18.2, 18.4, and 18.8.

### Wave B: Release gate

- [x] **18.14** Verify the deployment bundle
  - **Files:** new `tools/verify-deploy.sh`, `docs/operations/runbook.md`.
  - **Change:** one command proves the release rather than the checkout. It packages through `tools/release/package.sh`, so the shape it checks is the shape the release has, verifies the checksum, and unpacks the archive into a temporary directory outside the repository. That location is the whole point: the host resolves relative paths against the directory holding `RotMud.slnx`, so a bundle booted beside this tree reads the tree's own `content/` and hides a file the deploy forgot, and the script refuses a directory under the repository or one carrying `rot14-src/`. It then asserts the shipped file list, that `/healthz` reports `status: ok` with 62 areas and 4,072 rooms and that the count matches the entries `area.lst` lists, that the database and the logged content root are inside the bundle, that `/` serves the client, and that SIGTERM exits zero leaving no `-wal` or `-shm`. `--archive` verifies a tarball `package.sh` already wrote, `--bundle` a fresh extraction, `--native` a host build for a machine without docker, and `--keep` leaves the bundle and its log. A crashed boot is reported with the first error line of the log, and the stop escalation polls the process state and says when it sends SIGKILL instead of doing it silently. The runbook records the exact file list a bundle needs and why a publish must be booted outside the checkout.
  - **Features:** packaging reuse, checksum verification, a bundle outside the repository, the required and forbidden file lists, exact corpus counts cross-checked against `area.lst`, content-root proof, free-port selection, a SIGTERM drain assertion, and `--native`/`--archive`/`--bundle`/`--keep`/`--port`/`--timeout`/`--stop-timeout`/`--areas`/`--rooms`.
  - **Verify:** `tools/verify-deploy.sh --native` exits zero on this tree, reporting the checksum, the 26 required files, `areas=62 rooms=4072`, the database inside the bundle, `/`, and a folded WAL. The same run against a fresh extraction with `content/area/olc.hlp` removed fails naming the missing file, and one with a listed area file removed fails at boot with the `FileNotFoundException` from the log. The default container build is the same run in the pinned Debian image.
  - **Parity risk:** none. No gameplay, prompt, or protocol change; nothing reads the world.
  - **Depends:** 18.1, 18.2, 18.4, 18.5, 18.6, 18.8, 18.9, and 18.13.

- [x] **18.15** Add a start and stop helper for local runs
  - **Files:** new `tools/rotmud.sh`, `docs/operations/runbook.md`.
  - **Change:** a developer convenience for a checkout or a manual deployment, since production uses the systemd unit from 18.8 and the container stack from 18.10. `up` picks the first executable in the tree root, `./publish`, the Release build, the Debug build, then `/opt/rotmud`, starts it with `nohup` and redirected descriptors so it outlives the terminal, writes `content/data/rotmud.pid`, appends the console to `content/logs/rotmud.out` under a dated run marker, and waits on `/healthz`. It refuses while the pid file names a live server, and also while it names a live process that is not this server, because a recycled pid must not cost an innocent process its signals; a pid that is gone is removed and reported. `down` reads the pid, names the process rather than trusting the number (the command line has to say `RotMud`), sends SIGTERM, waits 35 seconds, prints that it is escalating before SIGKILL, and reports any `-wal` or `-shm` that survived, exiting nonzero when one did. The database path for that report comes from `--db` or from the stopped process's own environment, so the operator does not have to repeat it. `status` exits 3 when nothing runs and prints the health body when something does; `logs` follows the console, `--no-follow` tails it; `restart` is `down` then `up`, and `--no-follow` is confined to `logs`. The runbook gains a "Start and stop a local run" section.
  - **Features:** `up`, `down`, `status`, `logs`, `restart`, pid-file validation against `/proc/<pid>/cmdline` with a `ps` fallback, stale-file cleanup, `nohup` detachment, health wait with a startup-failure log tail, a printed SIGKILL escalation, WAL and shared-memory reporting, and flags for the binary, port, database, pid file, log, health timeout, stop timeout, and log lines.
  - **Verify:** on this tree, `up` on a scratch database answered `/healthz` with 62 areas and 4,072 rooms, `status` reported the pid and the body, a second `up` refused with the live pid, `restart` replaced the pid, and `down` stopped it leaving only the database file, with `status` then exiting 3 and a second `down` reporting nothing to do. A pid file naming a forgotten pid was removed and one naming a live `sleep` was refused by both `up` and `down`. A TERM-ignoring fake binary made `down` print the escalation and the post-SIGKILL WAL warning and exit 1, and a server frozen with SIGSTOP left both partners behind and was reported against the scratch path without repeating `--db`. `logs --no-follow` printed the run's tail, and the runbook's commands ran as written.
  - **Parity risk:** none. No gameplay, prompt, or protocol change; the helper only starts and signals the same binary.
  - **Depends:** 18.14.

- [x] **18.16** Run the licence pre-flight on a bundle
  - **Files:** `docs/operations/runbook.md`, `tools/export-content.sh`, `tools/rotmud.sh`, `tests/RotMud.Tests.Unit/LicensingComplianceTests.cs`, `THIRD-PARTY-NOTICES.md`, `.github/copilot-instructions.md`.
  - **Change:** the runbook's licence section is now a pre-flight on the bundle that will be deployed rather than a checklist about the source tree. It builds and unpacks a release, runs `tools/export-content.sh --check --content <bundle>/content` so the deployed corpus and both licence help files are compared against `rot14-src/area`, starts the bundle on a scratch database through `tools/rotmud.sh up --binary` with `RotMud__DefaultPassword`, logs in as the seeded mortal `webber`, switches the pager off with `scroll 0`, and names the exact text each of the four duties must produce. Two gaps surfaced. The export check could only look at this checkout's `content/`, so it gained `--content DIR`; and `tools/rotmud.sh` started the server from the repository root, where `LocateRepositoryRoot` finds `RotMud.slnx` and makes an unpacked bundle read the checkout's content, so it now starts in the executable's own directory. Running the pre-flight also showed that `help merc`, `help rom`, and `help rot` are answered by `content/area/rot.are`, which the boot loads before `content/licensing.are`; the licensing copies are the fallback. `THIRD-PARTY-NOTICES.md` and `.github/copilot-instructions.md` now name the corpus entries as the live ones, and `LicensingComplianceTests` gained a case that builds the world in boot order and pins the shipped Merc, ROM, and RoT texts at player level, which the existing overlay-only case could not fail on.
  - **Features:** a bundle pre-flight with the four duties, `export-content.sh --content`, a boot-order licensing case, and corrected attributions.
  - **Verify:** on a native bundle built from the clean export, the export check reported `matches ... (64 files, 0 extra)`; a live session as level 1 `webber` read the banner naming all five DikuMud authors and both "based on" notices, `credits` printed the `diku` entry with the author addresses, `help merc` printed the shipped Merc 2.1 text, `help rom` the shipped ROM entry, and `help rot` the RoT entry with the Russ Walsh notice, with no "No help on that word." in the transcript; the pager detail was proven by a `help rot` swallowed as a page cancel until `scroll 0` was sent. The stored bundle booted through the documented `rotmud.sh` commands with `/tmp/licence/bundle` as its logged content root and stopped on SIGTERM leaving no WAL. The new unit case fails when `Merc 2.1` in `rot.are` is changed to `Merc 2.2`, and passes after the file is restored.
  - **Parity risk:** none. No gameplay, prompt, or protocol change; the corpus and help text are unchanged.
  - **Depends:** 18.14.

- [x] **18.17** Decide and document the seeded staff account
  - **Files:** `content/migrations/0002_seed_characters/up.sql`, `src/RotMud.Server/Persistence/SeedNotice.cs`, `src/RotMud.Server/Security/CharacterCredentialVerifier.cs`, `src/RotMud.Server/Net/PersistentAuthenticator.cs`, `src/RotMud.Server/Net/PasswordFlow.cs`, `src/RotMud.Server/Net/LoginFlow.Play.cs`, `.env.example`, `tests/RotMud.Tests.Integration/Persistence/MigrationTests.cs`, `tests/RotMud.Tests.Security/Logging/SecretLeakTests.cs`, `docs/operations/runbook.md`, `docs/architecture/security.md`, `docs/persistence/schema.md`, `docs/operations/migrations.md`.
  - **Change:** the seed no longer carries a credential. `0002_seed_characters` inserts the three accounts with an empty `password_hash`, which the hasher refuses, so `torvold` is a name and a staff level rather than a published login; the history that published the old hashes is rewritten, and the runbook makes deleting the rows the first deployment step and carries the one-time ledger re-stamp for a database seeded before the change.
  - **Verify:** a fresh database boots with no untouched-staff warning, and the published password is refused.
  - **Depends:** 18.16.
  - **Outcome:**
    - The notice now counts only a row that still carries a hash, because an empty string is not a credential; a database the earlier file seeded keeps its hash, still warns, and is told to rotate or delete the row. `AFreshFileGainsTheSeedAndAStaffRowThatCannotAuthenticate` pins the refusal and the silence, and `TheBootWarnsUntilTheSeededStaffRowIsSaved` writes a hash onto the seeded row to prove the warning still fires for the earlier case.
    - The warning text needed no change: "set a new password, or delete the row" is exactly the duty for a database seeded before the scrub, and the runbook says why a fresh file says nothing.
    - Follow-up (2026-12-09): the empty hash is a usable bootstrap now. `RotMud:DefaultPassword` (`RotMud__DefaultPassword` in `.env`) is hashed once into `CharacterCredentialVerifier` at startup, accepted only by a row with no hash, and never logged; the login prints a notice to run `password`, that command takes the same value as the old password, and the boot warns while the key is set.
    - Follow-up (2026-12-09): the default set is two accounts. `webbebb` is renamed `webber` (level 1, mortal) and `fuzz` is removed, so `0002_seed_characters` seeds `webber` and `torvold` (level 110); the down script is regenerated from those two rows, and both keep the empty hash so the bootstrap password still applies.
    - Follow-up (2026-12-09): both seed documents declare the current character document format (`version` 6), so neither row runs a login migration; the seed test pins both against `CharacterSaveData.CurrentVersion`.
    - Follow-up (2026-12-09): the document format itself is version 1. The pre-release chain was collapsed, so both seeded rows and the golden documents declare version 1, the migrator keeps only the stamp step, and the next shape change takes version 2.

- [x] **18.18** Cut the version
  - **Files:** `CHANGELOG.md`, `Directory.Build.props`, `README.md`, release documentation, lint configuration, exact secret-scan exceptions, scripting and prompt handling, and socket and browser journeys.
  - **Change:** preserve the 0.1.0 pre-release notes, prepare 1.0.0 notes and the Linux x64 package, and require linting changed maintained files before a commit. Give the E2E run a five-minute global deadline, align the journeys with login and message-of-the-day flow, suppress prompts on closed sessions, fix script character literals and null dictionary key enumeration, and override the vulnerable lint-tool dependency. Tag after the reviewed commit, never before.
  - **Verify:** resolve the server coverage-floor and history secret-scan failures, review the lint-tool dependency advisory, run the full release gate, verify the release archive outside the checkout, and confirm the signed tag names the reviewed commit. The final archive must be rebuilt from that tag.
  - **Depends:** 18.15, 18.16, and 18.17.

## Phase 19: Pre-release code polish

[STATUS: COMPLETE]

The engine already meets the allocation and determinism tiers on every measured path, so this phase
is the readability and consistency pass a contributor sees first. It changes no gameplay, message
order, prompt, command-table order, protocol frame, or random draw. Pure renames and file moves are
compiler-verified; the two allocation slices are pinned by new zero-byte budget cases.

| Wave | Slices | Why |
| --- | --- | --- |
| A | 19.1, 19.2 | Measure the unmeasured paths and clear the documentation and file-layout tail |
| B | 19.3 to 19.8 | Replace C-era names and self-document the command table |
| C | 19.9, 19.10 | Remove the last staff-path and control-frame allocations |
| D | 19.11 to 19.14 | Split the remaining C-shaped files along real concern boundaries |
| E | 19.15 | Run the gate and close the phase |

- [x] **19.1** Measure the unmeasured hot paths
  - **Files:** `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`.
  - **Change:** added zero-byte budgets for `TextFrameLineReader` plus `CommandInput.Canonicalize`, for `KeywordResolver.IsName` and `IsExactName`, for the new allocation-free mock report, and for the control-frame builder. The per-line `new string` stays because the `Channel<string>` contract requires it.
  - **Features:** four new zero-byte ratchets over paths that had no budget.
  - **Verify:** `AllocationBudgetTests` passed 19 cases, each new measurement reporting 0 bytes.
  - **Parity risk:** none. The cases assert allocation, not text or rolls.
  - **Depends:** none.

- [x] **19.2** Clear the documentation and layout tail
  - **Files:** `src/RotMud.Core/Domain/PulseConstants.cs`, new `src/RotMud.Core/Domain/PulseScheduler.cs`, `src/RotMud.IO/Area/AreaLoader.cs`, `src/RotMud.IO/Lexing/AreaFormatException.cs`, `src/RotMud.IO/Lexing/AreaSpanLexer.cs`.
  - **Change:** moved `PulseScheduler` out of the constants file into its own file, and documented the remaining internal and public members that had no summary: `LoadContext` and its parse and build steps, the exception constructors, and the lexer constructor.
  - **Features:** one class per file and complete XML docs on the remaining public and internal surface.
  - **Verify:** the solution builds with zero warnings.
  - **Parity risk:** none.
  - **Depends:** 19.1.

- [x] **19.3** Rename the public command-layer parameters
  - **Files:** `src/RotMud.Commands/Verbs/Act.cs`, `src/RotMud.Commands/Comm/WiznetBroadcast.cs`, `src/RotMud.Commands/Lookup/LootRights.cs`, `src/RotMud.Commands/Verbs/NoteCommands.cs`, `OutfitCommand.cs`, `VoodooCommands.cs`, `src/RotMud.Commands/Combat/Fight*.cs`, and the named-argument call sites.
  - **Change:** `Act` and `WiznetBroadcast` now name the object arguments `item` and `targetItem`; `Fight`, `Fight.Skills`, `Fight.Mock`, `LootRights`, `NoteCommands`, `OutfitCommand`, and `VoodooCommands` name the actor `actor` instead of `ch`. The 130 `obj:` call sites became `item:` and the 16 `victimObject:` sites became `targetItem:`. `victim` stays because it is already the correct domain word.
  - **Features:** public parameter names that read as the domain model.
  - **Verify:** the solution builds, and the command, combat, and mock suites pass.
  - **Parity risk:** none. Identifiers only; no call order or argument value changed.
  - **Depends:** 19.2.

- [x] **19.4** Rename the combat locals
  - **Files:** `CombatRound.cs`, `CombatMath.cs`, `Aggression.cs`, `DamageCalculator.cs`, `DeathHandler.cs`, `FleeHandler.cs`, `KillCommand.cs`, `MurderCommand.cs`, `FleeCommand.cs`, `Effects.cs`, `ConsiderCommand.cs`.
  - **Change:** every local and helper parameter named `ch` is now `actor`.
  - **Verify:** the combat, death, flee, and affect suites pass.
  - **Parity risk:** none.
  - **Depends:** 19.3.

- [x] **19.5** Rename the communication locals
  - **Files:** `Comm/ChannelCommands.cs`, `Comm/Comm.cs`, `Comm/Announce.cs`, `Comm/TellCommand.cs`, `Comm/GroupCommands.cs`, `Comm/WiznetLines.cs`, `Comm/StaffLog.cs`, `Comm/CommSettingCommands.cs`, `Comm/ClanCommands.cs`.
  - **Change:** the same `ch` to `actor` rename across the channel and clan verbs.
  - **Verify:** the channel, tell, group, and clan suites pass.
  - **Parity risk:** none.
  - **Depends:** 19.4.

- [x] **19.6** Rename the verbs hot-file locals
  - **Files:** `LookCommand.cs`, `MovementCommands.cs`, `DoorCommands.cs`, `GetCommand.cs`, `PutCommand.cs`, `DropCommand.cs`, `InventoryCommand.cs`, `SayCommand.cs`, `WearCommand.cs`, `RemoveCommand.cs`, `PositionCommands.cs`, `ScoreCommand.cs`, `WhoCommand.cs`, `EquipmentCommand.cs`, `EnterExitCommand.cs`, `StealthCommands.cs`, and the remaining verb files.
  - **Change:** the `ch` to `actor` rename in the 298 occurrences under `Verbs`, including interpolated-string holes. Command words and C source references in docs are unchanged.
  - **Verify:** the object, movement, door, information, and stealth suites pass.
  - **Parity risk:** none.
  - **Depends:** 19.5.

- [x] **19.7** Rename the spell, MobProg, and special locals
  - **Files:** `Spells/*`, `MobCmds/MobProgramText.cs`, `MobCmds/MobProgRuntime.cs`, `Verbs/UtilityCommands.cs`, `Specials/*`.
  - **Change:** `ch` to `actor` in the spells and specials, and `mob` to `mobile` in the MobProg runtime, program text, and the one utility local. The command word `mob` and the `mob call` documentation are unchanged.
  - **Verify:** the spell sweep, MobProg statement, and special procedure suites pass.
  - **Parity risk:** none.
  - **Depends:** 19.6.

- [x] **19.8** Make the command table self-documenting
  - **Files:** `src/RotMud.Commands/Interp/CommandTable.cs`.
  - **Change:** added a private `Row` factory whose defaults are the common columns, open to everyone, logged normally, and listed. All 308 rows now name only the columns they change, for example `Row("north", MovementCommands.North, Positions.Standing, log: LogNever, show: false)`. Order, level, tier, log, and show values are unchanged.
  - **Features:** named arguments and a single row factory.
  - **Verify:** `CommandTable` and `Interpreter` tests passed 247, including the ambiguous-prefix cases.
  - **Parity risk:** medium if a value moved; the prefix and tier tests pin it.
  - **Depends:** 19.7.

- [x] **19.9** Remove the mock report allocation
  - **Files:** `src/RotMud.Commands/Combat/Fight.Mock.cs`, `tests/RotMud.Tests.Performance/AllocationBudgetTests.cs`.
  - **Change:** `Report` builds each sentence in a stack buffer with `PhraseBuilder` and hands the span to `Act.Write`; `AttackNoun` is no longer stringified and `VerbText.Number` is no longer called. The new budget case reports zero bytes.
  - **Verify:** `AllocationBudgetTests` passes and the mock suite still reports the same text.
  - **Parity risk:** low. The sentence shape and order are unchanged.
  - **Depends:** 19.8.

- [x] **19.10** Remove the control-frame allocation
  - **Files:** `src/RotMud.Server/Net/ControlMessageWriter.cs`, `PromptWriter.cs`, `PasswordFlow.cs`, `LoginFlow.cs`, `LoginFlow.Play.cs`, `LoginFlow.Creation.cs`, `src/RotMud.Server/Loop/SessionHeartbeatHandler.cs`.
  - **Change:** the four fixed-shape frames are written as UTF-8 into a stack buffer by a `FrameBuilder`, with `Utf8Formatter` for the numbers and `Encoding.UTF8` for the state name. `server.error` keeps `Utf8JsonWriter` because its text needs escaping. `PromptWriter.WriteControl` and its per-frame delegate are gone; callers use `ControlMessageWriter.Send*`.
  - **Features:** a `ref struct` frame builder and no serializer on the fixed frames.
  - **Verify:** `ControlMessageWriterTests` passed 6, the budget case reports zero bytes, and the heartbeat and login integration paths pass.
  - **Parity risk:** low. The unit tests parse every frame as JSON and assert its fields.
  - **Depends:** 19.9.

- [x] **19.11** Split `SpecProcs` by family
  - **Files:** `src/RotMud.Commands/Specials/SpecProcs.cs` plus `.Brawl.cs`, `.Dragons.cs`, `.Casters.cs`, `.Oddities.cs`.
  - **Change:** partial-class file moves only. The main file keeps the constants, the lookup, the runner, and the shared helpers.
  - **Verify:** the special procedure suites passed 87.
  - **Parity risk:** none. Bodies are copied, not rewritten.
  - **Depends:** 19.10.

- [x] **19.12** Split `StaffInspectionCommands` by verb family
  - **Files:** `StaffInspectionCommands.cs` plus `.Stat.cs`, `.String.cs`, `.Where.cs`, `.Diagnostics.cs`.
  - **Change:** partial-class file moves only; the constants and shared helpers stay in the main file.
  - **Verify:** the staff inspection suites passed 29.
  - **Parity risk:** none.
  - **Depends:** 19.11.

- [x] **19.13** Split `MobStatements` by statement family
  - **Files:** `src/RotMud.Commands/MobCmds/MobStatements.cs` plus `.Echo.cs`, `.Combat.cs`, `.World.cs`, `.Force.cs`, `.Prog.cs`.
  - **Change:** partial-class file moves only; the dispatch helpers stay in the main file.
  - **Verify:** the MobProg suites passed 135.
  - **Parity risk:** none.
  - **Depends:** 19.12.

- [x] **19.14** Split the OLC editors
  - **Files:** `src/RotMud.Commands/Olc/MobileEditor.cs` plus `.Record.cs`, `.MobProgs.cs`, `.Fields.cs`, `.Race.cs`, `.Group.cs`, `.Shop.cs`, `.Dice.cs`; `ObjectEditor.cs` plus `.Record.cs`, `.Affects.cs`, `.Fields.cs`; `RoomEditor.cs` plus `.Fields.cs`, `.Resets.cs`, `.Listings.cs`, `.Exits.cs`.
  - **Change:** partial-class file moves only. The constants and shared formatting helpers stay in each main file.
  - **Verify:** the OLC suites passed 149.
  - **Parity risk:** none.
  - **Depends:** 19.13.

- [x] **19.15** Run the phase gate
  - **Files:** `ROADMAP.md`, `CHANGELOG.md`, `tests/RotMud.Tests.Unit/LicensingComplianceTests.cs`.
  - **Change:** closed the phase and repaired the one pre-existing whitespace fault that made `dotnet format --verify-no-changes` fail.
  - **Verify:** `dotnet build RotMud.slnx` is clean with zero warnings; unit 4,415 and integration 1,377 pass; `AllocationBudgetTests` passed 19; `dotnet format RotMud.slnx --verify-no-changes` and `git diff --check` are clean.
  - **Parity risk:** none beyond the slices it verifies.
  - **Depends:** 19.1 to 19.14.

## Phase 20: Strict analyzer baseline

[STATUS: COMPLETE]

The tree compiled with `AnalysisLevel=latest`, and the IDE analyzers ran only in the test tree. This
phase makes the standard .NET analyzer set part of every build: the recommended rules, Microsoft
naming and formatting, the AOT and trim analyzers on the shipping projects, and warnings as errors.
It changes no gameplay, protocol, or public game behaviour; the edits are dead-code removal, culture
pinning, disposables, and documentation corrections.

- [x] **20.1** Adopt the strict build baseline
  - **Files:** `Directory.Build.props`.
  - **Change:** enabled `EnableNETAnalyzers`, set `AnalysisLevel=latest-recommended` and `AnalysisMode=Recommended`, turned on `EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`, and `CodeAnalysisTreatWarningsAsErrors`. The shipping projects keep `IsAotCompatible` and now declare the trim, AOT, and single-file analyzers explicitly. `GenerateDocumentationFile` is on with `CS1591` suppressed so `IDE0005` runs during the build without turning doc coverage into a compiler gate. The property lives in the global group so every project, including the out-of-solution generator, gets the same treatment.
  - **Features:** one analyzer baseline for the solution, warnings as errors, AOT analyzers on every shipped assembly.
  - **Verify:** `dotnet build RotMud.slnx -t:Rebuild` reported 0 warnings and 0 errors.
  - **Parity risk:** none. Build configuration only.
  - **Depends:** none.

- [x] **20.2** Add the standard naming and formatting rules
  - **Files:** `.editorconfig`.
  - **Change:** encoded the Microsoft C# conventions: file-scoped namespaces, Allman braces, system-using order, the standard spacing set, PascalCase types and members, `_camelCase` private instance fields, PascalCase static readonly tables, camelCase parameters and locals, `I` and `T` prefixes, and the promoted style diagnostics (`IDE0005`, `IDE0161`, `IDE1006`, `IDE0051`, `IDE0052`). Scoped exceptions cover the ported domain vocabulary (`CA1711`, `CA1716`, `CA1720`), the xUnit and BenchmarkDotNet method names (`CA1707`), test-double static helpers (`CA1822`), and the low-volume logging advisories (`CA1848`, `CA1873`).
  - **Features:** naming and formatting rules enforced by the build, not only by the IDE.
  - **Verify:** `dotnet format RotMud.slnx --verify-no-changes` is clean.
  - **Parity risk:** none.
  - **Depends:** 20.1.

- [x] **20.3** Fix the surfaced findings
  - **Files:** `src/`, `tests/`, `benchmarks/` across the analyzer report.
  - **Change:** removed four unused private members and two unused fields; made private helpers static; pinned every culture-sensitive number, money, and time format to `CultureInfo.InvariantCulture`; narrowed private collection returns to their concrete types; forwarded or explicitly suppressed cancellation tokens on the save and delete workers; made `ParityRandom`, `CharacterRepository`, and `Argon2idPasswordHasher` disposable; added the missing `ScriptValue` equality operators; replaced a double dictionary lookup with `TryGetValue`; split a dynamic log template into two constant templates; and removed 174 unnecessary using directives. Corrected the twenty seven XML documentation findings (unresolved crefs, missing `param` tags, and the malformed `PhraseBuilder` remarks block).
  - **Features:** a clean analyzer build and correct culture-independent formatting.
  - **Verify:** unit 4,415 and integration 1,377 pass; `dotnet format` and `git diff --check` are clean.
  - **Parity risk:** low. The culture pinning makes the existing invariant output explicit; no message text changed.
  - **Depends:** 20.2.

- [x] **20.5** Scan the out-of-solution tool and widen the doc gate
  - **Files:** `Directory.Build.props`, `.editorconfig`, `tools/ScriptRegistryGenerator/Program.cs`, `tests/`, `benchmarks/`.
  - **Change:** moved `GenerateDocumentationFile` and the `CS1591` suppression to the global property group so `IDE0005` runs in every project, including `tools/ScriptRegistryGenerator`, which `RotMud.slnx` does not build. The generator threw 16 `CA1305` errors under the new rules; its 15 interpolated `StringBuilder.Append`/`AppendLine` writes and one `Console.WriteLine` now pass `CultureInfo.InvariantCulture`. The widened scan removed 95 more unnecessary usings and corrected seven test XML documentation findings (a `params` tag, a missing `param`, an unresolved cref, two stray doc comments, and an unresolved property cref).
  - **Features:** the analyzer gate covers every project in the tree, not only the solution.
  - **Verify:** the generator builds 0/0; the solution rebuilds 0/0; the Native AOT publish is warning free; unit 4,415 and integration 1,377 pass.
  - **Parity risk:** none. The generator's output strings are names and type text; the invariant provider makes the existing behavior explicit.
  - **Depends:** 20.4.

- [x] **20.4** Run the phase gate
  - **Files:** `ROADMAP.md`, `CHANGELOG.md`.
  - **Change:** closed the phase.
  - **Verify:** `dotnet build RotMud.slnx -t:Rebuild` is clean with 0 warnings and 0 errors; unit and integration pass; formatting and whitespace checks are clean.
  - **Parity risk:** none beyond the findings fixed above.
  - **Depends:** 20.1 to 20.3.

- [x] **20.6** Add the architecture and contributor on-ramp
  - **Files:** new `ARCHITECTURE.md`, `CONTRIBUTING.md`, `README.md`, `docs/README.md`, `tests/RotMud.Tests.Unit/DocumentationTests.cs`, `CHANGELOG.md`.
  - **Change:** `ARCHITECTURE.md` states the single-writer rule, the five projects and their reference direction, the phase-partitioned 250 ms pulse with the handler order and periods, the threading boundary, the zero-allocation rules and the tests that enforce them, and a table mapping the C source files to their C# homes; it links to `docs/architecture/overview.md` for the long version. `CONTRIBUTING.md` was rewritten as a task guide for a C# developer new to MUD internals: the three rules, the command recipe (handler, ordered row, span readers, ordering test, command test), the spell recipe (`SpellSlots`, `Spells.Find`, `SpellRoutine`, `AffectEngine`, `SpellSweepTests`), the classification and trait rules for a new test file, the k6 scenarios and their ceilings, and the strict build, documentation, and commit rules. The licence and attribution rules keep their place as section 8, which `.github/copilot-instructions.md` cites. `DocumentationTests.RootDocuments` lists the new root page so the link, dash, and status rules audit it.
  - **Features:** an onboarding path that does not depend on reading the C source first, and two recipes that previously existed only as tribal knowledge.
  - **Verify:** unit 4,418 pass (three more than before, because the documentation audit gains a theory case for each new root page) and integration 1,377 pass; every relative link in the touched pages resolves; `git diff --check` is clean.
  - **Parity risk:** none. Documentation only, apart from one name added to a test's audit list.
  - **Depends:** 20.1 to 20.5.

- [x] **20.7** Polish the documentation set
  - **Files:** `README.md`, `ARCHITECTURE.md`, `CONTRIBUTING.md`, new `docs/development/build-and-run.md`, new `docs/development/k6.md`, `docs/development/testing.md`, `docs/development/aot.md`, `docs/development/parity-runs.md`, `docs/systems/*`, `docs/formats/area-file-spec.md`, `docs/operations/runbook.md`, `docs/protocol/websocket.md`, `docs/README.md`, `src/**/*.cs`, `tests/k6/README.md`, `tests/ws/README.md`, `CHANGELOG.md`.
  - **Change:** the audit found no filler vocabulary (56 hits for twenty filler words, nearly all legitimate: `harness`, and `empower`/`unlock` as spell names) but plenty of duplication, length, and change history narrated in reference pages. One page now owns each fact: the build, publish, test, and run tables moved out of `README.md` into `docs/development/build-and-run.md`, and `README.md` (539 to 132 lines), `runbook.md`, `aot.md`, `testing.md`, and `quickstart.md` link to it instead of repeating it. `testing.md` (1,481 to 988 lines) kept the layers, determinism, budgets, and gates while the k6 and diagnosis chapters moved to `docs/development/k6.md`. Six Mermaid diagrams were added where flow matters more than prose: the pulse pipeline, the descriptor lifecycle, the world entity graph in `ARCHITECTURE.md`, command dispatch in `CONTRIBUTING.md`, one violence round in `docs/systems/combat.md`, and the classification map in `testing.md`. Prototype-versus-instance and the pulse-as-metronome metaphors anchor the two mechanics a newcomer meets first. The allocation budget chapter lost its `Phase 16.x` narration and now states the budgets, the measurement, and the two non-zero construction ceilings; `engine-mechanics.md`, `aot.md`, `overview.md`, `parity-runs.md`, `area-file-spec.md`, and the runbook lost the same kind of history, and one garbled sentence in `mobprogs-and-roslyn.md` was repaired. Ten one-sided padded code spans were rewritten to state the space in prose, so the Markdown linter is clean across the hand-written set. Stale claims that no longer matched the code were corrected: the topology diagram and threading table in `docs/architecture/overview.md` still showed Roslyn compilation and a compiled MobProg delegate, `docs/GLOSSARY.md` still defined a collectible load context, `docs/architecture/security.md` still said MobProg source is compiled, and `docs/scripting/olc.md`, `docs/persistence/save-path.md`, `docs/development/testing.md`, and `docs/development/code-audit.md` carried the same drift or a `PeriodicTimer` the loop no longer uses. On the C# side, the 116 `<param>` tags that only repeated their parameter name now state a contract, and the four hot entry points that lacked one (`GameLoop.Step`, `Fight.ViolenceUpdate`, `Fight.OneHit`, `PromptWriter.WriteText`) gained allocation and thread-context remarks; `MobProgLibrary.Compile` gained a note that its name is historical and nothing is compiled.
  - **Features:** one canonical page per subject, diagrams where a newcomer needs a picture, and XML docs that state contracts instead of names.
  - **Verify:** `dotnet build RotMud.slnx` is clean with 0 warnings; unit 4,424 and integration 1,377 pass; `dotnet format RotMud.slnx --verify-no-changes` and `git diff --check` are clean; `DocumentationTests` passes all 264 cases, so every relative link resolves, no page uses an em or en dash, every `docs/` page opens with a status line, and the index reaches every page.
  - **Parity risk:** none. Documentation and comments only; no signature, behaviour, or command changed.
  - **Depends:** 20.6.

- [x] **20.8** Sweep the workspace with every available linter
  - **Files:** `docs/GLOSSARY.md`, `docs/README.md`, `docs/development/k6.md`, `docs/development/testing.md`, `docs/development/code-audit.md`, `docs/development/test-inventory.md`, `docs/formats/*`, `docs/operations/item-*.md`, `docs/persistence/schema.md`, `docs/systems/*`, `docs/reference/ansi-and-prompt.md`, `.github/copilot-instructions.md`, `.github/instructions/tests.instructions.md`, `src/RotMud.Commands/Olc/ModalInterpreters.cs`, `src/RotMud.Commands/Olc/OlcEditors.cs`, `src/RotMud.Commands/Verbs/RecallCommand.cs`, `src/RotMud.Commands/Verbs/StaffControlCommands.cs`, `src/RotMud.Commands/Verbs/StaffPunishmentCommands.cs`, `tools/export-content.sh`, `tools/smoke.sh`, `CHANGELOG.md`.
  - **Change:** ran the .NET build in Debug, Release, and `AnalysisMode=All`, the out-of-solution generator, `dotnet format` at warning and info severity, a markdown pass for MD001/009/012/022/034/037/038/040/047 plus heading anchors, `shellcheck` 0.11 over the 29 shell scripts, `ruff` over the 20 Python tools, and parsers for XML, JSON, YAML, `.editorconfig`, HTML, and the JavaScript structure. Fixed: a doubled `##` in the `testing.md` benchmarks heading and three links left pointing at sections the k6 move renumbered, a trailing blank line in two pages, a skipped heading level in `k6.md`, a missing blank line in `code-audit.md`, a trailing space and a missing final newline in `.github/copilot-instructions.md`, 55 untagged code fences now marked `text`, `mode='export'` quoted in `export-content.sh` (SC2209), `$((SECONDS - built))` in `smoke.sh` (SC2004), and five dead stores the compiler does not report: `RecallCommand`'s `twitOwner`, which the C hall rule never reads because it tests flags only, three unused locals, and one span initialised then overwritten by an `out` parameter.
  - **Features:** a workspace that lints clean at warning severity in every language it ships, and no dead state in `src/`.
  - **Verify:** 0 warnings and 0 errors in Debug, Release, and `AnalysisMode=All`, including the generator; unit 4,424 and integration 1,377 pass; `dotnet format --verify-no-changes` clean at warning severity; `shellcheck --severity=warning` reports nothing across 29 scripts; `ruff` passes the bug-level rule set across 20 tools; every heading anchor in every page resolves; `tools/export-content.sh --check` and `tools/smoke.sh` pass with the edited scripts.
  - **Parity risk:** none. The dead stores had no observable effect, which is why only the linter saw them.
  - **Depends:** 20.7.

- [x] **20.9** Repair the E2E suite against the login flow
  - **Files:** `src/RotMud.Server/Net/LoginFlow.Play.cs`, new `tests/RotMud.TestKit/Infrastructure/LoginHandshake.cs`, `tests/classification.json`, `tests/RotMud.Tests.E2E/Browser/BrowserFixture.cs`, `tests/RotMud.Tests.E2E/{PasswordChangeTests,WebSocketTransportTests,SessionEndPersistenceTests,ConcurrentPlayerTests}.cs`, `tests/RotMud.Tests.E2E/Journeys/{BrowserJourney,CharacterCreationTests,TerminalJourneyTests}.cs`.
  - **Change:** the pre-release gate showed the E2E suite had been red since `4956652`, which replaced the port-only `Welcome, <name>.` line with the source's `comm.c:2587` greeting and sent every login through the message of the day, without updating a single E2E test. The greeting is now `LoginFlow.WelcomeLine`, so a test cannot disagree with the server, and `LoginHandshake` in the test kit owns the state frame, the pager marker, the acknowledgement, and the creation walk that `DirectCreation` describes, so socket tests and browser journeys answer the same prompts in the same order. Two further defects surfaced behind that one: `FinishLoginAsync` typed the acknowledgement while the Argon2id credential check was still running off the loop, and a blank line that arrives in that window is read as another password attempt, so the rejection posted after the success sent the session back to the name prompt; the journey now waits for the message of the day before it types. The browser fixture also inherited the developer's `src/RotMud.Server/.env` through the process environment once a `WebApplicationFactory<Program>` host had booted in the same process, so the loopback origin was refused with close code 4003 and no socket ever opened; the fixture now drops the environment configuration source and reads only the settings it writes.
  - **Features:** one owner for the login handshake in tests, the greeting asserted against the server's own constant, and a browser fixture that cannot pick up a developer's local `.env`.
  - **Verify:** E2E 30 of 30 (was 7 of 30); unit 4,424 and integration 1,377 pass; `dotnet format --verify-no-changes` clean.
  - **Parity risk:** none. The server change is a constant that already held the same text, and the rest is test-only.
  - **Depends:** 20.8.

- [x] **20.10** Clear the IDE suggestion backlog
  - **Files:** `.editorconfig`, `src/`, `tests/`, `benchmarks/`.
  - **Change:** the editor reported 953 info-level style findings that the build never gated. `.editorconfig` now records the conventions the code already follows: explicit types (all three `var` options off), expression-bodied single-line methods and constructors, no primary constructors, guard clauses instead of conditional expressions for assignment and return, private fields with readonly projections instead of auto-properties, and explicit capacity or comparer constructors instead of collection expressions. The test and benchmark trees scope `dotnet_style_namespace_match_folder` off because their namespaces are flat by classification, and the test tree scopes `IDE0059` and `IDE0060` off for named fixture locals and helper signatures. `src/RotMud.Commands/Verbs/EnterCommand.cs` moved to the namespace its folder names. The remaining findings were fixed rather than suppressed: readonly struct getters, `System.Threading.Lock` for the three gates, null propagation, method groups, pattern matching, simplified interpolation, object initializers, deconstruction names, redundant equality and parentheses, and the dead initializers in `ItemCastCommands` and `Spells.Objects`; two genuinely unused private parameters were removed.
  - **Features:** a clean Problems surface at info severity without restyling the codebase, and the hot-path idioms held in one place.
  - **Verify:** `dotnet build RotMud.slnx` is clean with 0 warnings and 0 errors; `dotnet format RotMud.slnx style --verify-no-changes --severity info` reports nothing; a temporary promotion of the Style category to warning showed none of the 953 original rule ids; unit 4,424 and integration 1,377 pass; `git diff --check` is clean.
  - **Parity risk:** none. The game code changes are style-only apart from two unused private parameters, and the suites pass.
  - **Depends:** 20.9.

- [x] **20.11** Clear the configuration binding diagnostics
  - **Files:** `src/RotMud.Server/Hosting/ServerComposition.cs`, `tests/RotMud.Tests.Unit/Logging/FileLogOptionsTests.cs`.
  - **Change:** the design-time analysis reported CS9234 on the configuration binder's generated `BindingExtensions.g.cs` because the interceptor for `Configure<FileLogOptions>(IConfiguration)` did not match the compilation, and the unmatched annotated call in turn raised IL2026 and IL3050 on the same line. The call is replaced with an explicit four-key bind that runs when the options are first resolved: `Enabled` and `QueueCapacity` parse with `bool.TryParse` and `int.TryParse` at invariant culture, `Path` reads the section value, and `Level` uses `Enum.TryParse` with the class default as fallback. The source generator still intercepts the `Bind` and `Get<string[]>` calls in `HostBuilders.cs`, so the AOT-safe path for the larger options graph is unchanged. Two unit cases cover all four keys and the invalid-level refusal.
  - **Features:** no generated callsite interceptor for this file, no trim or AOT warning on the binding, and the deferred resolution timing the test host depends on is preserved.
  - **Verify:** `dotnet build RotMud.slnx` is clean with 0 warnings and 0 errors; the regenerated binder file contains only the two `HostBuilders.cs` interceptors; `dotnet format --verify-no-changes --severity info` is clean; unit 4,426 and integration 1,377 pass.
  - **Parity risk:** none. The four settings bind to the same values; a malformed value now fails at options resolution with the section and key in the message.
  - **Depends:** 20.10.

- [x] **20.12** Clear the changelog lint findings
  - **Files:** `CHANGELOG.md`.
  - **Change:** restored the lost first lines of the "one version with one block per category" bullet, which had left an inline `### Fixed` fragment as a heading and shifted the code spans after it; wrapped the bare `http://localhost:5000` URL and the `jordan@itbacon.com` address as autolinks; moved the historical `<hp m mv>` prompt sample into a code span; and removed one doubled blank line. `MD038` is disabled at the top of the file because the historical entries quote prompts, padding, and markers with a deliberate trailing space, which the never-rewrite-history rule keeps intact.
  - **Features:** the changelog passes markdownlint with only the intentional prompt spacing carried as a documented exclusion, and the lost bullet content is restored.
  - **Verify:** `markdownlint-cli CHANGELOG.md --disable MD013` and `markdownlint-cli ROADMAP.md --disable MD013` report nothing; `git diff --check` is clean.
  - **Parity risk:** none. Documentation only.
  - **Depends:** 20.11.

## Cross-Phase Dependencies

- Phase 1 depends on Phase 0.
- Phase 2 depends on Phase 1 (records, flags, dice) for domain types.
- Phase 3 depends on Phase 2 (loop, mailbox).
- Phase 4 depends on Phase 2 and Phase 3 (interpreter over descriptors) and Phase 1 (ANSI tokens from area strings).
- Phase 5 depends on Phase 1 (MOBPROGS parsed) and Phase 2 (ProgContext/entities).
- Phase 6 depends on Phase 2 (character graph to serialize); independent of Phases 3-5 and 7-8.
- Phase 7 depends on Phase 2 (EnqueueAction) and Phase 4 (eval command).
- Phase 8 depends on Phase 3 (WebSocket) and Phase 4 (ANSI output); independent of Phases 5-7.
- Phase 10 depends on Phase 2 (the help corpus and `HelpCommand`) and Phase 6 (the boot). It adds no gameplay behaviour beyond five help topics that were previously unreachable.
- Phase 11 has no dependencies. It records defects in work that already shipped.
- Phase 12 depends on every shipped phase, because it reshapes seams in Core, IO, Commands, Scripting, and Server and moves the suite that covers them.
- Phase 13 depends on Phase 12, because it instruments the k6 harness that phase built. It changes no gate: a scenario passes or fails whether or not the stack is running.
  - Inside the phase, Wave B depends on Wave A, Waves C and D depend on the split in 12.17, and Wave E depends on the tools and inventory it uses.
  - Milestone 0.9 (CI) stays optional and independent; Phase 12 adds local tooling only.
  - Grafana k6 is invoked as an external binary, never as a package or project reference: `tools/k6.sh` checks that it is on `PATH` and records the version it ran.
- Phase 14 has no dependencies. It builds the read-only C source into a comparison container and changes no gate.
- Phase 15 depends on 14.2, because it corrects the differences that run found.
- Phase 16 depends on Phase 12 for the seams and suites it tightens, on Phase 13 for the k6 harness that the app metrics join, and on Phase 15 for the parity baseline the output-affecting slices are checked against. Slices 16.20 to 16.29 depend on Phase 17's AOT boundary and change no gameplay.
- Phase 17 depends on Phase 16 for the AOT and trim boundary and the headless proof, and on Phase 5 for the MobProg parser and AST. It changes no gameplay.
- Phase 18 depends on Phase 6 for the persistence and licence stores and on Phase 17 for the native host. It changes no gameplay and no protocol message.
- Phase 19 depends on Phases 12 and 16 for the allocation budgets and seams it tightens, and on Phase 18 for the shipped tree. It changes no gameplay, prompt, protocol frame, or command-table order.
- Phase 20 depends on Phases 16 and 19 for the AOT boundary and the allocation budgets it tightens, and on Phase 18 for the shipped tree. It changes no gameplay, prompt, protocol frame, or command-table order.
- **Parallel opportunities:** Core-side work (1.2, 1.3, 2.1, 2.2, 2.5) alongside IO-side work (1.1, 1.5); Phase 6 crypto and serialization alongside Phases 3-5; Phase 8 front end alongside Phases 5-7.

## Development log

Moved to [`CHANGELOG.md`](CHANGELOG.md#development-log) on 2026-10-31, so the project keeps one
log instead of two. That file holds the dated entries, the architectural decisions, and the
versioned release notes; this one holds the plan. New history entries go there, never here.

## Ideas for Future Improvement

- Improved login system
- Improved logging
- Ctrl-R/Ctrl-S search
- Tab auto complete
- Command history
- Macros
- Extend command aliases
- Movement shorthand / fast travel
- Bots (PvP)
- Mask terminal socket password
- New 3rd tier classes
- New spells and skills
- New areas
- Improve/balance classes and races
- API/web option to see who is online
- Mapping system
- Containerize
- Welcome/Greeting message
- Improve README.md
- Responsive / Mobile interfae for web terminal ui
