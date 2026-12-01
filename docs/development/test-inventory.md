# Test Inventory

**Status:** Reference. What each test class pins, layer by layer. Use it to find
whether a behaviour is already covered before writing a case, and to see which
class owns an area. The rules and the commands live in
[testing](testing.md); this page is the catalogue. Checked against the suite on
2026-11-25, at 4447 cases across five projects, eight classifications, two
terminal journeys, and the gates that are not a suite.

Search this page for a class name, or run one class on its own:

```bash
dotnet test RotMud.slnx \
  --filter "FullyQualifiedName~ObjectCommandTests"
```

A class named in two places is deliberate: it gained cases when a later surface
landed, and the row for that surface says which cases it added.

## Where each classification lives

Phase 12 rehomed the catalogue by verification classification: the five projects
are `RotMud.Tests.Unit`, `.Integration`, `.E2E`, `.Security`, and `.Performance`,
with the shared kit in `RotMud.TestKit`, and every file's project is recorded in
`tests/classification.json`. `TestLayoutTests` fails when a file and the manifest
disagree, so run one class with the filter command above rather than guessing the
project. The sections below this index are ordered by subject, because that is how
a reader looking for "does anything pin the pager?" asks; this table is how a
reader arrives from a classification, a project, or a folder.

| Classification | Project and folders | Run it with | The sections below that cover it |
| --- | --- | --- | --- |
| Unit | `tests/RotMud.Tests.Unit`, flat plus `World/`, `Routing/`, `Loop/`, `Golden/`, `Verbs/`, `Combat/`, `Spells/`, `Specials/`, `Progression/`, `MobProg/`, `Staff/`, `Net/`, `Tooling/`, and `Properties/` for the FsCheck classes | `tools/test-unit.sh` | Every subject section; `Test architecture` for the harness and the scans |
| Integration | `tests/RotMud.Tests.Integration`, filed as `Boot/`, `Commands/`, `Persistence/`, `Protocol/`, `Session/`, `Olc/`, `Hosting/`, `Site/` | `tools/test-integration.sh` | `Persistence, security, and session end`, `Configuration and clocks`, `Test architecture` |
| End to end | `tests/RotMud.Tests.E2E` with `Journeys/` | `tools/test-e2e.sh` | `Journeys` |
| QA | `tests/RotMud.Tests.E2E/Journeys` plus [the QA checklist](qa-checklist.md) | `tools/test-e2e.sh`, then the checklist by hand | `Journeys` |
| Security | `tests/RotMud.Tests.Security`, filed as `Password/`, `Authorization/`, `Transport/`, `Input/`, `Logging/`, `SupplyChain/`, `Fuzz/`, `Account/` | `tools/test-security.sh` | `Persistence, security, and session end`, `Player verbs` for the ban and trust ranks, `Test architecture` |
| Performance | `tests/RotMud.Tests.Performance` and `benchmarks/RotMud.Benchmarks` | `tools/test-perf.sh` | `Test architecture` for the budgets; [testing](testing.md#7-benchmarks-and-allocation-budgets) for the gates |
| Regression | `tests/RotMud.Tests.Unit/Golden` with `tests/golden` | `tools/test-unit.sh` | `Test architecture` |
| Smoke and load | `tests/k6` behind `tools/k6.sh` and `tools/smoke.sh`, with `tools/k6-stack` holding the store and the dashboard a run can be pushed to | `tools/smoke.sh`, `tools/k6.sh <scenario>`, `tools/k6-stack.sh run <scenario>` | [testing](testing.md#10-k6-performance-load-stress-and-smoke) |
| Terminal journeys | `tests/ws/journey.steps` and `tests/repl/journey.steps` behind their scripts | `tools/ws-journey.sh`, `tools/repl-journey.sh` | `Journeys` |

The Performance project holds the allocation budgets and the benchmark harness's
floor checks; the measurements themselves are BenchmarkDotNet classes under
`benchmarks/RotMud.Benchmarks`, which are not xUnit cases and so do not appear in
this catalogue.

## Capability sweeps

Phase 12 reopened for the surfaces its coverage audit found unexercised, and a sweep is the shape most
of that work takes: a theory enumerates a table so a row cannot arrive without a case. The first is
`CommandSweepTests` (Integration), which types every one of the 308 `CommandDef` rows into a booted
corpus world four times: as an immortal with no argument, as a mortal, as a resting immortal, and as an
immortal with a documented argument. The tables it keeps are the interesting part. `Silent` lists the
rows that answer with nothing, each with the source reason, and a row that prints anything is refused a
place in it, so the sweep cannot pass by asserting nothing. `Arguments` holds one self-contained line
per row that has a happy path without world content, using the actor's own name or the vnum of the room
it stands in. The shared fixture is `CorpusWorld` in `RotMud.TestKit`, which boots the shipped corpus
into a throwaway database through `WorldBoot`, so a case measures the world a player meets rather than
a built room.

The second sweep is a crowd rather than a table. `PlayerScaleTests` (Integration, under `Session/`)
puts two hundred players in one process through `SessionFleet`, the harness that registers a session
per character the way the loop's attach path does, and asserts on recipients rather than on wording:
`who` lists all two hundred and its count line agrees, `sockets` reports all of them to an
implementor, `say` reaches the other hundred and ninety-nine exactly once, `tell` reaches one, and a
forty member group has its kill divided so a member takes home a fraction of the solo award. The
group is built by setting `Leader`, because `group` refuses a follower who is not following and
`follow` refuses a player following a player; the pointer is what `is_same_group` reads, so it is the
state the server reaches when a charmed follower joins. Every case carries a wall-clock ceiling, so a
walk that became quadratic fails with a number instead of a timeout.

`BulkEntityTests` (Unit, under `World/`) is the size question one layer down: a thousand objects on
one floor through the room listing, `get all` against the carry number, the staff `purge`, and the
decay pass; five hundred pieces listed out of one container; a ten-deep container chain, whose
`TotalNumber` counts only what is not a container and whose `TrueWeight` walks the whole chain; the
cycle guard that refuses a container inside its own descendant, which is the one nesting limit the port
has beyond the source; two hundred mobiles through the `look` line, one mobile pulse, and one death;
and a thousand-player `who`. Nothing asserts an order the source never promised, and the milestone
recorded why: the first draft of it named a per-room object cap and a `who` sort, and ROT 1.4 has
neither.

`CountedMatchTests` (Unit, under `Verbs/`) is the `count.name` form, the `number_argument` port: five
pieces that all answer to one keyword, so the third match is a piece in the middle rather than an end.
`get 3.elven` on the floor and `get 2.elven bag` inside a container take the match the count names;
`drop 3.elven` numbers the carried list; `wear 1.elven` numbers only the pieces not already worn and
`remove 2.elven` only the worn ones, which is the distinction that makes the two verbs disagree about
what "the second elven" is; and the parser's edges are pinned where a player would meet them, so
`0.elven` and `x.elven` refuse rather than falling back to the first match, `1.brass.horn` asks for a
name holding a period, and a twenty-digit count saturates instead of wrapping into a negative.

`AllMatchTests` (Unit, under `Verbs/`) is the `all.keyword` form, `act_obj.c:306`. A floor holding a
sword, a dagger, an axe and three pizzas loses the pizzas to `get all.pizza` and nothing else, which is
the case that proves the loop selected rather than merely ran; a container is swept the same way with
and without the `from` word; the refusal names the keyword (`I see no bread here.`) while plain `all`
keeps `I see nothing here.`; the prefix and the keyword are both case-insensitive; a keyword matches by
prefix, so `all.pizza` also takes a piece whose keyword list says `pizzas`; an invisible piece is left
behind, because the source's condition has a visibility half; and the sweep keeps going past a carry
refusal rather than stopping at the first piece that does not fit.

`MovementMatrixTests` (Unit, under `Verbs/`) walks the exit array rather than one direction of it. Each
direction gets a room whose only exit is the slot it should read, so a row wired to a neighbouring
slot has nowhere to go, and the refusal case fills every other slot so the same room cannot pass by
being empty. The abbreviations (`n`, `nor`, `dow`) reach the same slots through the command table's
prefix match. The reserved six are the alignment branch of `move_char`: an evil character takes
`door + 6` when that slot exists, a good one ignores it, and an underground exit alone is walkable only
for the evil; `Directions.Name` and `Directions.Reverse` repeat across the twelve slots, which is what
lets the underground copy be named by the word a player typed. The sector distinction is stated from
both sides as well, because a lake that can be swum and a river that cannot share the water check.
`exits` names the six in slot order and the prompt's `%e` token lists the same six. The stampede puts a
hundred characters through one door in one pulse and walks the destination list to count arrivals,
since a duplicate is what a broken unlink leaves behind; it proves `Room.RemoveCharacter`'s interior
unlink, not the `LeaveRoom` call in `Move`, because `Room.AddCharacter` unlinks by itself and a probe
that deletes that call stays green. `move_char`'s evil branch has one more reader in `do_recall`, whose
`alignment < 0` case takes the fallen temple and does not fall back to the good one, so two cases in
`PlayerUtilityCommandTests` pin both halves.

`StaffScaleTests` (Unit, under `Staff/`) runs the immortal tools against the population a live world
reaches: a thousand objects, two hundred mobiles, five hundred rooms, a hundred players, a hundred
bans, and two hundred sockets, each case with a wall-clock ceiling beside its count. Three details cost
a round each and are worth carrying to the next crowd case. `is_name` matches by prefix, so an
unpadded crowd name `Walker1` also names `Walker10` through `Walker19`, which made `transfer all` move
91 of 100 players with no message on either side; padded names are what make a hundred-name crowd
addressable. `force all` has no level ceiling while `force players` stops at `HERO - 1`, so only a
crowd of both halves tells the two audience words apart. And `stat` resolves a record the way a builder
names one, by `count.name` over live objects from the newest backwards, rather than by vnum.

`EditorSweepTests` (Integration, under `Olc/`) drives the five OLC editors the way a builder does. The
command-word theory enumerates `OlcCommandTable.For` rather than a hand-kept list, so a row added to an
editor arrives with a demand for an argument and a case fails by name if one is dropped; the field
round trips set one value per editor, save through `asave`, close, and reload the text the saver held,
which is the only way to see a field the writer drops. Three details are worth carrying to the next OLC
case. A line the modal interpreter does not claim falls through to the game interpreter, which is how
`asave` reaches its command from inside an editor, so a harness must run both in the order
`read_from_buffer` does. `IsBuilder` treats the literal `All` in a builder list as everybody, so a
refusal case needs a list naming somebody else. And the record the editor edits and the record the
writer saves must be one instance, or the edit lands on a prototype nobody saves. `~` does not close a
capture, here or in the source: every editor smashes a tilde to a hyphen before the terminator test, so
`@` is the only way out and the tilde branch is dead in `string.c` too.

`SpecProcSweepTests` (Unit, under `Specials/`) is the special-procedure table: a theory over
`Enum.GetValues<SpecFun>()` proves `SpecProcs.Find` answers every member, another runs each routine on
a bare room, and a guard holds the enum and the name table to the same count. Enumerating the enum
rather than a maintained name list is the point: a twenty-sixth procedure with no case fails by name,
where a list would simply not mention it. The bare room catches the two faults a table cannot, a
routine that throws on an empty room and one that assumes a victim, and the behaviour cases in
`SpecProcTests` are what prove each procedure does something. Two of those cases are worth knowing
about before writing the next one: `Member` gives both goading procedures the same case-zero line, and
the three casters share a `do { PickSpell } while (ch.Level < minimum)` that spins forever for a
generator scripted to one value, so their cases script a roll whose picks stay at row zero while the
victim's save fails.

`MobArgumentExpansionTests` (Unit, under `MobProg/`) is `expand_arg`: the twenty-nine tokens of the
source's switch, each with its actor present and absent, the six letters it does not know (which print
` <@@@> `), and the three facts around them that a row would miss. The table separates the three
families that look alike: the character the trigger fired for (`$n $N $e $m $s`), the trigger's second
argument (`$t $T $E $M $S`, which is `ProgContext.SecondaryCharacter`), and the random player in the
room (`$r $R $J $K $L`). Two of its cases are the source's own quirks kept on purpose: `$R` prints the
first character's long name rather than the random one's, and a trailing `$` is dropped. `MobStatementTests`
carries the matching sweep of all twenty-nine statement words, with an effect assertion for the five
that answer with nothing, and `MobProgTriggerTests` pins `random` as parsed, stored, and never
dispatched by scanning `src/` for a third file that would name it.

`SpellSweepTests` (Unit, under `Spells/`) walks the other half of the same table: a guard proves each
of the 109 `IsSpell` rows names a routine, a theory casts each one at the target its own column asks
for, the scroll, wand, staff, potion, and pill paths fire every slot again, and the `affects` listing
is read against every affect that landed. Three details are load-bearing. The caster casts at
`MAX_LEVEL` rather than `LEVEL_IMMORTAL`, because `change sex` is taught at 103 and `general purpose`,
`high explosive`, and `quest pill` at 104 and above, so an immortal at 102 is refused those four rows.
The arena follows each row's own minimum posture, because `POS_FIGHTING` sits below `POS_STANDING` and
a caster put into a fight is refused every standing-only spell. And an item path is proved by firing
one spell that leaves a mark rather than by any answer at all, since `brandish` reading its charge
count as a slot still prints its line. The regression case for the fault it found is
`ChainLightningBeyondItsLevelIsWorthNothing`, ledger 11.28.

`SkillSweepTests` (Unit, under `Progression/`) is the `skill_table` sweep: forty-six non-spell rows,
nineteen of which a player types and twenty-seven of which the engine applies. The nineteen carry the
line a player types, including the two whose verb is not their own name (`dirt kicking` typed as
`dirt`, `pick lock` typed as `pick`), and each declares the effect it owes, so the bash row is
satisfied by a dazed victim and not by any message at all. The twenty-seven carry a written reason
instead, and two guards make the lists exhaustive: every row must appear in exactly one of them, and a
"passive" that names a command fails. The same table drives three gates: refused below the level the
character's class learns the skill at, refused one position short of the command row with the
interpreter's own line, and the effect it owes at a hundred per cent. Two details cost a debugging
round each and are worth remembering: a five bit attack roll of zero is the source's guaranteed miss,
so a scripted zero leaves every attacking verb reporting a miss, and `bash` and `trip` write the
`Daze` counter rather than the `Stun` counter, which only the `stun` skill sets.

`MultiCombatantTests` (Unit, under `Combat/`) is the fight at the size a busy evening reaches, because
every combat case before it was a bout of one against one. Two hundred rounds of four grouped players
against four mobiles land on every one of the eight and leave both sides mutually engaged; the casual
case reads its two `Fighting` pointers on the round the body falls, because the next round's
opponent-left check repairs a pair that a broken death path left pointing at a corpse. The group award
is divided by the group's level total, which the scripted low-end generator makes exact: four equal
members take the same fraction and less than one character alone. A thousand-round rehearsal is
digested three times over, same seed, other seed, and same seed without weapons, and it reports how many
fighters were still engaged at the end, since a battle that collapsed into resting characters replays
just as exactly and pins nothing. The loop case runs the real `CombatHandler` on the real `GameLoop` and
counts eleven quiet pulses after the first round, because `PulseScheduler` fires every phase on the very
first pulse rather than a period out. The four parry cases close `check_parry`: a parry turns a landed
blow into a miss, a handless player has none, a weaponless mobile parries at half chance, and a stunned
victim holds none. `CombatSoakTests` (Performance) is the same battle as a number, on demand.

`ObjectValueLayoutTests` (Unit, under `Verbs/`) sweeps every settable item type through the editor's
dump, asserting the labels each type's block carries and their slot order, with the types that have no
vocabulary listed as such. The theory enumerates the flag table, so a new type arrives with a case
demanding its block; the liquid, key and slot-order cases cover the three blocks whose text is not a
plain number.

`ConcurrentPlayerTests` (E2E) is the same question over the wire: fifty clients log in at once, one of
them reads a `who` that names all fifty, all fifty quit, and the registry and the world are polled
until they are empty again. `ColourText` in the kit is what the assertions read captured output
through, because the same sentence reaches a case as ROT brace tokens in a sink and as ANSI SGR on the
wire; it has its own four cases, since a helper that silently removes too much would make every
assertion that goes through it pass.

Two details of the sweep are worth remembering when writing the next one. A room-directed statement
(`mob echo`) writes to the room and not to the speaker, so the documented-argument pass puts a witness
in the room; without one, a working handler reports silence. And a probe planted in a helper the row
does not reach passes, which is why every sweep is proved by breaking the handler the row actually
binds to.

## Commands, help, and licensing

Name test classes after the unit under test, for example `AreaSpanLexerTests`,
`FlagParserTests`, `CurrencyTests`, `InterpreterTests`. The command layer adds
`CommandTableOrderingTests` (source order, abbreviation collisions, bucket
versus linear scan), `KeywordResolverTests` (including `ArgumentReader`),
`TrustResolverTests`, `SendToCharacterTests`, `LookCommandTests`,
`MovementCommandTests`, and `SayCommandTests`. The help and licence surface adds
`HelpCommandTests` and `LicensingComplianceTests`, which pin the banner credits,
the shipped `diku` text, and the `merc`, `rom`, and `rot` overlay entries. The
verbs add `ActTests` for the token expansions, the pronoun tables, all four
targets, and the visibility and position filters, plus `QuitCommandTests` for the
refusals and the farewell. `SocialCheckTests` covers the `#SOCIALS` fallback:
the no-argument, victim, and self forms, the `COMM_NOEMOTE` and position
refusals, prefix matching, an empty message staying silent, and the interpreter
answering `Huh?` only when neither table matches. `SessionHeartbeatHandlerTests`
drives the ping and idle sweep with a fake `TimeProvider`, including one case
that runs the real `GameLoop` for a full violence period.

## Persistence, security, and session end

Persistence and security add five classes. `CharacterSaveDataTests` pins the
field mapping, the stun reset, the armour-class guard, and the source-generated
JSON round trip, and the carried tree that comes back out of a stored body: the
nested container, the worn slot, the instance half of every field, the restringed
name with its enchant, the prototype values a version 3 body falls back to, and
the object dropped when its prototype is gone; `SqliteDatabaseTests` covers the WAL
pragmas, the schema version, and repository create/load/save/refusals;
`CharacterSaverTests` covers the snapshot queue and the mobile guard;
`PolicyTests` covers Argon2id round trips, salt freshness, empty and non-ASCII
input, and the profile floor; `PhcParsingTests` covers the stored PHC string and
its three ceilings; `TokenComparerTests` covers constant-time comparison. `SaveCommandTests` pins the `do_save` message
and the interpreter wiring, and `LoginPersistenceTests` drives the real login
flow over a temporary SQLite file: first login registers, a second session
restores level, currency, and room, a wrong password stays at the name prompt,
and an unknown room vnum falls back to the start room. Every persistence test
uses `TempDatabase`, which deletes its file when the test ends.

The document contract adds one class. `SaveDataMigratorTests` pins every answer a stored version
can produce: a current body returned as the same instance, a newer build refused as `NewerBuild`,
a negative version refused as `UnknownOlder`, and both version zero and a body with no `version`
property stepped to current while keeping the rest of the body. Its JSON cases are what pin the
source-generated reader's treatment of an absent member, which is the fact the missing-version
case rests on. `PersistentAuthenticatorTests` covers both login outcomes over a real store, and
`LoginPersistenceTests` carries the end-to-end case: a future-version row is refused with its own
line and a 4003 close, and the stored JSON is byte-identical afterwards.

Phase 12 files the security suite by the boundary each class guards, and adds the classes that were
only a paragraph in a script. `Password/` holds `PolicyTests` (the 64 MiB, three-iteration,
two-lane floor, the refusal of a cheaper profile, and the hashing behaviour) and `PhcParsingTests`
(a stored hash is data, so the header, the three cost ceilings, and the base64 fields are all
refused rather than attempted); `Authorization/` holds `StaffMatrixTests`, `TrustResolverTests`, and
`BanTests`; `Transport/` holds `OriginPolicyTests` and `LimitsTests`, the control-frame and
text-frame readers in one class because the two caps are the pair a client has to stay inside;
`Input/` holds `NameRulesTests`, `InjectionTests`, and `PathTraversalTests`; `Logging/` holds
`SecretLeakTests`; `SupplyChain/` holds `PackageAuditTests`; `Fuzz/CorpusTests` replays the corpus;
and `Account/` holds the three login classes plus, from the capability
sweep, `PasswordChangeStoreTests`. `StaffMatrixTests` names the four rank bands as
levels and pins what each reaches (199, 215, 247, and 306 rows), that no staff row resolves below
its own band, that a tier row opens at `MAX_CLASS / 2` or the hero mark, and two facts the table
cannot state: `go` and `qui` are shadowed by `gossip` and `quiet`, and `go` means `goto` once the
immortal gate opens. `InjectionTests` sends statement characters through a name, a dump table
argument, and a description, and pins that a `~` cannot end an area record early.
`PathTraversalTests` pins that a snapshot name is a short lowercase identifier, probing it with a
database present so only the name can refuse, and that an area's file name is a row key that
creates no file. `SecretLeakTests` captures a real logger through the boot, the login refusal, and
the `.env` reader, and reads the stored document, asserting neither the plaintext nor the hash is
in any of them. `PackageAuditTests` runs `tools/package_audit.py`, the program the security check
now calls, on committed JSON: an advisory exits 1, a clean audit exits 0, and an audit with no
advisory source or unreadable output exits 2, because a check that could not answer has checked
nothing. Its last case pins that every `PackageReference` in the tree names an exact version.

The shutdown and session-end contract adds two classes. `WorkerDrainTests` queues
forty saves with nobody reading before it starts the worker, the one order where a
cancelled read provably loses every row, then stops the worker and asserts all forty
rows carry the new level, repeats the shape for the delete queue, and pins that a
closed queue drops what arrives and that stopping an empty worker returns.
`SessionEndPersistenceTests` runs the real pipeline over a socket: it creates a
stored character, changes a persisted value, aborts the socket, and reads the row
back, once for the title a command set and once for the survival pack and its
contents. Both use the probe factories in `RotMudServerFactory.cs`, which keep
their database in a temporary file; `PersistentLoginServerFactory` keeps the real
authenticator so a save has a row to land in, and the development login the other
one allows updates no row at all.

The password lifecycle is three classes across three suites, because the flow's interesting behaviour
sits on three different boundaries. `PasswordFlowTests` (Unit, under `Net/`) drives `Begin` and `Handle`
over a real `CharacterRepository`: the prompt, the mask frame, and the forty-pulse lockout a wrong old
password costs, the refusal of a new one under five characters before anything is hashed, exactly five
accepted, a successful change replacing the verifier, the store failure line, a line typed while a hash
runs, a line that belongs to the game instead, and a session that closes mid-hash. It uses a stand-in
hasher that counts calls, because the production profile is 64 MiB and three passes a call and the
branch order is what the cases are about. `PasswordChangeStoreTests` (Security, under `Account/`) is
the other half with the real `Argon2idPasswordHasher`: the stored string carries the production PHC
header, holds neither plaintext, and is salted afresh, and a wrong password and a deleted row answer
identically so the prompt cannot be used to discover which names exist. `PasswordChangeTests` (E2E)
drives it over the socket and asserts the frame contract a browser depends on, that the client is
masked before the first prompt and unmasked again whichever way the exchange ends, then logs in with
the new password and is refused with the old. One trap worth carrying: a name is refused at the prompt
when any loaded mobile owns it as a keyword, so an E2E case that seeds its own character must pick a
name no area uses, and `Changer` is the moneychanger's.

## Character creation and progression

The character-creation surface adds `RaceTableTests` (source order and indices,
exact and prefix matching, ambiguous prefixes, sizes, and the decoded part
letters) and expands `LoginPersistenceTests` to walk every creation state,
including the short-password, mismatched-confirmation, invalid-race,
invalid-sex, wrong-tier-class, and invalid-alignment refusals. `AutosaveHandlerTests`
pins the `PULSE_TICK` phase, the per-player snapshot, and the mobile guard.
`WhoCommandTests` covers both sections, the filters, the visibility gate, the
status flags, the footer, and the refusals, and `TitleTableTests` guards the
generated title data.

The skill and progression surface adds three classes. `AdvanceCommandTests`
covers every `do_advance` refusal, the raise path with its gain line, the
practice and training grants, and the demotion path that resets the vitals while
keeping the saved practice total. `SkillCommandTests` pins the generated `skill_table`
lookups, the creation grants, the practice list and trainer refusals, the asleep
refusal and the resting case that reaches the trainer, the adept ceiling, the
unfloored learning rate, the training menu and attribute ceiling, the vital
increases, and the `skills` level header and trailing break. `CharacterSaveDataTests`
also covers the learned array round trip and the length-mismatch rule.
`NewbieEquipmentTests` covers `can_pack`, the pack contents at the source
quantities, the second-pack refusal, the world-missing-prototype fallback, the
school-room grant, and the `inventory` output. `LoginTakeoverTests` drives two descriptors
through the real login flow: the name lookup, the question, the `N` branch that
leaves the first session alone, and the `Y` branch that moves the character and
closes the displaced socket with 4004.

## Objects, positions, and doors

The object layer adds `ObjectCommandTests`: `get` from the room and from a
container, the `from` keyword, the closed-lid and not-a-container refusals,
`get all`, the take and capacity rules, `drop` single and `all` with the
`ITEM_NODROP` refusal, the whole `wear` slot ladder with replacement and the
wield-weight check, `remove` single and `all` with `ITEM_NOREMOVE`, the
`equipment` display order, `look in`, and the carry-capacity formulas. The save and
restore round trip of a worn vest and a pack holding a loaf moved to the document,
`CharacterSaveDataTests`, because it is a `CharacterSaveData` question rather than a
command one. `ActTests` gained the `$p`/`$P` cases, including an invisible object
reading as `something`. `LoginPersistenceTests` drives a created character through
the pack grant, a save, and a relog, and checks the pack comes back with its contents.

The position and door layer adds two classes. `PositionCommandTests` walks the five verbs from
both sides of each position: sleeping to standing, resting and sitting and standing to resting,
and standing to sitting and to sleeping, plus `wake` aimed at nobody, at an awake companion, at
a sleeping one, and at an absent name. The furniture cases pin `Character.On`, the three
prepositions, the capacity refusal, the piece that is already occupied, and the `AFF_SLEEP`
refusal. `DoorCommandTests` covers the object and exit halves of all four verbs: the two-sided
open and close with their far-room line, the locked and already-open and already-closed
refusals, the key carried and missing and absent (`-1`), the container and portal branches with
their separate key slots, the keyword and direction lookups, and the passage that is not a door.

The object use layer adds three more. `PutCommandTests` is the refusal order plus the two `all`
shapes: it asserts what moved, what stayed, and which pouch rule each gem case tripped.
`ConsumeCommandTests` reads the four condition counters after a meal, a swallow, and a beer, and
covers the poison affect, the pill and potion spell slots, the level gate on a potion, and the
drunk, full, stunned, and inedible refusals. `LiquidCommandTests` covers `fill` from a water
fountain and a blood fountain, every `fill` refusal, `pour out`, `pour` into a container and
into a character's held container, and the mixed-liquid and full-destination refusals.

## Player verbs

`PickCommandTests` pins the five-step order of `pick`: the lag charged before a refusal, the
guard scan, the skill roll made deterministic by a learned value of a hundred against a scripted
roll of one, and the portal, container, and door halves, including the immortal exemption on a
pickproof door and the fact that only the lock bit comes off. `InspectCommandTests` covers
`read` reading an object's description, `examine` listing a container's contents, all five
sentences a coin pile can produce, and the absent-object refusal.

`RoomInfoCommandTests` builds a five room map so `exits` and `scan` have somewhere to look: the
open and closed door cases, the `auto` bracket line and its trailing break, the immortal room
numbers, a dark destination, a blind refusal, the portal object that stands in for a door, and
all three scan depths with and without farsight. `CharacterInfoCommandTests` covers the `where`
filters (mobiles, private rooms, hidden characters), `worth` for a player and a mobile, the
`spells` listing in both its ready and `n/a` forms, and the six-column `socials` index.
`StealthCommandTests` pins the four stealth verbs to a level twenty thief, because another class
returns a chance of zero and would make every roll vacuous. `hide` and `sneak` are checked both
ways with a learned value of a hundred against the scripted roll of one and a learned value of
zero against the same roll, plus the re-roll that drops what an earlier attempt won. `visible` is
checked against every state at once: the two bits, the invisibility shield, and the invisibility
and mass invisibility affects. `steal` covers each refusal in the source order, the coin share
from a purse, an object moving packs, the level ceiling on the object, and the clanless failure,
which is the case that proves the `!is_clan` clause is live.
`PreferenceCommandTests` runs the alias cases through `Interpreter` rather than the handler,
because the interesting half of an alias is the substitution the input pass performs before
dispatch: a defined alias reaches its command, an alias named `alias` does not, and a prefix is
prepended to a bare word while the `prefix` command itself stays unprefixed. The rest covers the
stored pair, the reserved names, the redefinition, the limit, the title truncation and its
leading-space rule, the description replace, append, and drop, both toggles, the forget list and
the channel message it silences, and `outfit` with a school prototype for every vnum it can hand
out, including the two-handed case that skips the shield.

`ColourCommandTests` covers the toggle, the listing, the default foreground with 17 folded to 0,
a channel override, the out-of-range, unknown-channel, and non-number refusals, `ansi` while
asleep, and the save round trip for both the channel overrides and the alias and forgotten lists.
`EmoteCommandTests` covers the name rewrite from both ends: what the speaker reads, what a named
observer reads (`you`, `your`, and the swallowed plural), the partial match the source drops, and
the mobile that receives nothing at all. The pose cases pin the band with the scripted generator,
check that the room gets the room line, and check the second-half class fold. The two builder
toggles are checked in both directions plus their refusals.
`PlayerUtilityCommandTests` covers the last player verbs. Every skill case goes through `Learn`,
which picks the first class that can train the skill at the character's level, because
`CombatMath.SkillPercent` returns zero under the class gate no matter what was learned. `peek` is
checked for the refusals, the self listing, the success listing, the failure line, and the notice
the victim receives. `track` needs two rooms with an exit between them, because a trail only
exists after a step: it checks the skill refusal, the missing argument, the exhaustion refusal,
the direction, the same-room `tracks end right under` line, and the no-tracks line. `recall` is
checked for the mobile refusal, the move to the temple with a witness for the room line, the
`ROOM_NORECALL` refusal, the missing destination, the second recall from the temple that writes
nothing, the trail it records with a zero destination, the experience cost out of a fight, and a
pet that arrives with its master. The donation cases put a pit in the room and check the glow,
the destination object, the quest-item, trash, and not-carried refusals, and the clan fallback.
`second` walks the wield refusals and the successful off-hand equip; `envenom` checks the missing
skill, the wrong item type, blessed food, a blunt weapon, an already-special weapon, and the
`TO_WEAPON` affect a successful coat writes. `surrender` is checked against a mobile, where the
free swing re-engages the fight, and against a player, where no swing follows. `qui` is checked
twice: as shadowed by `quiet` in the table, and by calling the handler directly.
`InformationCommandTests` covers the listings. The help wrappers are data driven, so each case
either adds a `HelpData` row through a fresh area or asserts the shipped-data outcome, which is
that no area defines `motd` while one defines `rules`. `areas` is checked for the argument
refusal and for the two-column layout, including the odd-count drop the source's halving causes.
`commands` checks that a mortal sees `look` and not `goto`, and that a row with the `show` column
clear stays out. `wizhelp` is checked twice for the same reason `qui` is: the row is second tier,
so the table gate answers `Huh?` for a commoner before the handler's silent early return can run,
and the handler is called directly to prove the silence. `whois` covers the missing name, a name
prefix, the sex and title columns, a character the viewer cannot see, the not-found line, and the
clan-leader colour split against a plain member of a player-killing clan. `count` covers the
count-and-peak line and an earlier peak from `MudWorld.PeakPlayers`. `at` covers the mobile
refusal, which is also only reachable by calling the handler because a mobile's trust is capped
below hero, the missing command and location refusals, the private-room refusal, and the journey
home. `goto` covers the missing argument, the unknown destination, the arrival line a witness
reads, the crowd refusal, and the fight that is stopped on the way out. `FindLocation` is checked
against a vnum, a character name, and an object keyword, since all three branches are live.
`ServiceCommandTests` covers the service counters and the object comparison. Every service case
puts a shopkeeper mobile with the right act flag in the room, because all three refuse before
they read the argument, and hands the character a purse, because the price is checked before
anything is charged. `heal` is checked for the missing shopkeeper, the price list, the unknown
service line, a purse too small to buy, the charge and the mended hit points, and the energizer
branch that raises mana instead of casting. `repent` covers the price list, the alignment step in
both directions, the cap at a thousand, the refusal of a prayer to the wicked, and the voodoo
word charging a fifth and finding no dolls. `curse` covers the mirror cases plus the source's
asymmetric purse test: a single platinum coin is a hundred gold of value and still buys nothing
from Belan. `compare` covers the missing argument, an object that is not carried, a comparison
against itself, two different types, a better and a worse weapon in both directions, the
one-argument search that finds what is worn, and the case where nothing worn compares. `hit` is
checked for the mutual fight state, which proves it reaches the kill handler.
`TrainingCommandTests` covers the trainer trio. Every case runs as a thief, class 2, because a
group's price is its `rating` column for the character's class: `thief default` costs 40 for a
thief and nothing at all for a mage, which is exactly what the beyond-powers case needs. `gain`
covers the silent mobile, the missing trainer, the empty argument, both directions of the
practice and session trade, the creation-point purchase with its recomputed experience total,
the refusal at forty points, the group purchase and its already-known, beyond-class, and
not-enough-sessions refusals, the single skill purchase, the already-known skill, the spell that
needs its whole group, the unknown word, and the listing in both its full and trimmed forms.
`groups` covers what the character holds with its creation points, the whole table, one group's
members, the unknown name, and that `info` reaches the same handler. `class` covers the same
three views with its class-aware filter, the member listing with levels, and the unknown name.

## Staff tools

`StaffChannelCommandTests` covers `wiznet` and the five echoes. The fixture builds two areas so
`zecho` can be shown to stop at the area boundary, and every character is a player so a mobile can
be proven to receive nothing. The cases cover the bare toggle both ways, the `on`/`off` words, a
prefix of a word, the `status` and `show` listings, an option toggled on and off, an option above
the reader's trust, an unknown word, and for each echo the audience, the bracket a reader at or
above the speaker's level sees, and the empty-argument refusal.
`StaffControlCommandTests` covers the five cross-session verbs. A private fake directory records the
snoop, switch, and return calls and can be told to answer `Busy` or `Loop`, which is how the
transport half is asserted without a socket; `SessionDirectoryTests` below is the other side of that
line, and the two together are what makes the pair complete rather than the fake standing in for the
whole surface. `force` is tested on a chosen line, on themselves, on a
target that outranks the speaker, on the three audience words with their separate trust floors, and
for the two words it refuses outright; the effect is read from a field the forced line writes
rather than from text, because a forced `say` also echoes into the room. `snoop` covers a missing
name, a target with no session, a directory the context does not have, cancelling on themselves, an
outranking target, a snoop-proof target, a busy and a looping chain, and the announcement. `switch`
covers a player target, a mobile above the speaker, a body in use, an already-puppeting speaker, and
the successful swap with its copied prompt and comm word; `return` covers a body nobody drives
(through a direct handler call, because the row is immortal at the table) and the successful return.
`log` covers the global switch, the mobile refusal, the flag both ways, and the sink hook.
`StaffInspectionCommandTests` covers `stat` with its fallback order and all three dumps, `memory`,
`dump` (asserting the queued report and the empty screen), both world searches including the carrier
and floor forms and the puppeteer line, and `string` for the mobile fields, the player title and
`who` card, the cross-kind refusals, the level refusal, the object fields and extra descriptions, the
exit-object refusal, and the usage. The `who` card assertion pins the exact ten-column result,
including the `{0` reset and the padding spaces, because that card is what makes a `who` listing
line up.
`SessionDirectoryTests` (Unit, under `Net/`) drives the live connection view as itself, over the real
`SessionRegistry` and with only the socket absent: a snapshot of one, ten, and five hundred
connections with their id, character, state, and host, and the copy that a later connection cannot
change; `HasSession` for an indexed and an unindexed character; `Disconnect` for a named connection, an
unknown number, and one already closing, where the first close code has to survive; the snoop chain two
hops deep with the back-pointer on the victim, the three refusals, and the loop walk in both of its
forms, one where the target itself sits in the chain and one where a puppeted body stands for its
puppeteer; `ClearSnoops` dropping every pointer the reader holds and nobody else's; the switch as a
three-way swap with the body remembering its puppeteer, the puppet body `switch` cannot take, and the
puppeteer who is left with no session of their own so a second switch is refused; and the return,
including twice and then switching again, which is the loop a builder runs all evening. Two cases pin a
fault the class found: a swap keeps the snoop the staff member held, which is what the C does by
linking descriptors. The split from the command cases is deliberate: the private room, the trust
comparison, the snoop-proof flag, mobile-only, and the level ceiling belong to `do_snoop` and
`do_switch` and are covered there, never here.

`SocketsCommandTests` covers the staff session listing. The fixture takes a level and a flag for
whether a directory is present, because both settings are the point of a case: a context with no
directory must say so rather than print an empty table, and the row is immortal at the table so a
mortal actor never reaches the handler. A private fake directory answers `Snapshot()` with a list of
`SessionInfo` records. The cases cover the formatted line and the on count, the plural, a session
that has not finished login and prints `(none)`, a mobile, a character above the reader, one the
reader cannot see, a name argument that matches, one that does not, and the mortal gate. Note that
an immortal reader cannot test the level or invisibility filters with an ordinary target: the
fixture has to use `Levels.Implementor` for both, because trust 102 already sees level 102 and
already sees invisibility at 102.

## Notes and boards

`NoteCommandTests` covers the boards. Note stamps in the fixture sit in the past so a `catchup`
covers them, and the listing cases read through a second character because a poster is never told
their own note is unread. The writing cases check the recipient and subject requirements, a
posted note's every field, the `+` and `-` editors with the no-lines-left refusal, `clear`,
`show`, the cross-board draft refusal, the length cap, and the tilde rewrite. The reading cases
check the empty board line, the `N` unread marker, the newest unread note, a numbered read, the
out-of-range and non-number refusals, and that reading clears the unread state. The removal cases
check that somebody else's note only loses the remover's name, that your own note goes, and that
`delete` is creator gated, which means a mortal's `delete` falls through to the catch-all rather
than to a refusal of its own. The gates cover the corner room, the knight, creator, and `wedpost`
requirements, the immortal `penalty` row, and the direct handler call that reaches its own
authorization line. `unread` covers the empty case, a count per board, and the immortal-only
penalty line. The two report rows are checked through the sink.
`NoteRepositoryTests` pins the store format with a round trip per field, one file per board, the
stale file removal, an empty directory, board separation, and the report append.

## Reset, mobiles, and combat

The reset and mobile layer adds three classes. `AreaResetTests` walks every
`#RESETS` letter: the `M` spawn and its global and per-room limits, the dark-room
infrared grant, the pet-shop flag, the `O` player guard and duplicate check and
the level and cost stamping, the `P` container fill including the flag limits and
the restored liquid, `G` and `E` with and without a preceding mobile, the `R`
shuffle, the exit flag restore in both directions, and a full-corpus pass that
counts what a first and second reset produce so the limits are exercised for
real. The same class pins the age ladder through the `AreaUpdate_*` facts: the
`age < 3` guard, both reset conditions, and the `empty` mark. `MobileUpdateTests`
covers the activity test and the wander and scavenge decisions, including every
refusal. `MobileUpdateHandlerTests` drives the handler with a `ScriptedRandom`
that answers from a fixed value, so the one-in-eight wander roll is a fact of the
test rather than a lottery.

The combat layer adds four classes. `CombatMathTests` pins the arithmetic with no
sink in sight: the interpolated thac0 and its two halvings, the class and mobile
columns, weapon skill for a mobile and a player, the level gate and the daze
penalty on a skill, the armour slot each damage class chooses, the three immunity
paths, the alignment bands, and group resolution. `KillRewardTests` pins
`xp_compute`: the base table, the player-versus-player single point, the scaling
with level range, the alignment shift in both directions, the `NoAlign` exemption,
and the group division. `CombatCommandTests` drives the verbs through the
interpreter for every refusal and through `Fight` with a scripted generator for the
outcomes, so `kill`, `murder`, `flee`, `wimpy`, and `consider` each have both.
`CombatHandlerTests` runs the violence phase: one round per pulse, a fight that
ends when the opponent leaves, a stunned round and its recovery, a mobile death
that empties the world list and leaves the loot on the floor, a player death that
ends at the altar, the 1,200 cap taking the weapon away, and a flee with every
door blocked.

`ScriptedRandom` is the shared generator for these: a zero makes every attack roll
miss and every percentage check succeed, and a nineteen makes every attack roll
hit. That pair is what lets a test assert on a blow without depending on thac0.

The combat skill layer adds `CombatSkillTests`, which drives every verb through the
interpreter with a scripted generator: bash's damage and daze against its own lag, a missed
bash flooring the attacker, trip refusing a flying victim, kick refusing the unclassed, dirt
blinding in a city room and finding nothing in water, disarm refusing an unarmed attacker and
leaving a no-remove weapon in place, backstab refusing a fight already in progress and a
target already wounded, circle needing a wielded weapon, and berserk spending fifty mana for
three affects. Its last three skills pin the gates that the class table makes easy to get
wrong: gouge blinding through the same affect dirt uses and refusing a victim who is already
blind, feed biting for a third of the skill and landing on a sleeping victim whatever the roll,
and rescue refusing a mobile victim, a victim who is not fighting, and a party the rescuer is
not in before it moves the fight onto the rescuer. It also pins the `mob_hit` pick, and the
drunk tenth that `SkillPercent` takes.

## Affects, spells, and casting

The affect and spell layer adds four classes. `AffectEngineTests` pins what adding,
joining, stripping, and removing does to the flags and to the live numbers, including the
rule that removing one affect must not clear a bit another still carries.
`SpellSaveTests` pins the saving throw, and it does so on the boundary rather than on the
middle: an even match saves at 49 and fails at 50, a mana class at 44 and 45, a
resistance two higher, a vulnerability two lower, and a permanent effect dispels as five
levels stronger. `CastCommandTests` drives `cast` through the interpreter: every refusal,
the armour modifier, sanctuary's shield bit, the heal, magic missile starting a fight, the
incantation differing by class, and the two levels of the `affects` listing.
`AffectPulseTests` runs the tick through `CharUpdate.Tick`: the countdown and its wear-off
line, the once-only rule for a spell with two affects, the one-in-five level fade, poison
damage, a slowed victim skipping it, and a mortal character losing a hit point per tick.

The status layer adds `StatusSpellTests`, which resolves every new slot through
`Spells.Find` (a guard against a misspelled `skill_table` name), then pins each routine: the
four cures including a failed dispel, the five detection spells by bit and duration, the two
buff ladders, haste's halved self duration and its refusal, the two refresh wordings,
invisibility on a character and on an object, mass invisibility, the two protections refusing
each other, blindness and poison landing and being saved against, plague's three-quarter level
and undead immunity, the plague tick's damage and its mana and movement cost, the spread to a
low-level bystander, the level-one strain that does nothing, and the tick chain where the
plague silences the poison.

The item layer adds `ItemCastTests`, which drives the three verbs with a scripted generator: a
scroll firing its spell and being destroyed either way, its level and type refusals, a
brandished staff reaching every occupant its spell can target and dying on the last charge, a
wand spending a charge, fizzling on a bad roll, and exploding on the last, and `ObjCast`'s own
fallbacks and refusals including the safe-room one.

The offensive layer adds `OffensiveSpellTests`, which resolves every new slot through
`Spells.Find` and then pins each routine: the acid blast that starts a fight and halves on a
save, the lightning bolt ladder and its silent first rungs, colour spray's two branches (blind
on a failed save, sighted and still hurt on a successful one), flamestrike, the three wound
spells in rank order, `harm`'s hundred point cap and its fifty point save cap, both halves of
`dispel evil` and `dispel good` (the caster turned on, the protected alignment, the neutral
victim, and the burn), earthquake reaching the room while sparing the flying, echoing to
another room of the same area, and sparing its own caster, chain lightning arcing to a second
victim and grounding out through the caster when the room is empty, `dispel magic`'s saving
throw and its sanctuary shield, and `cancellation`'s refusal, its ladder that runs without a
spell-level save, and its report of a failure. The class's victims are mobiles with five
hundred hit points rather than players, because damage between two players runs through the
clan and player-killing gate in `Fight.IsSafe` and would silently deal nothing.

The affect tail adds `UtilitySpellTests`, which resolves every new slot and then pins each
routine against the live numbers: calm stopping a fight and the same calm giving up when the
room outweighs the caster or when an undead bystander blocks it, sleep laying a victim down and
refusing one three levels above the caster, slow draining dexterity and dispelling a haste
instead of stacking with it, weaken draining strength, stone skin hardening armour class and
refusing a second casting, charm person taking a follower and being refused inside a lawful
room, faerie fire outlining a target, frenzy wrapping an ally in three affects while refusing
another faith and a calm mind, change sex moving a victim to the other sex once, and heat metal
saying so when the victim saves, dropping a piece when it does not, and sparing a fireproof one.

The clerical tail adds `ClericSpellTests`, which resolves every new slot and then pins each
routine: the glow on a carried object and the light ball on the floor, the barometer moving both
ways and the question when the word is neither, the five creations with their values and timers,
water filling a flask and refusing a sword, the seven alignment lines by band, mass healing that
reaches the caster's own kind and not the monster beside them, the fifty one mana, the two
ventriloquism lines, the quest point, farsight and its second-casting refusal, the silent voodoo
shield, a body part becoming a doll and a monster's part being refused, ray of truth burning an
evil victim and sparing a good one and turning on an evil caster, demonfire burning and cursing
and turning on the unworthy, holy word filling its own faith and striking the rest, energy drain
taking experience, mana, and movement, and recharge refilling a wand and exploding the one it
fails on. Two of the cases are worth remembering: damage between two players stops at the clan
gate, so any smiting test needs a monster, and the caster is not exempt from their own
ventriloquism.

The travel family adds `TravelSpellTests`, which resolves every new slot and then pins each
routine: pass door's affect and its second-casting refusal, word of recall to the right temple
for each alignment and its two refusals, teleport to a drawn room with the draw made a fact of
the scripted generator, the teleport that gives up when every room is refused, summon pulling a
victim across the world and refusing a fighting or safe one, portal raising a gate and spending
the stone, its refusal without one, nexus raising two gates that point at each other, locate
object reporting a room, a carrier, and a failed roll, and the four `enter` cases. Two of those
cases caught a fixture bug worth remembering: a world whose start room shares a vnum with the
temple makes a recall look like it worked while moving nobody.

The shields add `ShieldSpellTests`, which sets each of the three bits through the spell and its
NPC refusal, then drives a real blow through `Fight.OneHit` with a scripted nineteen: the blow
lands, the reflection fires, and each shield's damage lands at a fixed point of its range
(thirteen of cold, eighteen of fire, twenty three of lightning). Two more cases pin the guards,
a defender wearing the same shield leaving the attacker untouched and a missed blow reflecting
nothing.

The last sixteen rows add two classes. `UncategorizedSpellTests` resolves every new slot and then
pins
call lightning's two weather refusals and its player-monster line, faerie fog revealing a hidden
bystander while sparing the caster, staff, and anyone who saves, gate's four refusals and the move
it makes when they pass, floating disc's capacity, timer, and float slot with the piece it cannot
displace, empower's five branches including the mana ladder and the potion-versus-scroll choice,
resurrect's corpse and existing-pet refusals and the zombie it builds from both, conjure spending
one charge and destroying an exhausted stone, animate's vnum bounds and the name it copies from
the body part, the two gun spells' ranges, and transport doing nothing at all.
`BreathSpellTests` covers the five breaths: the aimed hit against the cone's splash, the cloud
that spares the breather, gas souring the food on the floor, acid etching worn armour and charging
the wearer a point in each of the four slots, and a cone with no target that says its line and
stops.

## Objects in the world

The death and loot layer adds `LootTests`, which covers the money factory's choice of
prototype and its weight, the corpse `make_corpse` builds and what moves into it, the body
that leaves nothing, the player corpse that remembers its owner and halves its purse, the
death cry reaching the next room, the loot-rights refusal and the owner's exemption, and the
five verbs: `get` banking coins, `drop` building them, `give` moving them, `split` dividing
them, and `sacrifice` paying for them. The world helper registers the limbo prototypes the
money and corpse code needs, because a real world loads them from `limbo.are`.

The shop layer adds `ShopTests`, which pins the `get_cost` arithmetic (the profit rates, the
twin discount, the wand charge scaling), the `list` columns for a stocked line and an unlimited
one, `buy` moving both the item and the money with its stock, affluence, level, and count
refusals, `sell` paying the sell rate and refusing what the shop will not take or cannot afford,
`value` quoting without moving anything, the shopkeeper's protection in `is_safe`, and the money
changer's refusal that hands the coins back.

The equipment layer adds `EquipmentAffectTests`: the armour contribution by slot and the
zero it gives a non-armour object, a prototype affect applied on wear and undone on removal, an
enchanted object ignoring its prototype list, an instance affect applied and removed, the light
count going up and down, a full slot being refused, and the four object spells: bless setting
its flag and affect, bless dispelling a curse, curse setting evil, fireproof and its second-cast
refusal, and remove curse clearing a no-drop flag, refusing a no-uncurse object, refusing an
unblemished one, and lifting a carried object's curse. One test casts `bless` at an object
through the interpreter so the object target path is covered end to end.

The enchantment layer adds `EnchantTests`. Both spells are one roll against a failure
percentage, so each test pins the percentage first and then picks the roll that lands in the
branch it wants: the two type refusals, a worn piece refused, the ordinary and exceptional
successes with their amounts, the "nothing happened" band, the strip that clears every affect
and flag, and the destruction that takes the object out of the world. It also covers the two
things only an enchantment does: lifting the prototype's affects onto the object, and raising
the piece's level. The armour is worn afterwards to show the enchantment's point of armour
class arriving through the ordinary equip path, and three cases drive `cast` itself for the
object-target wiring, the missing name, and an object the caster does not carry.

The object layer adds `ObjectDecayTests`, which pins `obj_update`: an object without a timer
left alone, the countdown of one per tick, extraction at zero with its default line, the
message for each item type in the switch, the three floating-container wordings, a player
corpse and a floating container spilling their contents into the room while an ordinary
container takes its contents with it, a shopkeeper banking a fifth of the cost in silence,
the holder-only and room-wide announcements, an object inside a container decaying with no
line, and the affect countdown with its one-in-five level fade, its wear-off line, and its
removal even when the object has no timer.

## Communication and clans

The communication layer adds `CommCommandTests`, which checks each verb's reach and its
refusals: a tell landing and setting the reply address, a tell reaching a player two rooms away
and refusing a mobile there, the AFK hold with its count and its `replay` drain, the deaf and
quiet refusals on both sides, `reply` answering the last speaker, a gossip reaching every
listener but a silenced one and a mobile, the channel toggle costing lag, the profanity screen
with its immortal exemption, a yell stopping at the area border while a shout crosses it, an
emote reaching the room and the actor, a group tell reaching only the group, an immortal line
reaching only the immortals, the corner room, and the `channels` listing.

The clan layer adds `ClanCommandTests`: the talk channel refusing a clanless character and a
loner, its toggle, its reach to a clanmate and its silence for an outsider and a silenced
member, the revoked-channel refusal, and `clan list` printing its frame with no member counts
because the source's roster is never built. It covers the gossip channel's clanless refusal,
its reach to every clan and to immortals, its toggle and lag, its two screened words, and its
quiet refusal. Then the administration: `clead` promoting and demoting, `guild` setting a clan
and clearing it with `none`, an unknown clan, and the ban on pkill clans, and `member` in both
of its halves, including the two level floors, the expulsion, the leader who cannot be expelled,
the member of another clan, and the three answers an uninvited character can give. `noclan`
bans, clears the membership, saves, and refuses an equal trust. Four cases drive `wear` against
the `equip_char` use check, and one rounds the three clan fields through the save document.

## Configuration and clocks

The configuration layer adds `ToggleCommandTests`: the toggle shape both ways, the mobile
refusal, `autolist`'s column and three footers, each display toggle against its communication
bit, and `prompt` in its four forms (toggle, `all`, plain text with its trailing space, the
fifty character cut, and the reset appended after `%c`). Its second half covers what the corpse
kept for later: an inventory-flagged object destroyed rather than buried, a floating object
falling to the floor, a doomed floating object evaporating and scattering what it held, and the
poison flag a body part inherits from a poisonous body.

The regeneration layer adds two classes. `RegenerationTests` pins the three gain functions
against figures worked out by hand from `update.c`: the mobile position ladder, the
`AFF_REGENERATION` double, a room rate of forty-five, a piece of furniture at forty-five, a
non-furniture object that must be ignored, the poison, plague, and haste divisors, the cap at
the missing pool, the player stat formula by position, the mana class that does not halve,
the fifteen point movement floor, and dexterity while sleeping or resting. It also pins
`gain_condition`: the forty-eight ceiling, the repeat announcement while a counter sits at
zero, sobriety only from a non-zero drunk counter, the frozen -1 counter, and the mobile and
immortal exclusions. `CharUpdateTests` drives the whole tick: regeneration and the pin at the
maximum, a stunned character standing back up, a character below stunned regenerating
nothing, a torch burning from two charges to extraction with its flicker warning, a mobile
torch left alone, the hunger, thirst, and sobriety lines, a large character eating twice as
fast, and an immortal left well fed.

The clock layer adds `WeatherClockTests`, which pins the hour and the day, month, and year
rollover, the four sun phases with their lines, the two boot-time ladders for the sun and the
sky, the six sky transitions, the pressure and change clamps over two hundred hours, the cold
month threshold, the audience rule (awake players outdoors only), the day and month tables,
and both commands, including the fixed clock the `time` command reads for its system line.
`ShopTests` gained the three opening-hour cases. The day and month names and the ordinal rule
are data in `GameCalendar`, so a name change is a one-line edit rather than a hunt through a
command.

`PlayerClockTests` covers time played without a socket, because every routine on the clock takes the
timestamp as an argument: the age at five points of the twenty-hour year, a banked total with a live
session on top of it, a session that runs backwards being clamped, a character who was never stamped
reporting only the bank, the partial hour being truncated, the session stamp leaving the bank alone,
the level stamp using the whole total rather than the bank and being skipped when no clock is given,
the save banking the session without mutating the character, two saves in one session writing the
same total, a mobile staying at zero, and the save round trip restoring both keys. `LoginPersistenceTests`
then drives the real path: a character created through every login state has a `Logon` stamp and a
`score` sheet that reads seventeen, and a save after that login carries the session it has spent.

`TickHousekeepingTests` covers the clock work on the pulse loop: the `TICK!` line reaching only the
staff who subscribed to it, the noon rollover resetting the peak, expiring a stale note and queueing
one board save, an afternoon `count` that only sets the flag, a second morning `count` that does not
repeat the housekeeping, the sweep taking its count from the head rather than by age, and the four
staff boards being left alone.

## Parties, followers, and gates

The party layer adds `GroupTests`, which drives the five verbs through `Interpreter` and calls
`Followers` and `Fight.RawKill` directly where the verb is not the entry point: the follow that
sets a master and clears a leader, the five refusals, the self-follow that stops instead, the
`nofollow` toggle that also releases what it was holding, the order that reaches a charmed
follower and refuses an uncharmed one, the `delete`, `mob`, and `reroll` blocks, `order all`,
the group join, remove, and listing with its column format, both halves of the fourteen level
spread, the charm and following-somebody-else refusals, and the death that releases followers
and re-parents a group. Two of those cases began as regressions: `follow <own name>` and the
`order` blocks were both silently broken, because `RoomSearch` skips the searching character
and because `ArgumentReader.Word` returns the word it reads rather than the remainder.

`FollowerMovementTests` covers the tail of `move_char` and of `enter_exit`: a charmed companion
dragged through an exit, a sleeping one stood up first, an uncharmed sleeper and another
master's follower left where they are, a follower that cannot see the destination, the
aggressive mobile held outside a law room by both routes, a follower's own follower arriving
two steps behind, the circular move that drags nobody, and a corpus probe that walks a charmed
mobile through the first open exit it finds in the shipped areas.

`ChainGateTests` covers `randomize_entrances` and the walk behind it: the boot pass hanging the
chain over a room it can actually reach, the chain giving up on a low roll and drifting on a high
one, each room hearing only its own half of the drift, a clan gate refusing a law room, the
reciprocal pair with its direction words, an old pair being dropped before a new one is hung, the
`exits` listing showing a gate where the room has no exit, walking through one, refusing a plain
object that happens to answer to the direction, the chain sentence in `look`, and a corpus probe
that room 7914, both gate prototypes, and the drift itself all survive the shipped areas.

## Quest rules and announcements

The quest rules add cases to three existing classes. `CombatCommandTests` gains a `Duel` fixture, two
players in different fighting clans at the same level, and pins `IsSafe`'s two quest refusals,
`IsSafeSpell`'s silent pair, and the voodoo doll that still wins over both. `LootTests` pins
`LootRights.CanQuest` and the one-quest-item rule on `get`: a second quest item refused, an ordinary
item taken alongside one, a first quest item allowed, and a mobile passing through because it has no
descriptor. `WhoCommandTests` pins the `[{GQ{x] ` marker, the `who` description replacing the race
and class columns, the global quest line above the count, and a mobile being left out of the count
that the source takes from the descriptor list.

`WiznetLineTests` covers the five announcements that no command row owns, and every case asserts both
halves: the line reads the way the source writes it, and it reaches only the readers who asked for
that class of news. The area pass is driven through the real `AreaResetHandler`, so the callback from
`AreaUpdate` is covered as well as the line; the level gain through `LevelUps.Announce` with a
hand-built grant, including a batch that reports `level 4!` before `level 5!`; the two `noclan`
lines through the interpreter, with a reader who hid penalties behind `WIZ_SECURE` hearing nothing;
the failed theft through `steal`, which needs two clan members and a mark seven levels up so the
attempt fails whatever the roll does; and the burnt offering through `sacrifice`. The staff
inspection additions pin the other two loose ends: a mobile dump reads `Count: 1  Killed: 1` after
one of two clones dies, and `string mob <mob> spec spec_breath_f` binds `SpecFun.BreathFire` while an
unmatched word leaves the bound procedure alone.

## Special procedures, procs, and music

The special procedures add `SpecProcTests`, which resolves every name in the table through
both lookups, assembles the shipped corpus and asserts that all 532 named mobiles bind and
that no name is unknown, and then drives each family through `SpecProcs.Run`: the dog eating
a corpse and leaving a player body, the janitor taking one piece of trash, the thief both
caught and unseen, the backstab-and-rob, the troll and ogre goading each other and backing
down for the watch, the patrolman choosing the stronger fighter and blowing a whistle across
the area, the guard and the executioner yelling at a twit, the dragon breathing on its
opponent and doing nothing when it has none, the breath picker, the judge's single spell, the
adept's healing word, the clan adept ignoring another clan, the dog relieving itself, and the
mayor starting and skipping his walk. A scripted value of zero takes the first branch of
every roll, and the two cases that need a different branch say so.

The procs add `WeaponProcTests`, which equips a level forty weapon and drives `OneHit` with one
scripted value chosen so the attack roll lands and every saving throw the procs make fails. Each
of the five bits gets a case: the envenomed blade poisoning at once and wearing its own venom
down two levels a hit, the vampiric blade paying the attacker back, and the three elemental bits
blinding, chilling, and dazing. The effects are also driven directly, where a scripted one keeps
the one-in-five object save from firing while still beating a high chance: a potion burning, a
flask shattering, a wand exploding, a burn-proof piece surviving, an unrecognised type left
alone, and the thirst and hunger counters moving on a character.

The jukebox adds `PlayCommandTests`, which parses the shipped `ROT1_4Src/area/music.txt` and pins
sixteen songs, the first and last title, and the line count of the first song, then drives the
parser's own limits (the `#` end marker, twenty songs, a hundred lyric lines) and the book's
prefix lookup. The verb half covers all four refusals, the queue and its reset line cursor, a
whole typed phrase matching a title, the fourth queue slot, both listings including the
`play list word` quirk that filters nothing, and `play loud` on the channel. The handler half
drives `MusicHandler` through a title, its lyric lines, the queue scrolling forward when a song
ends, the title-then-bop pair a box emits, the quiet and musicless filters on the channel, a box
that is not playing, and an empty room that advances the song in silence.

`mock` and the voodoo dolls add two more classes. `MockCommandTests` covers the four refusals, a
swing that lands (nothing lost, no fight started, nobody moved), a swing that misses and reports
zero, the self form, an immortal measuring a mobile, and one equivalence case worth knowing
about: it builds two identical worlds, runs the same seed through the real pipeline in one and
through `mock` in the other, and asserts the number the mock names is the number the real blow
took. That case is what keeps the shared arithmetic honest. `VoodooTests` covers the doll that is
not held, the syntax lines, the shield a pin hangs and the health it leaves alone, the second pin
being refused, the three target refusals, the trip and both throw outcomes (a wall for a victim
who is fighting, a move through a scripted exit otherwise), `RemoveDolls` timing only the dolls
that name the buyer, both prices the priest charges, and the clan exemption `IsVoodood` grants.

## The read path and the pager

The read path adds `ReadOnlyCorpusTests`, which is the regression test for the whole file-to-database
migration. It copies `ROT1_4Src/area`, `content/`, and a one-line legacy `wizlist.txt` into a
temporary root, removes write permission from every file and directory in it, and points a host at
that copy through `ReadOnlyCorpusServerFactory` (the probe factory that takes the database path
from its caller, so the rows can be read back after the host stops). One case is a whole session: a
seeded level 110 immortal logs in, runs `asave world`, posts a note, files a `bug`, runs
`wizlist add`, and quits, and the test then asserts every one of those is a row and that a SHA-256
of every corpus file is what it was before the boot. The other boots twice over one database and
asserts the legacy roster is imported once, so a second boot reads the table rather than the file.
On Windows the permissions are skipped and the hash comparison carries the test; on Linux, which is
the deployment target, a store that still opened a file for writing fails here rather than on a
builder's disk.

The pager adds `PagerTests`, which builds a real `DescriptorData` on a playing session and reads
the frames the writer commits. It covers the first page and its length, an empty line asking for
the next page, a word cancelling the rest, a second `Page` replacing one that is still waiting, a
listing that fits arriving whole, a page length of zero sending everything, a break pair counting as
one line, and the point that matters most: a masked session flushes no game prompt, so the password
prompt is the only thing on the line. The settings rows add cases to `PreferenceCommandTests`
(`scroll` reporting, setting, zero, a non-number, and both bounds, plus `password` handing the
exchange to the sink and being silent for a mobile) and to `StaffRecordCommandTests` (`wedpost` in
both directions, the syntax line, an absent name, and that the flag is not persisted).

## The world's collaborators

`MudWorld` is one type split into five partials, and the unit suite has one class per
partial rather than one class for the whole world. `RegistryTests` covers the content
lists: an area registering every prototype kind, the follower scan over the
character list, and the character-id counter. `IndexTests` covers the vnum lookups
and the corpus that defines a vnum twice, where the first definition wins and the
diagnostics record the rest, plus the oldest-live-copy rule for objects.
`ActionQueueTests` covers the cross-thread queue: order, the drain limit, a
negative limit, a null action, and the three cases of `WaitForActionAsync`.
`StateTests` covers the ambient state and its ownership: the source defaults a new
world starts with, `Sunlight` reading through to `Weather`, `NowSeconds` from an
injected clock, two worlds keeping their own flags and clock, and two worlds
rolling from their own generators. The prompt and paging bytes are
`PromptByteTests`, which compares exact strings including the `\r\n` a non-compact
prompt begins with.

## The game help manual

`HelpManualTests` is the gate on `docs/game`, and it is the one class in the
suite whose subject is a set of Markdown files. It loads the help data the way
`WorldBoot` does, corpus in listing order then the licence overlay then
`content/game-help.are`, and then reads every `###` section out of the manual.
Four cases: every record appears exactly once (pinned by level plus keyword
list, which is what separates the two `steal` records and the two `rot`
records), every reproduced body keeps the source's word sequence after the
colour-strip and escape transforms are undone, every entry cites a real help
file, and the keyword index has one row per record and links to pages that
exist. It catches the failure the generator cannot catch itself, which is a page
edited by hand after it was generated.

`ExtraHelpTests` covers the five records the corpus does not list. It asserts
the shipped file parses to five topics at the right levels, that the `justice`
record kept its keyword line and its body (the upstream copy is missing the
tilde, so a regression here reads the next section header as a number), that a
boot appends the five so `help story`, `help surrender`, `help justice`,
`help predators`, and `help darkness` all answer, that a corpus keyword still
beats an extra one, and that a missing extra file boots anyway.

## Test architecture

`tests/RotMud.TestKit` holds what the suite shares: `TestWorldBuilder`,
`TestAreaBuilder`, `TestCharacterBuilder`, and `TestCommandRunner`; the
`RecordingSink`, `NullSink`, `FakeServerControl`, `FakeBanControl`, `ScriptedRandom`,
`FakeClientSocket`, `FakeTimeProvider`, `FakeAuthenticator`, `FaultingDatabase`,
and `CapturingLogger` fakes; and `TempDatabase`, `TempDirectory`, `FixtureCorpus`,
`ProbeServerFactory`, and `ReplFixtures`. `CommandFixtures` is a one-page facade
over the builders, so the command tests keep their existing calls.
`FixtureCorpus` resolves the checked-in corpus under `tests/fixtures`, returns
boot options, boots it, and records the expected counts (2 areas, 2 rooms, 2
mobiles, 3 objects, 5 stored resets, 1 shop, 1 special, 4 helps, 1 imported
note). `TempDatabase` takes an optional `MigrationCatalog`, so a fixture pair
can be applied without the shipped schema.

Phase 12 adds the classes that guard the harness itself. `ArchitectureTests` is the
source scan: `Random.Shared` only in `GameplayRandom`, no local wall clock, no
`Console` outside host wiring and the last-resort log line, no project-reference
cycle, no LINQ or substring work in the Core and IO hot paths, and
`InternalsVisibleTo` only for test assemblies. `CompositionTests` builds the
service graph with `ValidateOnBuild` and `ValidateScopes` and reads the health
snapshot; `ConfigurationTests` pins the option binder from memory, including the
compiled defaults an empty configuration yields; and `ContentPathTests` pins the
path resolver and the repository-root search. `HostWiringTests` is the integration
half of the same subject: it reads the shipped `appsettings.json` and calls the
health endpoint over a temporary database. The seam tests are `ClockInjectionTests`
(area and report stamps), `OriginPolicyTests` (the upgrade decision),
`PolicyTests` (the production floor and the cheap test profile),
`FakeTimerTests` (a scripted pulse loop, and the 3 s violence and 60 s tick
periods reached from 250 ms pulses), and `AreaFileSourceTests` (a world booted
from in-memory text). `StageOrderTests` pins the six-stage
command chain: the source order, each stage's consume and continue branches, the
first-consumer stop, and the OLC literal fallback. `SessionConnectionLoopTests`
drives the transport over a scripted `IClientSocket`: fragment reassembly, the
byte, line, and control-frame limits, the pair a frame carrying two lines
queues, invalid UTF-8 and NUL, the line error, an unknown protocol, a
pulse-loop close code, both drain deadlines, and the close handshake. It is the
sole home of the frame-level cases; `WebSocketTransportTests` keeps only the
journeys that need a real listener, from the server hello to the close
handshake, plus the origin check that runs before there is a socket at all.
`StaticSiteTests` sits here with the other probe hosts rather than in E2E,
because the pipeline is in memory: it pins what a browser cannot tell the suite,
the script order, each asset's media type, and the client's message names, and
leaves the load-connect-banner journey to `TerminalJourneyTests`.
`FaultTests` covers the `IDatabase` seam: delegation by
default, a migration fault, a busy open, a cannot-open, an I/O fault, and a
corrupt character document. `RoundTripTests` is the one class that follows a
builder's edit the whole way, and it exists because neither half could see the
join: the unit editors stop at the prototype and `AreaSaveTests` starts from a
prototype it built itself. It edits a room's title, rates, description, extra
description, and a flag, and an object's short description and a value slot,
writes each through `AreaWriter`, loads the text back with `AreaLoader`, and
asserts the reloaded prototype carries the change; the last case opens the editor
on the reloaded area and reads the edit back out of `show`. `HealthEndpointTests`
calls the handler with a temporary database and pins the document a probe reads,
including a second case that publishes room and area counts first. `Properties` adds six FsCheck classes for flags, dice, currency,
keywords, ANSI, and the area lexer; `Bounded` holds their shared generators. `FixtureCorpusTests`
covers the checked-in corpus:
the boot budget and the known counts with empty diagnostics and one imported
note, the three licence help entries below player level, and the fixture
migration pair applying and reverting. `TestLayoutTests` guards the test tree
itself: no test attributes outside `tests/`, a test namespace on every file, one
uniquely named `*Tests` class per file with tests, no test-to-test project
references, every test project listed in `RotMud.slnx`, every test project
non-packable with the xUnit runner, every project under `tests/` named in the
classification manifest, and every file under `tests/` classified in it.

Two classes hold the regression corpus in `tests/golden`. `RegressionGoldenTests`
reproduces six families of committed documents and compares each one exactly: a
levelled character's save document and a new character's, the fixture area loaded
and written back, five prompt cases (the default, the AFK override, a colour
prompt, and the mortal and immortal token sets), one row per ANSI transform case,
every ordered command-table row with its gate fields, and the help keyword index a
boot builds from `help.are` and `content/licensing.are`. A differing line is
reported with both sides and the lines around it, `ROTMUD_GOLDEN_REFRESH=1`
rewrites the files so a deliberate change is a reviewed diff, and
`EveryGoldenFileHasASubject` fails on a golden with no case and a case with no
golden. `LedgerMapTests` maps each closed Phase 11 entry to the case that would
fail if the defect returned, and checks the map against the roadmap's entries, the
entries' own words, and the fact names declared under `tests/`, so a missing
mapping, an invented one, and a renamed case are each a failure. The names are
read from the sources rather than reflected from the unit assembly, because a
guard belongs to whichever classification the fault showed up in: the ledger's
last five entries were harness faults, and their cases are E2E journeys and a
Performance gate test.

## Journeys

One journey is a shell script rather than a class: `tools/ws-journey.sh` reads `tests/ws/journey.steps`
and drives the server with `websocat` in another process, asserting the binary hello, the login
state walk, the password masking, a prompt after every command, the pager advancing and cancelling,
and the line-too-long refusal, then closing with 1000 and keeping the transcript under
`artifacts/ws`. It is the only probe whose record is meant to be read rather than pass or fail.
`tools/repl-journey.sh` does the same for the C# session over a pty: `tests/repl/journey.steps` signs
in as `admin`, evaluates against the live world, spans a submission over two lines, survives a
compile error, and leaves with `:quit`, then fails three logins to reach the attempt limit and
reconnects to prove the listener still serves. It boots the host once without the option to assert
the session is off by default.

Four classes drive a client rather than a class under test, and they live under
`tests/RotMud.Tests.E2E/Journeys` over the shared `BrowserJourney` fixture, which
opens the page, logs in, submits a line, and reads xterm's buffer. `TerminalJourneyTests`
is the seven browser journeys from 12.26. `CharacterCreationTests` walks every
creation state by typing, checks that the password never reaches the buffer, and
relogs to prove the character persisted; it also pins that a short password is
asked for again. `PlayAndSaveTests` seeds a stored character, sets a title in the
client, saves, quits and relogs to read it back, and checks that a refused command
leaves the session playing. `ReplJourneyTests` is one operator session over the
kit's `ReplSessionHarness` on an ephemeral port: sign in, evaluate, keep a
variable, read the world, survive a fault, leave, and prove a refusal costs the
attempt rather than the listener. What none of them judges is
[the QA checklist](qa-checklist.md).

## Related

- [Testing](testing.md): how to run the suite, the layer table, the determinism
  rules, the corpus probe, the security tests, benchmarks, and CI.
- [Command implementations](../reference/command-implementations.md): what the
  verbs these tests drive actually do.
- [Engine mechanics](../systems/engine-mechanics.md): the rules the combat and
  affect tests pin.
