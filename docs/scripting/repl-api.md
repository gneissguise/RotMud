# AOT admin language API reference

**Status:** Reference. The curated types and members the interpreter can reach. Checked against
`MemberRegistry.Types.txt` and the generated registry on 2026-12-06.

The interpreter is not reflection based. `MemberRegistry.Types.txt` lists the types; the generator
emits a direct getter, setter, method, or constructor for every supported member. A member that is
not in the generated file does not exist as far as the language is concerned. Regenerate with
`tools/generate-script-registry.sh` after changing the list.

## Globals

| Name | Type | Notes |
| --- | --- | --- |
| `World` | `MudWorld` | `Areas`, `Rooms`, `Characters`, `GameObjects`, `GetRoom(int)` |
| `Self` | `Character?` | the operator's character |
| `Announce` | method | one string argument; staff channel through Wiznet, queued on the pulse loop |

## `MudWorld`

Read-only collections and lookup:

- `Areas`, `Rooms`, `Characters`, `GameObjects` (wrapped as lists)
- `GetRoom(int vnum)`
- `NewCharacterId()`
- `MobilePrototypeCount`, `ObjectPrototypeCount`, `ShopCount`
- `Diagnostics`, `Helps`, `Socials`, `Time`, `Weather`, `Sunlight`

Host-only members are excluded by the generator: `EnqueueAction`, `DrainActions`,
`ActionDrainLimit`, `PendingActionCount`, and `Programs`.

## `Character`

Common reads and writes:

- identity: `Name`, `Level`, `Class`, `Race`, `Sex`, `IsNpc`
- location and state: `InRoom`, `Fighting`, `Position`, `DefaultPosition`, `WasInRoom`
- vitals: `Vitals.Hit`, `Vitals.MaxHit`, `Vitals.Mana`, `Vitals.MaxMana`, `Vitals.Move`,
  `Vitals.MaxMove`, `Vitals.Stun`
- visibility: `AffectedBy`, `ShieldedBy`, `InvisLevel`, `IncogLevel`, `GhostLevel`
- progression: `Experience`, `Trust`
- methods: `StopFighting()`, `MoveToRoom(Room)`, `SetWearLoc(GameObject, int)`,
  `Wear(GameObject, int)`, `Unwear(GameObject, bool)`

`Vitals` is a live view: `Self.Vitals.Hit = 10` changes the character, not a copy.

## `Room`

- `Vnum`, `Name`, `Characters`, `Objects`, `Area`
- `AddCharacter(Character)`, `RemoveCharacter(Character)`

## `GameObject`

- `Vnum`, `Keywords`, `ShortDescription`, `Description`
- `ItemType`, `Weight`, `Level`, `Cost`, `Timer`
- `WearLoc`, `WearFlags`, `ExtraFlags`
- `Owner`, `Killer`, `Clan`, `Class`
- `Contains`, `NextContent`, `PrevContent`
- `Affects`, `ExtraDescriptions`

## `AffectEngine` and `SkillTable`

`AffectEngine` is static:

```csharp
int poison = SkillTable.Lookup("poison");
AffectEngine.IsAffected(Self!, poison)
AffectEngine.Strip(Self!, poison)
AffectEngine.Find(Self!, poison)
```

`SkillTable.Lookup(string)` returns the skill number or `0`.

## Constants

- `Levels`: `Hero`, `Immortal`, `HighImmortal`, `Implementor`, `MaxLevel`, `TierClassMinimum`
- `Positions`: `Dead` through `Standing`

## Flag enums

`AffectedBy`, `ShieldFlags`, `CommFlags`, `WearFlags`, `RoomFlags`, `ExitFlags`, `ActFlags`,
`PlayerFlags`, `WiznetFlags`, `ExtraFlags`, `OffenseFlags`, `ImmunityFlags`,
`ResistanceFlags`, `VulnerabilityFlags`, `PartFlags`, and `FormFlags` are exposed as enum
members. Flag combinations use the bitwise operators:

```csharp
Self!.AffectedBy |= AffectedBy.Hide;
Self!.AffectedBy &= ~AffectedBy.Sneak;
Self!.AffectedBy.HasFlag(AffectedBy.Hide)
```

An enum prints by name, including a comma-separated combination of flags.

## Collections

`new List<T>()`:

- `Add(value)`, `Remove(value)`, `Contains(value)`, `Clear()`
- `Count`, indexer

`new Dictionary<K, V>()`:

- `Add(key, value)`, `Remove(key)`, `ContainsKey(key)`, `Clear()`
- `Count`, `Keys`, `Values`, indexer

`new HashSet<T>()`:

- `Add(value)`, `Remove(value)`, `Contains(value)`, `Clear()`
- `Count`

`foreach` walks a list, a set, a dictionary's keys, or a string's characters.

## Strings

`Length`, indexer, `Contains`, `StartsWith`, `EndsWith`, `ToUpperInvariant`,
`ToLowerInvariant`, `Trim`, `Replace`, `Substring`, `ToString`.

## Not in the language

LINQ, lambdas, anonymous types, `Dump`, `while`, `try`/`catch`, user-defined types or functions,
namespace access, and the host APIs the generator excludes. See
[the guide](repl-guide.md) for the grammar and [the cookbook](repl-cookbook.md) for recipes.
