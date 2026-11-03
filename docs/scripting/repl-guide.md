# Admin REPL and Debugging Guide

**Status:** operator guide for the live C# REPL, current through milestone 7.6.
Everything it describes is in: the session and its globals (7.1), the loopback
listener (7.2), the in-game `eval` command (7.3), the thread-safety review (7.4),
the credential gate (7.5), and the development `admin` account with its `.env`
reader (7.6). Nothing in `ROT1_4Src/` answers this: RoT 1.4 has no evaluator, so
the REPL is a port addition rather than a port, and the contract below is the
design rather than a citation.

Read it in three parts. Sections 1 to 4 are the contract. Section 5 is a
reference to everything a session can name, which is where to look when a
submission will not compile. Section 6 is a set of recipes for the problems an
operator actually meets, written to be pasted rather than retyped.

## 1. What the REPL is for

The REPL evaluates C# against the live world. It exists for operators who need
to inspect or repair state without restarting the server: finding a stuck
mobile, repairing a room, checking a player's flags, or measuring a figure the
combat pipeline just produced.

It is not a scripting surface for untrusted users. The socket binds to loopback
only and asks for an immortal account password before it answers anything, and
the in-game entry point requires immortal access as well.

There are two ways in, and everything after this section applies to both:

- Outside the game, over the loopback socket, after signing in as an immortal
  (section 2).
- Inside the game, with `eval <expression>` at `HighImmortal` (section 7).

A developer with no immortal character uses the development `admin` account
instead (section 2.1.1). Every recipe in section 6 works there unchanged, because
the account's character is an ordinary `Character` at `Levels.Implementor`,
sitting in the world like any other.

## 2. Connecting

Two entry points hand out the same kind of session:

| Entry point | How | Gate |
| --- | --- | --- |
| Loopback TCP | `nc 127.0.0.1 4040`, then a name and password | An immortal account (`Levels.Immortal`, 102) whose character is already in play |
| In-game command | `eval <expression>` | `Levels.HighImmortal` (105) |

Both are built by `RotMud.Server.Repl.ScriptSessions`, so neither can drift from
the other in what `World`, `Self`, `Dump`, and `Announce` mean. What differs is
ownership: a socket session belongs to the connection and is thrown away when it
closes, while an `eval` session belongs to the character and outlives one
command.

The listener binds `127.0.0.1` explicitly. Never bind `0.0.0.0`; the bind address
is the first boundary, and every accepted peer is checked against
`IPAddress.IsLoopback` again so a widened bind address still refuses strangers.
`ReplLogin` is the second boundary, and section 2.1 is what it asks for.

It is also **off by default**. The socket evaluates C# inside the running world,
so an operator turns it on rather than inheriting it:

```bash
RotMud__Repl__Enabled=true RotMud__Repl__Port=4040 \
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

`RotMud:Repl:MaxSessions` caps how many sessions may be open at once (four by
default); the fifth connection is answered with a refusal and closed. A port
already in use is logged and the game starts anyway, because a taken port must
not cost an outage.

## 2.1 Signing in

The listener asks for the same credentials the game checks, before it writes
anything else:

```
Name: tester
Password: ********
RotMud C# session over the live world. :help lists the session commands, :quit closes it.
> 
```

Both prompts are written without a line terminator, so a client sees them as they
arrive rather than after a newline. The password is not echoed back, because the
socket is not a terminal and there is no echo to switch off.

Rules the gate keeps:

1. **Nothing is written and no `ScriptHost` exists until the credentials are
   accepted.** The banner is the first line of an open session, not of a
   connection.
2. **The check is the game's own.** `ReplLogin` calls `ILoginAuthenticator`, which
   is `PersistentAuthenticator` (Argon2id over the `characters` table) in a
   normal deployment, on the session's own task rather than the pulse.
3. **Only staff get a session.** The character behind the name must hold
   `Levels.Immortal` (102) or more. `admin` is `Levels.Implementor` (110); there
   is no separate operator bit.
4. **A refusal says nothing.** A wrong password, an unused name, a document this
   build cannot read, a mortal, and a staff character who is not in play are all
   answered with the same `Login refused.` line. The prompt cannot be used to
   learn who is online or who is staff.
5. **Attempts are bounded.** Three failures close the connection, and a login
   that has not completed in thirty seconds is closed with `The login timed out.
   Session closed.` A blank name or password counts as an attempt. Both limits are
   `RotMud:Repl:MaxLoginAttempts` and `RotMud:Repl:LoginTimeout`.
6. **The session attaches to a character already in play**, rather than hydrating
   one: the port has no way to attach a character outside the login flow, and a
   submission that names `Self` needs a body the loop is already driving. Sign in
   to the game first, then open the session as that character.
7. **The session ends when the character leaves the world.** A character who
   quits or is taken out of their room leaves `Self` pointing at a detached body,
   so the session answers `Your character has left the world, so the session is
   closed.` and stops.

An operator with `RotMud:AllowAnyLogin` set is a special case worth knowing: the
password is no longer the boundary there, because that authenticator accepts any
password and returns a transient character. The rank gate and the in-play rule
still apply, so a development session can only attach to a staff character who is
already logged in.

### 2.1.1 The development `admin` account

A developer usually has no immortal character, so one environment gets an
exception. With `ADMIN_PASS` set (in a `.env` beside the content root, or in the
environment) **and** the host environment exactly `Development`, the name `admin`
opens a session with that password and nothing else:

- The character is a transient `Levels.Implementor` (110) built in
  `RotMud:StartRoomVnum`, joined to the world the way a login joins one, and
  released when the session ends. It is never saved, so no `admin` row can survive
  to be honoured by a deployment that would accept it.
- A stored or in-play character named `admin` is never shadowed; the development
  login is refused instead. One development session at a time, and the name is
  reserved in the game as well, in any letter case, so no player can create a
  character that the account would have to sit on top of.
- Staging counts as deployed: any environment name other than `Development`
  refuses the account exactly as it refuses an unknown name, and the startup log
  says the value is being ignored.
- The password is compared with `TokenComparer`, so a guess costs the same however
  wrong it is, and it never reaches a log line or anything `ScriptGlobals` can
  read.

Everything else about the session is unchanged: same gate, same attempts, same
timeout, same pulse-bound submissions. The point is to exercise the production
path, not to take a shortcut around it.

## 2.2 The wire protocol

One line per write, once the session is open:

```
Name: tester
Password: <the account password, which the server never writes back>
RotMud C# session over the live world. :help lists the session commands, :quit closes it.
> 1 + 1
2
> if (true) {
... Dump(7);
... }
7
> :quit
Session closed.
```

The prompt is a line of its own rather than a bare marker, because a socket is
not a terminal: a client can read the stream without guessing where a write
ended. `> ` means ready for a line, `... ` means the submission is still open.
Input is UTF-8 with `\r` trimmed; output is UTF-8 with `\n` terminators. A
buffered submission is capped at 8 KiB, and one that grows past it is discarded
with a line saying so.

### 2.2.1 One line is one submission, unless something is still open

The session decides with a bracket scan. A line that leaves a `{`, `(`, `[`, a
verbatim string, or a block comment open asks for `... ` and buffers; anything
else is compiled exactly as it stands. Two habits follow, and both are worth
learning once:

- **An `if`, `foreach`, or `for` carries its brace on the same line.**
  `if (mob is not null) {` asks for more. `if (mob is not null)` on its own is a
  complete line, so it is compiled alone and the compiler rejects it with
  `Expected expression`.
- **A fluent chain stays on one line.** `World.Characters` on its own is a
  complete expression, so it runs before `.Where(...)` ever arrives. Keep the
  whole `.Where().Select().ToList()` on one line, however long that looks.
- **A block holds statements, so it has no value.** `if (true) { x + 1; }` is
  `CS0201`, because a bare expression is not a statement inside a block. Print
  from inside with `Dump(x + 1);`, or bind a variable in the block and read it
  after the `}`.

The recipes in section 6 are written to those three rules, so a block can be
pasted line by line without editing.

Level gate note: `.github/copilot-instructions.md` allows `LEVEL_IMMORTAL` or a
higher gate as a deliberate port choice, and this row takes the higher one.
`eval` requires `Levels.HighImmortal`, which is the source's own `IMMORTAL`
macro (`MAX_LEVEL - 5`), not the first immortal level. The source has no `eval`
row to copy, so the gate is chosen for the work: a submission compiles and runs
C# on the pulse loop, and that is not something to hand to every rank that can
read staff output.

## 3. Session model

- Each connection owns a `ScriptHost`, and each host owns one Roslyn
  `ScriptState<object>`. Definitions and `using` directives persist for that
  session.
- **Compilation and execution cannot be split.** Roslyn's public scripting API
  carries state forward only through `ScriptState<object>.ContinueWithAsync`,
  which compiles and runs in one step; a `Script` built with `ContinueWith` and
  then run re-executes every earlier submission in its chain. The caller
  therefore picks the thread: `Submit` runs a line inline, and
  `SubmitOnPulseAsync` queues the whole submission on the world's action queue.
- **Both entry points reach the loop the same way.** `eval` queues through
  `MudWorld.EnqueueAction` and delivers the result as game lines on a later
  pulse; the loopback session calls `SubmitOnPulseAsync`, which queues the same
  way and awaits the answer on its own task. Section 3.1 has the detail.
- A compile therefore runs on the pulse whichever entry point asked for it. A
  single expression is a few milliseconds, but it is a real cost and it is the
  reason both paths are gated.
- `eval` keeps one session per character rather than one per command, so a
  definition survives into the next `eval` and dies when the character quits. The
  sessions are held in a table keyed on the character weakly, so a logout drops
  the session and every variable in it with the character.
- One submission runs at a time per host. A second caller that arrives mid-run
  is refused with `A submission is already running in this session.` rather
  than queued, because two lines sharing one `ScriptState` would interleave
  their variables.
- A submission that fails to compile leaves the state untouched, so a typo never
  costs the operator the session. A submission that compiles and then throws
  keeps the variables it defined before the fault, which is what an interactive
  prompt does, and reports the exception as a diagnostic line.
- An unfinished line comes back with `Incomplete` set instead of a compile
  error. `ScriptHost.IsComplete` answers the same question on its own, so a
  listener can decide whether to keep buffering before it calls the host.
- Output is written back to the originating connection, framed as normal text.
  `ScriptResult.Lines()` gives the caller the exact order: `Dump` output, then
  diagnostics, then the value.

Session commands, matched case-insensitively against the whole line:

| Command | Effect |
| --- | --- |
| `:help` | Lists the four commands and says anything else is C# |
| `:reset` | Discards the state, so the next submission starts fresh |
| `:globals` | Describes the ambient names |
| `:quit` | Returns `Exits`, which asks the session's owner to close |

Anything else that begins with `:` is refused by name. A directive is not a
submission and does not count towards `ScriptHost.Submissions`.

### 3.1 What runs where

The pulse loop has no thread of its own. `GameLoop` is a hosted service over a
`PeriodicTimer`, so the drain lands on a thread-pool thread and can move from one
pulse to the next; "on the loop" means "inside `DrainActions`", not "on one
particular thread". Every submission from either entry point therefore runs
inside the drain, and the two paths differ only in who waits for it.

| Entry point | How it reaches the drain | Who waits |
| --- | --- | --- |
| `eval` | `EvalConsole.Submit` queues the line and returns | Nobody; the result arrives as game lines on a later pulse |
| Loopback socket | `ScriptHost.SubmitOnPulseAsync` queues the line and awaits it | The session's own task, which holds no world state while it waits |

Compiling is the expensive part of a submission, and both paths now pay for it
inside a pulse. That is a deliberate trade. A socket session is bound to a live
character, so running its C# beside the loop rather than inside it produced two
sets of mutations with no defined order between them: the operator could not tell
whether a repair landed before or after the pulse that overwrote it. A
submission that blocks now costs a pulse on either path, which is the rule in
section 8 and not a property of the entry point.

Three things keep the model from leaking:

- `Announce` is queued by `ScriptSessions`, whichever entry point called it, so
the broadcast itself always happens inside the drain.
- One submission runs at a time per host, behind an interlocked flag, so two
lines can never interleave their variables in one `ScriptState`.
- The two entry points never share a host: a socket session belongs to its
connection and an `eval` session belongs to its character, so neither can
interleave the other's state.

## 4. Ambient globals

Four names are bound to every submission, and nothing else is in scope by name:

| Global | Type | Purpose |
| --- | --- | --- |
| `World` | `MudWorld` | Rooms, characters, objects, area list, clock, and weather |
| `Self` | `Character?` | The operator's character. Never null on a socket session, because a session is opened as one |
| `Dump(object?)` | `void` | Pretty-print an object graph to the session's output |
| `Announce(string)` | `void` | Send a line to the staff channel |

`Self` is a live reference, not a copy, so a submission reads the character as it
is rather than a snapshot of it. It is read from the host on every call, so an
owner that attaches a character later changes what the next submission sees. A
socket session is attached at login, which is why every recipe in section 6 can
start from `Self`, and an `eval` session has the character who typed it.

`Dump` stops at three levels of nesting, twenty-four items per collection, two
hundred lines, and two hundred and forty characters per line, and it prints
`cycle` for a reference it has already walked. When the line cap is reached the
last line says so, because the world is one large cyclic graph and dumping it
whole is otherwise a way to flood a terminal. A property whose getter throws is
printed as an exception line rather than failing the submission.

`Announce` needs a sink, which the session's owner supplies. With no sink
attached the line joins the session's own output instead of disappearing, so a
diagnostic that announced itself never goes silent.

## 5. What a session can name

A submission is C# in a script that has four ambient names, a fixed set of
imports, and three assemblies it can reach. Everything else needs a `using` line,
and anything in a fourth assembly is not reachable at all. This section is the
whole of that surface, so a compile error is usually answered here rather than by
guessing at a member name.

### 5.1 Imports that are already there

`System`, `System.Collections.Generic`, `System.Linq`, `RotMud.Core.Affects`,
`RotMud.Core.Combat`, `RotMud.Core.Dice`, `RotMud.Core.Domain`,
`RotMud.Core.Flags`, `RotMud.Core.Money`, `RotMud.Core.Progression`,
`RotMud.Core.Serialization`, and `RotMud.Scripting.Repl`.

The referenced assemblies are the core library, `System.Linq`, `RotMud.Core`,
`RotMud.IO`, and `RotMud.Scripting`. Everything in `RotMud.Core` is therefore
reachable, and most of it is already imported. These need one line each, and a
`using` lasts for the rest of the session:

| To reach | Type |
| --- | --- |
| `AreaReset`, `AreaUpdate` | `using RotMud.Core.Resets;` |
| `MobileUpdate` | `using RotMud.Core.Mobiles;` |
| `ShopPricing` | `using RotMud.Core.Commerce;` |
| `Dispel`, `SpellSave` | `using RotMud.Core.Magic;` |
| `AreaLoader`, `AreaSpanLexer` | `using RotMud.IO.Area;` |
| `AnsiParser`, `AnsiPalette` | `using RotMud.Core.Ansi;` |
| `NoteKind`, `NoteBook` | `using RotMud.Core.Domain.Notes;` |

The commands themselves (`Fight`, `Spells`, `CastCommand`, the OLC editors) are in
`RotMud.Commands`, which is a different assembly: see section 5.10.

### 5.2 `MudWorld`

| Member | What it gives you |
| --- | --- |
| `Areas`, `Rooms`, `Characters`, `GameObjects` | Read-only lists of the live objects. `Characters` holds mobiles too |
| `GetRoom(vnum)`, `TryGetRoom(vnum, out room)` | A room by vnum |
| `GetAreaForVnum(vnum)` | The area whose range covers a vnum |
| `GetMobilePrototype(vnum)`, `GetObjectPrototype(vnum)` | The `#MOBILES` or `#OBJECTS` record, not a live instance |
| `GetShop(keeperVnum)` | A `ShopData`, or null |
| `CountMobiles(vnum)`, `CountObjects(vnum)` | Live instance counts, which is what `#RESETS` limits read |
| `MobilePrototypeCount`, `ObjectPrototypeCount`, `ShopCount` | How much the corpus loaded |
| `Time`, `Weather`, `Sunlight`, `BootTime`, `NowSeconds`, `Clock` | The clock and the sky |
| `GlobalQuest`, `PeakPlayers`, `IsPm`, `ChainRoom` | World flags |
| `Boards`, `Wizards`, `Songs`, `Channel`, `Mayor` | Notes, the wizlist, the jukebox, and the mayor's route |
| `Diagnostics`, `Helps`, `Socials`, `Programs` | Load-time warnings, the help index, the socials, and the mob program resolver |
| `FollowersOf(leader)` | The characters following somebody |
| `AddCharacter`, `RemoveCharacter`, `AddGameObject`, `RemoveGameObject`, `AddRoom`, `AddMobile`, `AddObject`, `AddArea`, `AddShop`, `RemoveShop` | The mutation surface, on the pulse |
| `EnqueueAction(action)`, `DrainActions(count)`, `PendingActionCount` | The action queue itself |
| `NewCharacterId()` | The next runtime character id |

Three lookups, which is what most recipes need:

```csharp
World.GetRoom(3001)?.Name                                // the temple, by vnum
World.GetAreaForVnum(3001)?.Name                          // the area that owns it
World.Characters.Where(c => c.IsNpc && c.Name.Contains("guard")).ToList()   // live bodies
```

### 5.3 `Character`

| Group | Members |
| --- | --- |
| Identity | `Id`, `Name`, `Level`, `Trust`, `Class`, `Race`, `Sex`, `TrueSex`, `Position`, `DefaultPosition`, `Size`, `Material`, `Clan`, `Clead`, `Invited`, `Tier`, `Security`, `GhostLevel`, `InvisLevel`, `IncogLevel` |
| Vitals and meters | `Vitals` (`Hit`, `MaxHit`, `Mana`, `MaxMana`, `Move`, `MaxMove`, `Stun`, `IsStunned`), `Conditions`, `Wimpy`, `SavingThrow`, `HitRoll`, `DamRoll`, `Damage`, `ArmorClass`, `Alignment`, `Experience`, `QuestPoints`, `Practice`, `Train`, `CreationPoints` |
| Skills and stats | `Learned`, `GetLearned(skill)`, `SetLearned(skill, value)`, `KnowsSkill(skill)`, `KnownGroups`, `KnowsGroup`, `LearnGroup`, `ForgetGroup`, `GetCurrentStat(stat)`, `GetMaximumTrain(stat)`, `PermStats`, `ModStats` |
| Flag vectors | `Act`, `AffectedBy`, `ShieldedBy`, `Comm`, `Wiznet`, `Immunity`, `Resistance`, `Vulnerability`, `Form`, `Parts`, `Offense` |
| Affects | `Affects`, the live list, plus `AffectEngine` in section 5.9 |
| Fight and state | `Fighting`, `StartFighting(victim)`, `StopFighting()`, `Wait`, `Daze`, `Timer`, `Hastimer`, `Attacker`, `IsAwake` |
| Place | `InRoom`, `WasInRoom`, `NextInRoom`, `On`, `MoveToRoom(room)`, `LeaveRoom()`, `Master`, `Leader`, `Pet`, `Reply` |
| Belongings | `Carrying`, `GetEquipment(slot)`, `Wear(item, slot)`, `Unwear(item)`, `CanUse(item)`, `AddCarried(item)`, `RemoveCarried(item)`, `CarryNumber`, `CarryWeight`, `CarryCapacityNumber`, `CarryCapacityWeight` |
| Display | `ShortDescription`, `LongDescription`, `Description`, `Title`, `WhoDescription`, `Prompt`, `Prefix`, `Color`, `ChannelColours`, `Lines`, `Aliases`, `Forgotten` |
| Time | `Played`, `Logon`, `LastLevel` |
| Traces and bookkeeping | `TrackFrom`, `TrackTo`, `RecordTrack(fromVnum, toVnum, flying)`, `Dupes`, `NoteReadStamps`, `DraftNote`, `Wedpost`, `ConfirmDelete`, `ConfirmReroll`, `BamfIn`, `BamfOut`, `GotoPoint`, `ProgTarget`, `ProgDelay` |
| Shape | `IsNpc`, `IsImmortal`, `Prototype` (the `MobileData` a mobile was cloned from), `Character.FromPrototype(prototype, id)` |

`Vitals` is a `ref` property, so `Self!.Vitals.Hit = 100` writes through to the
character. `Position` and `DefaultPosition` take `Positions` constants, and
`IsAwake` is `Position > Positions.Sleeping`.

### 5.4 `Room` and `Exit`

| Member | Notes |
| --- | --- |
| `Vnum`, `Name`, `Area`, `Prototype` | `Prototype` is the `RoomData` record, which is where the description and the sector live |
| `Flags`, `Light` | The runtime room flags and the current light count |
| `People`, `Contents` | Heads of two singly linked lists (`NextInRoom`, `NextContent`) |
| `Exits` | Twelve `Exit?` slots, indexed by `Directions` |
| `AddCharacter`, `RemoveCharacter`, `AddObject`, `RemoveObject` | Membership, on the pulse |

`RoomData` carries `Name`, `Description`, `Flags`, `SectorType`, `HealRate`,
`ManaRate`, `Clan`, `Owner`, `ExtraDescriptions`, `Resets`, and `Exits` as
`DoorData?[]`. Its `Vnum` is `init` only; everything else is editable.

`People` and `Contents` are heads, not collections, so neither can be queried
with LINQ or indexed. Section 6.4 walks them.

`Exit` carries `Direction`, `ToRoom`, `Flags`, `ResetFlags`, `IsDoor`, `Key`, and
`Prototype` (the `DoorData`). `ToRoom` is the live link, so pointing it somewhere
else is how an exit is repaired.

### 5.5 `GameObject`

| Group | Members |
| --- | --- |
| Identity | `Vnum`, `Prototype`, `ItemType`, `Keywords`, `ShortDescription`, `Description`, `Level`, `Weight`, `Cost`, `Value` (five slots), `Timer` |
| Flags | `ExtraFlags`, `WearFlags`, `WearLoc`, `Enchanted`, `Clan`, `Class`, `Owner`, `Killer` |
| Contents | `Contents`, `NextContent`, `InObject`, `On`, `CarriedBy`, `InRoom` |
| Queries | `IsTakeable`, `ContentsCount`, `TotalWeight`, `TrueWeight`, `TotalNumber`, `CountUsers()` |
| Movement | `Detach()`, `MoveToRoom(room)`, `MoveToCharacter(owner)`, `MoveInto(container)`, `AddContent(item)`, `RemoveContent(item)`, `GameObject.FromPrototype(prototype)` |
| Text and affects | `ExtraDescriptions`, `Affects`, plus `AffectEngine` in section 5.9 |

`Value` is a live `int[]`, so `item.Value[0] = 5` edits the instance. The
prototype's own slots are `ObjectData.Value`, which is what a reset clones.

### 5.6 Areas and prototypes

| Type | Members |
| --- | --- |
| `Area` | `Vnum`, `Name`, `Header`, `MinVnum`, `MaxVnum`, `Contains(vnum)`, `Mobiles`, `Objects`, `Rooms`, `Shops`, `MobProgs`, `Specials`, `Helps`, `Socials`, `Age`, `PlayerCount`, `IsEmpty`, `Changed`, `Added` |
| `MobileData` | `Vnum`, `PlayerName`, `ShortDescription`, `LongDescription`, `Description`, `Race`, `Act`, `AffectedBy`, `ShieldedBy`, `Alignment`, `Group`, `Level`, `HitRoll`, `Hit`, `Mana`, `Damage` (dice), `ArmorClass`, `Offense`, `Immunity`, `Resistance`, `Vulnerability`, `Form`, `Parts`, `Size`, `Material`, `Wealth`, `StartPosition`, `DefaultPosition`, `Sex`, `SpecFun`, `MobProgFlags`, `MobProgs`, `DeathDescription`, `SayDescription`, `Killed` |
| `ObjectData` | `Vnum`, `Name`, `ShortDescription`, `Description`, `Material`, `ItemType`, `ExtraFlags`, `WearFlags`, `Value`, `Level`, `Weight`, `Cost`, `Condition`, `Affects`, `ExtraDescriptions`, `Clan`, `Class` |

Editing a prototype changes what the next reset spawns and nothing that is
already alive. Editing the live instance changes what is in play until the area
repopulates. That difference is the whole of section 6.2.

### 5.7 Flag vectors, and how the packed ones read

`Act` is the packed `char_data.act` field. A player holds `PlayerFlags` bits
there and a mobile holds `ActFlags` bits, so the enum you read depends on
`IsNpc`. `AffectedBy` holds `AFF_*` bits, `ShieldedBy` holds the `SHD_*` bits that
ROT moved out of it, and `Comm` holds `COMM_*` bits. Invisibility is a shield in
ROT 1.4, not an affect: there is no `AffectedBy.Invisible`, and the spell sets
`ShieldFlags.Invisible`.

`Act` is typed `ActFlags`, so a player bit has to be cast to it before it is read
or written. `Enum.HasFlag` also refuses a different enum type, which is a
runtime `ArgumentException` rather than a compile error:

```csharp
var mob = World.Characters.First(c => c.IsNpc);

Self!.Act.HasFlag((ActFlags)PlayerFlags.HolyLight)
mob.Act.HasFlag(ActFlags.Aggressive)
Self!.Act |= (ActFlags)PlayerFlags.AutoAssist;
Self!.Act &= ~(ActFlags)PlayerFlags.AutoAssist;
```

| Vector | Names |
| --- | --- |
| `PlayerFlags` | `IsNpc`, `Colour`, `AutoAssist`, `AutoExit`, `AutoLoot`, `AutoSac`, `AutoGold`, `AutoSplit`, `NoTran`, `AutoPeek`, `NoRestore`, `NoTitle`, `HolyLight`, `CanLoot`, `NoSummon`, `NoFollow`, `Permit`, `Log`, `Deny`, `Freeze`, `Twit`, `Key`, `NoClan`, `Reroll`, `Married`, `SetTitle`, `Loner` |
| `ActFlags` | `IsNpc`, `Sentinel`, `Scavenger`, `Key`, `Ranger`, `Aggressive`, `StayArea`, `Wimpy`, `Pet`, `Train`, `Practice`, `Druid`, `NoBody`, `NoBodyDrop`, `Undead`, `Vampire`, `Cleric`, `Mage`, `Thief`, `Warrior`, `NoAlign`, `NoPurge`, `Outdoors`, `IsSatan`, `Indoors`, `IsPriest`, `IsHealer`, `Gain`, `UpdateAlways`, `IsChanger` |
| `AffectedBy` | `Blind`, `DetectEvil`, `DetectInvis`, `DetectMagic`, `DetectHidden`, `DetectGood`, `FaerieFire`, `Infrared`, `Curse`, `FarSight`, `Poison`, `Sneak`, `Hide`, `Sleep`, `Charm`, `Flying`, `PassDoor`, `Haste`, `Calm`, `Plague`, `Weaken`, `DarkVision`, `Berserk`, `Swim`, `Regeneration`, `Slow` |
| `ShieldFlags` | `ProtectVoodoo`, `Invisible`, `Ice`, `Fire`, `Shock`, `Sanctuary`, `ProtectEvil`, `ProtectGood` |
| `RoomFlags` | `Dark`, `NoMob`, `Indoors`, `Private`, `Safe`, `Solitary`, `PetShop`, `NoRecall`, `ImpOnly`, `GodsOnly`, `HeroesOnly`, `NewbiesOnly`, `Law`, `Nowhere`, `Locked` |
| `ExitFlags` | `IsDoor`, `Closed`, `Locked`, `PickProof`, `NoPass`, `Easy`, `Hard`, `Infuriating`, `NoClose`, `NoLock` |
| `ExtraFlags` | `Glow`, `Hum`, `Dark`, `Lock`, `Evil`, `Invis`, `Magic`, `NoDrop`, `Bless`, `AntiGood`, `AntiEvil`, `AntiNeutral`, `NoRemove`, `Inventory`, `NoPurge`, `RotDeath`, `VisDeath`, `NoSac`, `NonMetal`, `NoLocate`, `MeltDrop`, `HadTimer`, `SellExtract`, `BurnProof`, `NoUncurse`, `Quest`, `Forced`, `QuestPoint` |
| `WearFlags` | `Take`, `WearFinger`, `WearNeck`, `WearBody`, `WearHead`, `WearLegs`, `WearFeet`, `WearHands`, `WearArms`, `WearShield`, `WearAbout`, `WearWaist`, `WearWrist`, `Wield`, `Hold`, `NoSac`, `WearFloat`, `WearFace` |
| `CommFlags` | `Quiet`, `Deaf`, `NoWiz`, `NoOoc`, `NoGossip`, `NoAsk`, `NoMusic`, `NoClan`, `NoQuote`, `ShoutsOff`, `TrueTrust`, `Compact`, `Brief`, `Prompt`, `Combine`, `TelnetGa`, `ShowAffects`, `NoGrats`, `Wiped`, `NoEmote`, `NoShout`, `NoTell`, `NoChannels`, `NoCGossip`, `SnoopProof`, `Afk`, `Long`, `Store`, `NoQGossip`, `NoSocial`, `NoAnnounce` |
| `WiznetFlags` | `On`, `Ticks`, `Logins`, `Sites`, `Links`, `Deaths`, `Resets`, `MobDeaths`, `Flags`, `Penalties`, `Saccing`, `Levels`, `Secure`, `Switches`, `Snoops`, `Restore`, `Load`, `Newbie`, `Prefix`, `Spam` |

Every flag enum can list itself, which is the fastest way to check a name that
this table has fallen behind on:

```csharp
Enum.GetNames(typeof(RoomFlags))
```

Writing a vector takes the ordinary operators, and clearing a bit is `&= ~`:

```csharp
var mob = World.Characters.First(c => c.IsNpc);

mob.Act &= ~ActFlags.Aggressive;
Self!.AffectedBy &= ~(AffectedBy.Hide | AffectedBy.Sneak);
Self!.ShieldedBy &= ~ShieldFlags.Invisible;

mob.Act.HasFlag(ActFlags.Aggressive)
```

### 5.8 Constants and tables

| Table | Values |
| --- | --- |
| `Levels` | `MaxLevel` 110, `Hero` 101, `Immortal` 102, `Knight` 103, `Demi` 104, `HighImmortal` 105, `God` 106, `Deity` 107, `Supreme` 108, `Creator` 109, `Implementor` 110, `MaxClass` 14, `TierClassMinimum` 7 |
| `Positions` | `Dead` 0, `Mortal` 1, `Incap` 2, `Stunned` 3, `Sleeping` 4, `Resting` 5, `Sitting` 6, `Fighting` 7, `Standing` 8 |
| `Sectors` | `Inside`, `City`, `Field`, `Forest`, `Hills`, `Mountain`, `WaterSwim`, `WaterNoSwim`, `Air`, `Desert` |
| `Directions` | `North` 0, `East` 1, `South` 2, `West` 3, `Up` 4, `Down` 5, and `Count` 12 because slots 6 to 11 repeat for the evil-aligned underground variants |
| `Stats` | `Strength` 0, `Intelligence` 1, `Wisdom` 2, `Dexterity` 3, `Constitution` 4, `Minimum` 3, `Maximum` 25, `Default` 13 |
| `Conditions` | `Drunk` 0, `Full` 1, `Thirst` 2, `Hunger` 3, `Maximum` 48 |
| `ItemTypes` | `Light`, `Scroll`, `Wand`, `Staff`, `Weapon`, `Treasure`, `Armor`, `Potion`, `Clothing`, `Furniture`, `Trash`, `Container`, `DrinkContainer`, `Key`, `Food`, `Money`, `Boat`, `CorpseNpc`, `CorpsePlayer`, `Fountain`, `Pill`, `Map`, `Portal`, `WarpStone`, `Jukebox`, `Gem`, `Jewelry`, `DemonStone`, `Exit`, `Pit` |
| `Sunlight` | `Dark`, `Dawn`, `Day`, `Dusk` |
| `Sky` | `Cloudless`, `Cloudy`, `Raining`, `Lightning` |
| `ObjectVnums` | `CorpseNpc` 10, `CorpsePlayer` 11, `Portal` 25, `Voodoo` 51, `QuestSign` 1118, `Pit` 3010, `GemPouch` 3383, `Potion` 3384, `Scroll` 3385, `SchoolSword` 3702, and the rest of the school kit |
| `RoomVnums` | `Limbo`, `Corner`, `Temple`, `TempleEvil`, `Altar`, `Pit` |
| `PulseConstants` | `PulsesPerSecond` 4, `PulseMilliseconds` 250, `PulseViolence` 12, `PulseMobile` 16, `PulseMusic` 24, `PulseTick` 240, `PulseArea` 480 |
| `Currency` | `SilverPerGold` 100, `GoldPerPlatinum` 100, `SilverPerPlatinum` 10000, `MaxPlatinum` 50000, and `FromSilver`, `Normalize`, `Add`, `Subtract`, `CanAfford`, `TotalSilver`, `CarryWeight` |
| `ClassTable` | `NameOf`, `ShortNameOf`, `Lookup(word)`, `PrimeAttribute`, `HitPointMinimum`, `HitPointMaximum`, `GainsMana`, `IsGuildRoom`, `IsForeignGuildRoom` |
| `SkillTable` | `Lookup(word)`, `LevelOf(skill, class)`, `SlotOf(skill)`, and the `gsn_*` skill numbers the combat code uses |
| `GroupTable`, `RaceTable` | Name and rating lookups for the training and creation paths |

`SkillTable.Lookup` is how a recipe names a skill without memorising its index,
which is what the affect helpers in section 5.9 expect:

```csharp
SkillTable.Lookup("poison")
SkillTable.Lookup("sanctuary")
```

### 5.9 Helpers worth knowing

| Helper | What it does |
| --- | --- |
| `AffectEngine.Find(character, skill)`, `IsAffected(character, skill)` | The `Affect` on a character for one skill, or null |
| `AffectEngine.Strip(character, skill)` | Removes that skill's affects and unapplies them. Returns how many went |
| `AffectEngine.Add(character, affect)`, `Join(character, affect)`, `Remove(character, affect)` | Applies, refreshes, or removes one effect |
| `AffectEngine.AddToObject(item, affect)`, `RemoveFromObject(item, affect)`, `FindOnObject(item, skill)` | The same for an object |
| `AreaReset.ResetArea(world, area, random)`, `ResetRoom(world, room, random)` | One repop, on demand |
| `AreaUpdate.Tick(world, random)` | The `area_update` pass the pulse schedules; an audit tool rather than a repair |
| `MoneyFactory.Create(world, currency)`, `ValueOf(item)` | Builds the right coin or pile object for an amount, or reads one |
| `Dump`, `Announce` | Section 4 |

`Affect` itself is the record an `AffectEngine` call takes: `Where` and `Type` are
required, and `Level`, `Duration`, `Location`, `Modifier`, and `BitVector` are
the rest. Building one by hand is rare; stripping and listing are the common
operations.

### 5.10 What is out of reach, and what to do instead

| Out of reach | Why | Do this instead |
| --- | --- | --- |
| Verbs (`kill`, `cast`, `goto`, `asave`) | They live in `RotMud.Commands`, a fourth assembly the script does not reference | Change the model directly: `MoveToRoom` instead of `goto`, `AddCarried` instead of `give` |
| `Fight`, `Spells`, `Damage` | Same assembly | Use `Character.StartFighting`, `StopFighting`, and the vitals |
| The OLC editors and the mob statement library | Same assembly | Section 6 edits the same records the editors write |
| The transport (`DescriptorData`, `IConnectionDirectory`) | `RotMud.Server` | Nothing: a session cannot close another connection or see a snoop |
| Persistence (`CharacterSaver`, `CharacterRepository`) | `RotMud.Server` | Let the autosave run, or have the player `save`; a session write is picked up by the next snapshot |

The rule behind the table is that the session repairs state. Anything that is a
verb with its own lag, messages, and refusals stays in the game, and section 8
explains why a mutation that fights the pulse loses.

A session runs with the server's own file permissions. The reference list is
short, but `System.IO` is part of the core library every compilation must carry,
so `File`, `Directory`, and `Path` all work, and a relative path resolves from
the server's working directory (`src/RotMud.Server` under `dotnet run`).
`System.Diagnostics.Process` is the one that is genuinely absent, so no session
can start or signal a process.

## 6. Recipes

Each block below is one submission, meant to be pasted rather than retyped, and
each stands alone: nothing depends on a variable defined in an earlier block, so
a block can be read straight out of this file into a session. A block that ends
in an expression prints that value, which is how the recipes show their result.

Two habits make them safe. Read first (`Dump`, or a filter that prints), then
write. And remember that a write is live in the running world: it is picked up by
the next autosave or by the player's next `save`, and it fights any reset handler
that owns the same field, which section 8 explains.

Every recipe works the same way from either account. With an immortal character
you sign in as that character and `Self` is them:

```
nc 127.0.0.1 4040
Name: Tester
Password: ********
```

With the development `admin` account (section 2.1.1) you sign in as `admin` and
`Self` is a transient Implementor in the start room:

```
nc 127.0.0.1 4040
Name: admin
Password: ********
```

The account only changes who the session belongs to. The repair happens to
whichever character the recipe names, so a recipe that begins `Self!` is "the
character I am signed in as" and a recipe that looks a player up by name is
"somebody else". Where a recipe names a player, bind the character once and reuse
it:

```csharp
Character p = Self!;      // or: World.Characters.First(c => !c.IsNpc && c.Name == "Tester");
p.Name
```

### 6.1 Getting your bearings

Who am I, and where am I?

```csharp
new { Self!.Name, Self!.Level, Room = Self!.InRoom?.Vnum, Where = Self!.InRoom?.Name }
```

What is loaded, and what is alive right now?

```csharp
new { Areas = World.Areas.Count, Rooms = World.Rooms.Count, Bodies = World.Characters.Count, Objects = World.GameObjects.Count }
```

Find a thing by name or keyword. Mobiles and players share one list, and a mobile
carries its whole keyword list in `Name`, so `Contains` finds it:

```csharp
World.Characters.Where(c => c.Name.Contains("guard")).Select(c => new { c.Name, c.Level, Room = c.InRoom?.Vnum }).ToList()
```

Read a record without guessing at its shape. `Dump` is the fastest documentation
in the system, because it prints what the running object actually holds:

```csharp
Dump(Self)
```

### 6.2 Character issues

**A fight that will not end.** `StopFighting` clears one side of the bout, so a
stuck fight needs both, or the opponent keeps pointing at a character who is no
longer fighting:

```csharp
Character p = Self!;
Character? opponent = p.Fighting;

p.StopFighting();
opponent?.StopFighting();       // both sides, or one keeps the other as its opponent

p.Position
```

That also restores the default position and clears the stun counter. If the fight
is between two other people, bind `p` to one of them and repeat for the other.

**Vitals wedged at zero, or a stun that never expires.** These are the four
numbers the prompt reads:

```csharp
Self!.Vitals.Hit = Self!.Vitals.MaxHit;
Self!.Vitals.Mana = Self!.Vitals.MaxMana;
Self!.Vitals.Move = Self!.Vitals.MaxMove;
Self!.Vitals.Stun = 0;
Self!.Position = Positions.Standing;

new { Hit = Self!.Vitals.Hit, Mana = Self.Vitals.Mana, Move = Self.Vitals.Move, Stun = Self.Vitals.Stun }
```

**A body left out of the world.** A link-dead character that never came back has
no room, and every command that reads `InRoom` will leak a null or throw. The
void timer parks such a body in limbo and remembers where it came from:

```csharp
World.Characters.Where(c => c.InRoom is null).Select(c => new { c.Name, c.IsNpc, Was = c.WasInRoom?.Vnum }).ToList()
```

```csharp
Character? lost = World.Characters.FirstOrDefault(c => !c.IsNpc && c.InRoom is null);
Room? home = lost?.WasInRoom ?? World.GetRoom(3001);

lost?.MoveToRoom(home!)
lost?.InRoom?.Vnum
```

**Affects that will not clear.** Poison, plague, a curse, or an invisibility that
outlives its spell are all one operation, and `Strip` unapplies the modifiers as
well as removing the record:

```csharp
int poison = SkillTable.Lookup("poison");

AffectEngine.IsAffected(Self!, poison)
AffectEngine.Strip(Self!, poison)
Self!.AffectedBy
```

The same shape clears anything else, and `AffectEngine.Find` shows the affect
itself when the flags alone are not enough:

```csharp
int curse = SkillTable.Lookup("curse");

AffectEngine.Find(Self!, curse)
AffectEngine.Strip(Self!, curse)
```

**Invisible, hidden, or sneaking with nothing to thank for it.** ROT 1.4 keeps
invisibility in the shield vector (`SHD_INVISIBLE`) rather than in `affected_by`,
so there are three places to clear and a wizinvis level that is the fourth:

```csharp
Self!.AffectedBy &= ~(AffectedBy.Hide | AffectedBy.Sneak);
Self!.ShieldedBy &= ~ShieldFlags.Invisible;
Self!.InvisLevel = 0;
Self!.IncogLevel = 0;

new { Affected = Self!.AffectedBy, Shields = Self.ShieldedBy, Invis = Self.InvisLevel }
```

**A ghost that cannot be seen or un-ghosted.** `GhostLevel` is the mist, and it
is separate from invisibility, which is why both have to be zero:

```csharp
Self!.GhostLevel = 0;
Self!.InvisLevel = 0;

Self!.GhostLevel
```

**Level, experience, and trust.** A lost level is three fields, because a level,
the experience toward the next one, and a trust override are independent:

```csharp
Character p = Self!;

p.Level = Levels.Hero;
p.Experience = 0;
p.Trust = 0;

new { p.Level, p.Experience, p.Trust }
```

`Trusts` above `Levels.MaxLevel` are only honoured with `CommFlags.TrueTrust`
set, which is the `COMM_TRUE_TRUST` rule in `get_trust`. The resolution itself
lives in the command layer, so a session can set the two fields and read them
back but cannot ask what the interpreter would make of them:

```csharp
Self!.Trust = Levels.Immortal;
Self!.Comm |= CommFlags.TrueTrust;

new { Self!.Trust, Self!.Comm }
```

**Hunger, thirst, and a wimpy threshold that reset.** All three are per-person
settings with no command that resets them:

```csharp
Self!.Conditions[Conditions.Hunger] = Conditions.Maximum;
Self!.Conditions[Conditions.Thirst] = Conditions.Maximum;
Self!.Conditions[Conditions.Drunk] = 0;
Self!.Wimpy = 0;

Self!.Conditions
```

**Money that a crash ate.** Coins are objects, so a purse is rebuilt by creating
the right pile and handing it over:

```csharp
GameObject? coins = MoneyFactory.Create(World, Currency.FromSilver(1500));

if (coins is not null) {
    Self!.AddCarried(coins);
}

Self!.Carrying?.ShortDescription
```

**Practice and training sessions.** These are plain counters, and a character
created before a table change often needs one of them topped up:

```csharp
Self!.Practice += 10;
Self!.Train += 2;

new { Self!.Practice, Self!.Train }
```

**A prompt or a pager setting with no way back.** Both are fields, and the
prompt tokens are the ones in `docs/reference/ansi-and-prompt.md`:

```csharp
Self!.Prompt = "<%dhp %mm %vmv> ";
Self!.Lines = PageLengths.Default;
Self!.Prefix = "";

new { Self!.Prompt, Self!.Lines }
```

### 6.3 Mobile issues

**A mobile that attacks everything in sight.** The flag is on the live body and,
separately, on the prototype that each reset clones:

```csharp
Character? mob = World.Characters.FirstOrDefault(c => c.IsNpc && c.Name.Contains("guard"));

if (mob is not null) {
    mob.Act &= ~ActFlags.Aggressive;
}

mob?.Act.HasFlag(ActFlags.Aggressive)
```

**Fixing it for good.** The live body is replaced at the next repop, so a
permanent repair edits the prototype. That changes what future resets spawn and
nothing that is already alive:

```csharp
MobileData? proto = World.Characters.FirstOrDefault(c => c.IsNpc)?.Prototype;

if (proto is not null) {
    proto.Act &= ~ActFlags.Aggressive;
    proto.Level = 10;
}

proto?.Level
```

**Too many copies of one mobile.** The reset limit is enforced against live
counts, so a pile-up is both a symptom and a reason the area stops spawning.
Prune from a copy of the list, never from the live one:

```csharp
List<Character> guards = World.Characters.Where(c => c.IsNpc && c.Name.Contains("guard")).ToList();

guards.Count
```

```csharp
List<Character> guards = World.Characters.Where(c => c.IsNpc && c.Name.Contains("guard")).ToList();

foreach (Character extra in guards.Skip(1)) {
    extra.StopFighting();
    extra.LeaveRoom();
    World.RemoveCharacter(extra);
}

World.Characters.Count(c => c.IsNpc && c.Name.Contains("guard"))
```

`Skip(1)` keeps the oldest. Removing a body does not touch what it was carrying,
which is deliberate: a mobile that dropped its loot before being removed leaves
it on the floor, and one that did not takes it with it.

**A mobile in the wrong room.** Movement is one call, and it fixes the room
lists on both sides:

```csharp
Character? mob = World.Characters.FirstOrDefault(c => c.IsNpc && c.Name.Contains("guard"));
Room? home = World.GetRoom(3001);

mob?.MoveToRoom(home!)
mob?.InRoom?.Vnum
```

**Replacing one that is missing.** A reset spawns from the prototype, and a
hand-spawned copy is the same shape:

```csharp
MobileData? proto = World.Characters.FirstOrDefault(c => c.IsNpc)?.Prototype;

if (proto is not null) {
    Character copy = Character.FromPrototype(proto, World.NewCharacterId());
    World.AddCharacter(copy);
    World.GetRoom(3001)!.AddCharacter(copy);
}

World.Characters.Count
```

**The wrong special procedure.** `SpecFun` is on the prototype, and
`SpecFun.None` clears it. The table itself is `SpecProcs` in the command layer,
which a session cannot call, so this is a repair and not a test:

```csharp
Character? mob = World.Characters.FirstOrDefault(c => c.IsNpc);

mob?.Prototype?.SpecFun

if (mob?.Prototype is MobileData proto) {
    proto.SpecFun = SpecFun.None;
}

mob?.Prototype?.SpecFun
```

**MobProg bindings, read only.** A program that misbehaves is found by its vnum
and its trigger bits here, and edited in game with `mpedit`:

```csharp
Character? mob = World.Characters.FirstOrDefault(c => c.IsNpc);

new { mob?.Prototype?.MobProgFlags, Bindings = mob?.Prototype?.MobProgs.Count }
```

**Pets and followers that outlived their master.** A pet whose master is gone
still follows, still fights, and still counts:

```csharp
World.Characters.Where(c => c.IsNpc && c.Act.HasFlag(ActFlags.Pet)).Select(c => new { c.Name, Master = c.Master?.Name, Room = c.InRoom?.Vnum }).ToList()
```

### 6.4 Room issues

**Who is standing in a room.** `People` is the head of a linked list, so there
is nothing to run LINQ against. A single name is quicker from the world list;
the whole room is a walk:

```csharp
Room room = World.GetRoom(3001)!;
List<Character> present = [];

for (Character? person = room.People; person is not null; person = person.NextInRoom) {
    present.Add(person);
}

present.Select(person => new { person.Name, person.IsNpc, person.Level }).ToList()
```

```csharp
World.Characters.Where(c => c.InRoom?.Vnum == 3001).Select(c => new { c.Name, c.IsNpc }).ToList()
```

The world list has every body in every room, so the second form is the one to
reach for when the room has to be found first (`c.InRoom?.Vnum == vnum`) and the
first is the one to reach for when the room is already bound.

**A room that is accidentally private, dark, or safe.** Flags are on the live
room:

```csharp
Room room = World.GetRoom(3001)!;

room.Flags

room.Flags &= ~(RoomFlags.Private | RoomFlags.Solitary | RoomFlags.Dark);
room.Flags |= RoomFlags.Safe;

room.Flags
```

**A sector or a regeneration rate that makes a room behave oddly.** These live on
the prototype, which is also what the area writer saves, so a change here
survives a repop and a save:

```csharp
Room room = World.GetRoom(3001)!;

room.Prototype.SectorType = Sectors.Inside;
room.Prototype.HealRate = 100;
room.Prototype.ManaRate = 100;

new { room.Prototype.SectorType, room.Prototype.HealRate }
```

**A door that will not open, or one that should not be a door.** Door state is
`ExitFlags` on the live exit, and the map's own reset state is `ResetFlags`:

```csharp
Room room = World.GetRoom(3001)!;
Exit? door = room.Exits[Directions.North];

door?.IsDoor

if (door is not null) {
    door.Flags &= ~(ExitFlags.Locked | ExitFlags.Closed);
    door.Flags |= ExitFlags.Closed;
}

door?.Flags
```

**An exit that leads nowhere, or to the wrong place.** `ToRoom` is the live link;
a walk that lands in the wrong room is almost always this, rather than the map:

```csharp
Exit? exit = World.GetRoom(3001)?.Exits[Directions.Down];

exit?.ToRoom?.Vnum

if (exit is not null) {
    exit.ToRoom = World.GetRoom(3001);
}

exit?.ToRoom?.Vnum
```

**An extra description that is wrong or missing.** `look <keyword>` reads these,
and the list is on the prototype:

```csharp
Room room = World.GetRoom(3001)!;

room.Prototype.ExtraDescriptions.Select(e => e.Keywords).ToList()
```

```csharp
Room room = World.GetRoom(3001)!;

room.Prototype.ExtraDescriptions.Add(new ExtraDescription
{
    Keywords = "altar",
    Description = "A plain stone altar.\n\r",
});

room.Prototype.ExtraDescriptions.Count
```

**Rubbish on the floor.** `Contents` is a linked list, so the safe shape is a
`for` loop into a copy and then a removal pass:

```csharp
Room room = World.GetRoom(3001)!;
List<GameObject> junk = [];

for (GameObject? item = room.Contents; item is not null; item = item.NextContent) {
    if (item.ItemType == ItemTypes.Trash || (item.ItemType == ItemTypes.CorpseNpc && item.Timer > 0)) {
        junk.Add(item);
    }
}

foreach (GameObject item in junk) {
    room.RemoveObject(item);
    World.RemoveGameObject(item);
}

junk.Count
```

**A room that is dark with the lights on, or lit when it should not be.**
`Light` is a count, and `RoomFlags.Dark` is a separate switch:

```csharp
Room room = World.GetRoom(3001)!;

new { room.Light, room.Flags, Dark = (room.Flags & RoomFlags.Dark) != 0 }
```

```csharp
Room room = World.GetRoom(3001)!;

room.Flags &= ~RoomFlags.Dark;
room.Light = Math.Max(room.Light, 1);

new { room.Light, Dark = (room.Flags & RoomFlags.Dark) != 0 }
```

### 6.5 Area issues

**Which area owns a vnum, and whether it is being reset.** `Age` counts down to
the next repop and `PlayerCount` is what keeps an occupied area from resetting:

```csharp
Area? area = World.GetAreaForVnum(3001);

new { area?.Name, area?.MinVnum, area?.MaxVnum, area?.Age, area?.PlayerCount, area?.IsEmpty }
```

**Forcing one repop.** This runs the whole `#RESETS` walk for one area, exactly
as the pulse would, so it is the right tool after fixing a reset order and the
wrong tool for anything a builder can do with `resets`:

```csharp
using RotMud.Core.Resets;

Area? area = World.GetAreaForVnum(3001);

if (area is not null) {
    AreaReset.ResetArea(World, area, Random.Shared);
}

World.Characters.Count
```

One room rather than a whole area:

```csharp
using RotMud.Core.Resets;

Room? room = World.GetRoom(3001);

if (room is not null) {
    AreaReset.ResetRoom(World, room, Random.Shared);
}

room?.Contents?.ShortDescription
```

**The `asave` write, from the prompt.** `asave` reaches the disk through
`IAreaSaver`, which lives in `RotMud.Server` and is out of reach, so a session
names the path itself. `AreaWriter.Write` returns the whole file, and it is the
same text the command writes:

```csharp
using RotMud.IO.Area;

Area? area = World.GetAreaForVnum(3001);

if (area is not null) {
    System.IO.File.WriteAllText("/tmp/" + area.Header.FileName, AreaWriter.Write(area));
}
```

Write somewhere other than the live area directory unless replacing the file is
the intent: those are the files a restart loads, so a half-repaired area written
there is the state the next boot inherits. A character has no equivalent from
here, because the save queue is in `RotMud.Server` too; section 5.10 has the
substitute.

**Shops: who trades, and on what terms.** The price, the two profit margins, and
the opening hours are the fields the haggling path reads:

```csharp
World.Characters.Where(c => c.IsNpc && c.Prototype is not null && World.GetShop(c.Prototype.Vnum) is not null).Select(c => new { c.Name, Shop = World.GetShop(c.Prototype!.Vnum)!.Keeper }).ToList()
```

**What the corpus complained about at boot.** A load diagnostic is the only
record of a file that half-parsed:

```csharp
World.Diagnostics.Count
```

```csharp
World.Diagnostics.Take(10).ToList()
```

### 6.6 Audits

Audits are the recipes that pay for themselves: each one is a filter that should
return nothing, and a non-empty result names the repair.

```csharp
World.Characters.Where(c => c.InRoom is null).Select(c => new { c.Name, c.IsNpc, Was = c.WasInRoom?.Vnum }).ToList()
```

```csharp
World.Characters.Where(c => c.Fighting is not null && c.Fighting.InRoom is null).Select(c => c.Name).ToList()
```

```csharp
World.GameObjects.Count(o => o.InRoom is null && o.CarriedBy is null && o.InObject is null)
```

```csharp
int vnum = World.Characters.First(c => c.IsNpc).Prototype!.Vnum;
new { Vnum = vnum, Alive = World.CountMobiles(vnum), Prototype = World.GetMobilePrototype(vnum)?.Level }
```

```csharp
World.Characters.Where(c => !c.IsNpc).Select(c => new { c.Name, c.Level, Room = c.InRoom?.Vnum, c.Fighting }).ToList()
```

## 7. The in-game `eval` command

```
eval Self!.Vitals.Hit
eval Self!.Vitals.Hit = 1000
eval World.Characters.Count
```

Rules:

1. The row requires `Levels.HighImmortal` (105). Below that the interpreter does
   not resolve the word at all and answers `Huh?`, which is the table gate rather
   than a message from the handler.
2. `eval` with no argument prints the syntax and the four ambient names instead
   of evaluating nothing.
3. One line at a time. A line that is still waiting for the rest of a block is
   refused with a message and nothing is queued; the loopback session is where
   blocks are buffered.
4. The submission is enqueued, so its result is delivered on the next pulse, not
   inline in the command handler. Every line it printed arrives as its own game
   line, in order.
5. A definition prints nothing, which is also what the loopback session does. A
   compile error arrives as the compiler's own line, and the session survives it.
6. The compile runs on the pulse as part of that submission. There is no separate
   compile budget because there is no way to compile a continuation ahead of
   running it; see section 3.
7. `:reset` and `:globals` work here because a directive is a line like any
   other. `:quit` has nothing to close from inside the game, so its `Exits`
   result is dropped and nothing prints.

## 8. Safety rules

- **Never block the loop.** Both entry points run their submission inside the
  pulse step, so a submission that calls `Thread.Sleep`, makes a synchronous
  network call, or loops for long stalls the entire world. Keep a measurement on
  a scratch object and out of the world.
- **Mutate only what you own.** The world is single-threaded by design and a
  submission now runs inside that single thread, so a change made from either
  path is the loop's own. It is still ordered against one pulse, not against the
  game design: a repair that fights a reset handler will lose on the next tick.
- **Restrict references, not capabilities.** The compilation references exactly
  the core library, `System.Linq`, `RotMud.Core`, `RotMud.IO`, and
  `RotMud.Scripting`. That is a list of assemblies rather than a list of things a
  session cannot do: `System.IO` is defined in the core library, so a session
  reads and writes files with the server's permissions, and `RotMud.IO` is
  included on purpose so `AreaWriter` can rebuild an area file from the live
  records. `System.Diagnostics.Process` really is absent, and reflection is not
  excluded because the core library defines it. The gate is the loopback bind and
  the authenticated immortal, not the compiler.
- **No process exit, within reason.** The reference allow-list cannot take
  `Environment.Exit` away, because `Environment` is defined in the core library
  that every compilation must reference. The gate is therefore the loopback bind
  and the authenticated immortal, not the compiler, and this guide will not
  pretend otherwise.
- **Loopback only.** The listener must reject non-loopback peers even if the bind
  address is misconfigured.
- **Credentials before code.** No `ScriptHost` exists until `ReplLogin` has
  accepted a name and password and found that character in play at
  `Levels.Immortal` or above. A refusal is one generic line, and three of them
  close the connection.
- **Session isolation.** A fault in one submission must not tear down another
  session. Each host catches its own compile errors and exceptions and reports
  them as lines.
- **Audit.** Log the remote address, the operator character name, the attempt
  number, and the outcome at warning level for refusals. Never log the password.

## 9. Troubleshooting

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| `nc` connects but nothing prints | Server not built with the REPL listener, or listener bound to a different port | Check the startup log for `REPL listening on 127.0.0.1:4040` |
| `Name: ` appears and nothing else | That is the gate, not a hang: type the account name and press Enter | Nothing to fix; the banner follows the password |
| `Login refused.` for a name you know | Wrong password, a character below `Levels.Immortal` (102), or the character is not in play | Sign the character in to the game first, or raise the rank |
| `Too many attempts. Session closed.` | Three failures on one connection | Reconnect; the counter is per connection |
| `The login timed out. Session closed.` | Thirty seconds passed at the prompts | Set `RotMud:Repl:LoginTimeout` higher if a person needs longer |
| A session closes right after a command | The operator's character left the world | Sign the character back in and open a new session |
| Nothing listens on 4040 at all | `RotMud:Repl:Enabled` is unset, which is the default | Set it and restart, or check for `The REPL could not bind` in the log if the port was taken |
| The fifth connection is closed at once | `RotMud:Repl:MaxSessions` is reached | Close a stale session and reconnect |
| Submission accepted but no effect | The action was enqueued while the loop is paused, so it has not drained yet | Check that `GameLoop` is running; the queue drains at the start of each pulse |
| State from the previous line is gone | Session was reset, or the connection reconnected | Re-run the definition in the same session |
| `eval` says unknown command | Trust below `Levels.HighImmortal` (105) | Raise trust, or use the TCP listener locally |
| Compile succeeds but types are ambiguous | Missing `using` for the namespace | Add `using RotMud.Core.Domain;` at the top of the session |
| REPL hangs other players | Submission performs blocking work | Restart the server if needed, then rewrite the submission to be non-blocking |

## 10. Testing the REPL

- `ScriptHostTests` (36 cases, milestone 7.1): an expression returns its value,
  a definition returns nothing, state persists across submissions, `:reset`
  clears it, a compile error is reported and leaves the previous state usable, an
  exception is reported rather than thrown, `Self` reaches the live character,
  `Announce` reaches its sink and falls back to the output without one, `Dump`
  quotes strings and bounds the world, an unbalanced block asks for more, the
  completeness scan's truth table, each of the four session commands, and the
  empty, unknown, and line-order cases.
- `ReplServerTests` (14 cases, 7.2 and 7.5): the banner waits for the login, the
  session belongs to the character that signed in, three failures close the
  connection, a character who leaves the world ends the session, an expression is
  evaluated, the banner greets the operator, state carries across lines in one
  connection while two connections keep separate state, an unfinished block asks
  for more, a compile error is reported and the session survives, a session
  command is answered, `:quit` closes the connection, stopping the server closes
  an open session, and the listener reports the port it bound. Each case runs a
  pulse of its own, because a session queues its submissions on the world's
  action queue rather than compiling them on the socket's thread.
- `ReplLoginTests` (20 cases, 7.5 and 7.6): the right password and an immortal name open
  the session, nothing but the prompts is written before a credential is
  accepted, an unused name and a wrong password are indistinguishable, a mortal
  with the right password is refused, a credential that verifies but is not in
  play is refused, the third failure closes the connection, a blank name is an
  attempt and never reaches the authenticator, the password is never written
  back, a failure can be followed by a success, a login that sits at the prompt
  times out, a shutdown during the login closes without blaming the clock, and
  the development account's cases: a transient Implementor in the start room,
  nothing when the password is unset or empty, only the Development environment
  name, a near miss refused, the character released and the slot freed, a second
  development session refused, and a staff `admin` never shadowed.
- `DotEnvTests` (6 cases, 7.6): a pair is read into the environment, comments and
  blanks and `export` and quotes are understood, an absent file changes nothing, a
  malformed line is reported by number without its content, a variable the
  environment already defines wins, and an empty value is still a pair.
- `EvalCommandTests` (16 cases, 7.3): nothing runs until the pulse drains, an
  expression prints its value on the next pulse, a definition prints nothing,
  state survives from one `eval` to the next, a compile error and a faulting line
  are reported with the session surviving, an unfinished line is refused without
  queueing, a bare `eval` prints the syntax, a context with no session refuses
  politely, `Self` is the acting character, `Dump` reaches the sink, two
  characters keep separate sessions, the interpreter passes the rest of the line
  through, the row is gated at 105, and it reaches a sleeping immortal.
- `ScriptThreadingTests` (8 cases, 7.4 and revised in 7.5): `eval` runs its
  submission on the thread that drains the queue and not on the caller's; `eval`
  queues rather than runs at the command; the socket path queues its submission
  onto the pulse and answers only once the pulse has run it; `Announce` from the
  socket reaches the staff only through the pulse; `Announce` from `eval` does not
  run at the command either; a second submission is refused while one is running;
  the socket and `eval` sessions do not share state; and one character's `eval`
  session is not another's. The affinity cases read the thread id on the thread
  itself and compare against a dedicated thread, which is never a pool thread, so
  they do not depend on how the runner schedules its work.
- Live probe (7.5 and 7.6): a loopback connection is answered with `Name: ` and nothing
  else, an unknown name and a wrong password get the same single refusal, and the
  third attempt gets `Too many attempts. Session closed.` before the socket
  closes. The positive half came with 7.6's development account: `admin` opened a
  session whose `Self!.Level` answered 110, joined the world for the length of
  that session and left it on `:quit` with `storedCharacters` still zero; the
  file's `ADMIN_PASS` worked once the environment's copy was removed; and the same
  build under `ASPNETCORE_ENVIRONMENT=Production` refused the account and warned
  that the value was ignored.
- Integration probe: with the corpus loaded, a level-110 listener subscribed to
  `wiznet`, a loopback session that captured the pulse drain's thread id, and the
  same id read back through `eval`. The announcement made from the socket reached
  the listener, which is the queued broadcast working; the id comparison itself
  proved nothing, because the live loop is pool-hosted and migrates between
  pulses, which is why the affinity claims live in the unit tests.
- Guide sweep (2026-11-02): every `csharp` block in this file, fifty-three of
  them, was pasted into a session on a server holding the full corpus, one line at
  a time, and checked for a compile error, a thrown exception, or a missing
  prompt. Sixteen failed the first time and the fixes are in the document, not in
  a note: `Act` is typed `ActFlags`, so a player bit has to be cast before
  `HasFlag` or `|=` and `HasFlag` throws at runtime on a different enum; there is
  no `AffectedBy.Invisible`, because invisibility is a shield in ROT 1.4; an
  anonymous type cannot repeat a member name; and nine blocks opened a brace or a
  method chain on its own line, which the session compiles one line at a time.
  That last finding became the rule in section 2.2.1.

## Related

- [Security model](../architecture/security.md)
- [MobProgs and the Roslyn pipeline](mobprogs-and-roslyn.md)
