# REPL API Reference

**Status:** Reference. The complete surface a REPL submission can name: the four
ambient globals, the imports that are already there, every member of the world and
character models, the flag vectors, the constant tables, and what is deliberately
out of reach. Checked against the port on 2026-11-04.

A submission is C# in a script that has four ambient names, a fixed set of
imports, and three assemblies it can reach. Everything else needs a `using` line,
and anything in a fourth assembly is not reachable at all. This page is the whole
of that surface, so a compile error is usually answered here rather than by
guessing at a member name.

The other two REPL pages: [the guide](repl-guide.md) covers connecting, the wire
protocol, the session model, `eval`, and the safety rules. [The cookbook](repl-cookbook.md)
is the recipes.

## 1. Imports that are already there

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
`RotMud.Commands`, which is a different assembly: see
[what is out of reach](#10-what-is-out-of-reach-and-what-to-do-instead).

## 2. `MudWorld`

| Member | What it gives you |
| --- | --- |
| `Areas`, `Rooms`, `Characters`, `GameObjects` | Read-only lists of the live objects. `Characters` holds mobiles too; `GameObjects` is the append-ordered `LiveObjectList` with `Head`, `Tail`, and `Count` |
| `GetRoom(vnum)`, `TryGetRoom(vnum, out room)` | A room by vnum |
| `GetAreaForVnum(vnum)` | The area whose range covers a vnum |
| `GetMobilePrototype(vnum)`, `GetObjectPrototype(vnum)` | The `#MOBILES` or `#OBJECTS` record, not a live instance |
| `GetShop(keeperVnum)` | A `ShopData`, or null |
| `CountMobiles(vnum)`, `CountObjects(vnum)` | Live instance counts, which is what `#RESETS` limits read |
| `MobilePrototypeCount`, `ObjectPrototypeCount`, `ShopCount` | How much the corpus loaded |
| `Time`, `Weather`, `Sunlight`, `BootTime`, `NowSeconds`, `Clock` | The clock and the sky |
| `GlobalQuest`, `PeakPlayers`, `IsPm`, `ChainRoom` | World flags |
| `Generator`, `MobTriggerEnabled` | The world's dice and its `MOBtrigger` switch, both per world |
| `Boards`, `Wizards`, `Songs`, `Channel`, `Mayor` | Notes, the wizlist, the jukebox, and the mayor's route |
| `Diagnostics`, `Helps`, `Socials`, `Programs` | Load-time warnings, the help index, the socials, and the mob program resolver |
| `FollowersOf(leader)` | The characters following somebody |
| `AddCharacter`, `RemoveCharacter`, `AddGameObject`, `RemoveGameObject`, `AddRoom`, `AddMobile`, `AddObject`, `AddArea`, `AddShop`, `RemoveShop` | The mutation surface, on the pulse |
| `EnqueueAction(action)`, `DrainActions(count)`, `PendingActionCount` | The action queue itself |
| `WaitForActionAsync(token)` | Completes when the queue is non-empty, for a host that pumps instead of ticking |
| `NewCharacterId()` | The next runtime character id |

Three lookups, which is what most recipes need:

```csharp
World.GetRoom(3001)?.Name                                // the temple, by vnum
World.GetAreaForVnum(3001)?.Name                          // the area that owns it
World.Characters.Where(c => c.IsNpc && c.Name.Contains("guard")).ToList()   // live bodies
```

## 3. `Character`

| Group | Members |
| --- | --- |
| Identity | `Id`, `Name`, `Level`, `Trust`, `Class`, `Race`, `Sex`, `TrueSex`, `Position`, `DefaultPosition`, `Size`, `Material`, `Clan`, `Clead`, `Invited`, `Tier`, `Security`, `GhostLevel`, `InvisLevel`, `IncogLevel` |
| Vitals and meters | `Vitals` (`Hit`, `MaxHit`, `Mana`, `MaxMana`, `Move`, `MaxMove`, `Stun`, `IsStunned`), `Conditions`, `Wimpy`, `SavingThrow`, `HitRoll`, `DamRoll`, `Damage`, `ArmorClass`, `Alignment`, `Experience`, `QuestPoints`, `Practice`, `Train`, `CreationPoints` |
| Skills and stats | `Learned`, `GetLearned(skill)`, `SetLearned(skill, value)`, `KnowsSkill(skill)`, `KnownGroups`, `KnowsGroup`, `LearnGroup`, `ForgetGroup`, `GetCurrentStat(stat)`, `GetMaximumTrain(stat)`, `PermStats`, `ModStats` |
| Flag vectors | `Act`, `AffectedBy`, `ShieldedBy`, `Comm`, `Wiznet`, `Immunity`, `Resistance`, `Vulnerability`, `Form`, `Parts`, `Offense` |
| Affects | `Affects`, the live list, plus `AffectEngine` in [the helper table](#9-helpers-worth-knowing) |
| Fight and state | `Fighting`, `StartFighting(victim)`, `StopFighting()`, `Wait`, `Daze`, `Timer`, `Hastimer`, `Attacker`, `IsAwake` |
| Place | `InRoom`, `WasInRoom`, `NextInRoom`, `PrevInRoom`, `On`, `MoveToRoom(room)`, `LeaveRoom()`, `Master`, `Leader`, `Pet`, `Reply` |
| Belongings | `Carrying`, `GetEquipment(slot)`, `Wear(item, slot)`, `Unwear(item)`, `CanUse(item)`, `AddCarried(item)`, `RemoveCarried(item)`, `CarryNumber`, `CarryWeight`, `CarryCapacityNumber`, `CarryCapacityWeight` |
| Display | `ShortDescription`, `LongDescription`, `Description`, `Title`, `WhoDescription`, `Prompt`, `Prefix`, `Color`, `ChannelColours`, `Lines`, `Aliases`, `Forgotten` |
| Time | `Played`, `Logon`, `LastLevel` |
| Traces and bookkeeping | `TrackFrom`, `TrackTo`, `RecordTrack(fromVnum, toVnum, flying)`, `Dupes`, `NoteReadStamps`, `DraftNote`, `Wedpost`, `ConfirmDelete`, `ConfirmReroll`, `BamfIn`, `BamfOut`, `GotoPoint`, `ProgTarget`, `ProgDelay` |
| Shape | `IsNpc`, `IsImmortal`, `Prototype` (the `MobileData` a mobile was cloned from), `Character.FromPrototype(prototype, id)` |

`Vitals` is a `ref` property, so `Self!.Vitals.Hit = 100` writes through to the
character. `Position` and `DefaultPosition` take `Positions` constants, and
`IsAwake` is `Position > Positions.Sleeping`.

## 4. `Room` and `Exit`

| Member | Notes |
| --- | --- |
| `Vnum`, `Name`, `Area`, `Prototype` | `Prototype` is the `RoomData` record, which is where the description and the sector live |
| `Flags`, `Light` | The runtime room flags and the current light count |
| `People`, `Contents` | Heads of two doubly linked lists (`NextInRoom`/`PrevInRoom`, `NextContent`/`PrevContent`) |
| `Exits` | Twelve `Exit?` slots, indexed by `Directions` |
| `AddCharacter`, `RemoveCharacter`, `AddObject`, `RemoveObject` | Membership, on the pulse |

`RoomData` carries `Name`, `Description`, `Flags`, `SectorType`, `HealRate`,
`ManaRate`, `Clan`, `Owner`, `ExtraDescriptions`, `Resets`, and `Exits` as
`DoorData?[]`. Its `Vnum` is `init` only; everything else is editable.

`People` and `Contents` are heads, not collections, so neither can be queried
with LINQ or indexed. [The cookbook](repl-cookbook.md#4-room-issues) walks them.

`Exit` carries `Direction`, `ToRoom`, `Flags`, `ResetFlags`, `IsDoor`, `Key`, and
`Prototype` (the `DoorData`). `ToRoom` is the live link, so pointing it somewhere
else is how an exit is repaired.

## 5. `GameObject`

| Group | Members |
| --- | --- |
| Identity | `Vnum`, `Prototype`, `ItemType`, `Keywords`, `ShortDescription`, `Description`, `Level`, `Weight`, `Cost`, `Value` (five slots), `Timer` |
| Flags | `ExtraFlags`, `WearFlags`, `WearLoc`, `Enchanted`, `Clan`, `Class`, `Owner`, `Killer` |
| Contents | `Contents`, `NextContent`, `PrevContent`, `InObject`, `On`, `CarriedBy`, `InRoom` |
| Queries | `IsTakeable`, `ContentsCount`, `TotalWeight`, `TrueWeight`, `TotalNumber`, `CountUsers()` |
| Movement | `Detach()`, `MoveToRoom(room)`, `MoveToCharacter(owner)`, `MoveInto(container)`, `AddContent(item)`, `RemoveContent(item)`, `GameObject.FromPrototype(prototype)` |
| Text and affects | `ExtraDescriptions`, `Affects`, plus `AffectEngine` in [the helper table](#9-helpers-worth-knowing) |

`Value` is a live `int[]`, so `item.Value[0] = 5` edits the instance. The
prototype's own slots are `ObjectData.Value`, which is what a reset clones.

## 6. Areas and prototypes

| Type | Members |
| --- | --- |
| `Area` | `Vnum`, `Name`, `Header`, `MinVnum`, `MaxVnum`, `Contains(vnum)`, `Mobiles`, `Objects`, `Rooms`, `Shops`, `MobProgs`, `Specials`, `Helps`, `Socials`, `Age`, `PlayerCount`, `IsEmpty`, `Changed`, `Added` |
| `MobileData` | `Vnum`, `PlayerName`, `ShortDescription`, `LongDescription`, `Description`, `Race`, `Act`, `AffectedBy`, `ShieldedBy`, `Alignment`, `Group`, `Level`, `HitRoll`, `Hit`, `Mana`, `Damage` (dice), `ArmorClass`, `Offense`, `Immunity`, `Resistance`, `Vulnerability`, `Form`, `Parts`, `Size`, `Material`, `Wealth`, `StartPosition`, `DefaultPosition`, `Sex`, `SpecFun`, `MobProgFlags`, `MobProgs`, `DeathDescription`, `SayDescription`, `Killed` |
| `ObjectData` | `Vnum`, `Name`, `ShortDescription`, `Description`, `Material`, `ItemType`, `ExtraFlags`, `WearFlags`, `Value`, `Level`, `Weight`, `Cost`, `Condition`, `Affects`, `ExtraDescriptions`, `Clan`, `Class` |

Editing a prototype changes what the next reset spawns and nothing that is
already alive. Editing the live instance changes what is in play until the area
repopulates. That difference is the whole of
[the character recipes](repl-cookbook.md#2-character-issues).

## 7. Flag vectors, and how the packed ones read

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

## 8. Constants and tables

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
which is what the affect helpers expect:

```csharp
SkillTable.Lookup("poison")
SkillTable.Lookup("sanctuary")
```

## 9. Helpers worth knowing

| Helper | What it does |
| --- | --- |
| `AffectEngine.Find(character, skill)`, `IsAffected(character, skill)` | The `Affect` on a character for one skill, or null |
| `AffectEngine.Strip(character, skill)` | Removes that skill's affects and unapplies them. Returns how many went |
| `AffectEngine.Add(character, affect)`, `Join(character, affect)`, `Remove(character, affect)` | Applies, refreshes, or removes one effect |
| `AffectEngine.AddToObject(item, affect)`, `RemoveFromObject(item, affect)`, `FindOnObject(item, skill)` | The same for an object |
| `AreaReset.ResetArea(world, area, random)`, `ResetRoom(world, room, random)` | One repop, on demand |
| `AreaUpdate.Tick(world, random)` | The `area_update` pass the pulse schedules; an audit tool rather than a repair |
| `MoneyFactory.Create(world, currency)`, `ValueOf(item)` | Builds the right coin or pile object for an amount, or reads one |
| `Dump`, `Announce` | [The ambient globals](repl-guide.md#4-ambient-globals) |

`Affect` itself is the record an `AffectEngine` call takes: `Where` and `Type` are
required, and `Level`, `Duration`, `Location`, `Modifier`, and `BitVector` are
the rest. Building one by hand is rare; stripping and listing are the common
operations.

## 10. What is out of reach, and what to do instead

| Out of reach | Why | Do this instead |
| --- | --- | --- |
| Verbs (`kill`, `cast`, `goto`, `asave`) | They live in `RotMud.Commands`, a fourth assembly the script does not reference | Change the model directly: `MoveToRoom` instead of `goto`, `AddCarried` instead of `give` |
| `Fight`, `Spells`, `Damage` | Same assembly | Use `Character.StartFighting`, `StopFighting`, and the vitals |
| The OLC editors and the mob statement library | Same assembly | [The cookbook](repl-cookbook.md) edits the same records the editors write |
| The transport (`DescriptorData`, `IConnectionDirectory`) | `RotMud.Server` | Nothing: a session cannot close another connection or see a snoop |
| Persistence (`CharacterSaver`, `CharacterRepository`) | `RotMud.Server` | Let the autosave run, or have the player `save`; a session write is picked up by the next snapshot |

The rule behind the table is that the session repairs state. Anything that is a
verb with its own lag, messages, and refusals stays in the game, and
[the safety rules](repl-guide.md#7-safety-rules) explain why a mutation that
fights the pulse loses.

A session runs with the server's own file permissions. The reference list is
short, but `System.IO` is part of the core library every compilation must carry,
so `File`, `Directory`, and `Path` all work, and a relative path resolves from
the server's working directory (`src/RotMud.Server` under `dotnet run`).
`System.Diagnostics.Process` is the one that is genuinely absent, so no session
can start or signal a process.

## Related

- [REPL guide](repl-guide.md): connecting, the wire protocol, the session model,
  `eval`, safety, and troubleshooting.
- [REPL cookbook](repl-cookbook.md): the same names used in working recipes.
- [MobProgs and the Roslyn pipeline](mobprogs-and-roslyn.md): the other way code
  reaches the world.
