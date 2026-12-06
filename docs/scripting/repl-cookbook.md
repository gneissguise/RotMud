# AOT admin language cookbook

**Status:** Reference. Working recipes in the AOT language. Each block stands alone. Checked against
the loopback admin REPL and the in-process `eval` command on 2026-12-06.

Two habits make a recipe safe. Read first, then write. And remember that a write is live in the
running world: it is picked up by the next autosave or by the player's next `save`, and it fights
any reset handler that owns the same field.

Start the listener against the live world, then log an immortal in and name that character in the
`EVAL` frame:

```bash
RotMud__Repl__Enabled=true \
RotMud__Repl__Token=change-me \
RotMud__Scripting__Mode=InProcess \
RotMud.Server --urls http://127.0.0.1:5000
```

`Self` is the in-play immortal named in the frame. The in-game `eval` command uses the same
language over the same world, with the acting character as `Self`, and needs
`RotMud__Scripting__Mode=InProcess` but no socket.

## 1. Getting your bearings

```csharp
Self!.Name
```

The language has no anonymous types, so print fields one at a time or with `Announce`:

```csharp
Announce(Self!.Name);
Announce(Self!.Level.ToString());
Announce(Self!.InRoom?.Vnum.ToString() ?? "nowhere");
```

What is loaded:

```csharp
World.Areas.Count
World.Rooms.Count
World.Characters.Count
World.GameObjects.Count
```

Find a mobile by keyword. Without LINQ, a loop is the filter:

```csharp
foreach (var c in World.Characters) {
    if (c.Name.Contains("guard")) {
        Announce(c.Name);
    }
}
```

Read a record one field at a time. `Dump` is not in the language; use the API reference.

## 2. Character issues

**A fight that will not end.** Clear both sides, or one keeps the other as its opponent:

```csharp
Character p = Self!;
Character? opponent = p.Fighting;
p.StopFighting();
opponent?.StopFighting();
p.Position
```

**Vitals wedged at zero, or a stun that never expires.**

```csharp
Self!.Vitals.Hit = Self!.Vitals.MaxHit;
Self!.Vitals.Mana = Self!.Vitals.MaxMana;
Self!.Vitals.Move = Self!.Vitals.MaxMove;
Self!.Vitals.Stun = 0;
Self!.Position = Positions.Standing;
Self!.Vitals.Hit
```

**A body left out of the world.**

```csharp
foreach (var c in World.Characters) {
    if (c.InRoom is null) {
        Announce(c.Name);
    }
}
```

```csharp
Character? lost = World.Characters[0];
Room? home = lost?.WasInRoom ?? World.GetRoom(3001);
lost?.MoveToRoom(home!)
```

**Affects that will not clear.**

```csharp
int poison = SkillTable.Lookup("poison");
AffectEngine.IsAffected(Self!, poison)
AffectEngine.Strip(Self!, poison)
Self!.AffectedBy
```

**Invisible, hidden, or sneaking with nothing to thank for it.**

```csharp
Self!.AffectedBy &= ~(AffectedBy.Hide | AffectedBy.Sneak);
Self!.ShieldedBy &= ~ShieldFlags.Invisible;
Self!.InvisLevel = 0;
Self!.IncogLevel = 0;
Self!.AffectedBy
```

**A ghost that cannot be seen or un-ghosted.**

```csharp
Self!.GhostLevel = 0;
Self!.InvisLevel = 0;
Self!.GhostLevel
```

**Level, experience, and trust.**

```csharp
Character p = Self!;
p.Level = Levels.Hero;
p.Experience = 0;
p.Trust = 0;
p.Level
```

## 3. Objects

Find a worn item by slot:

```csharp
Self!.GetEquipment(WearSlots.Body)?.ShortDescription
```

## 4. Rooms and resets

Print every room in an area, one line at a time:

```csharp
foreach (var room in World.Rooms) {
    Announce(room.Vnum.ToString() + " " + room.Name);
}
```

Count what is alive:

```csharp
World.Characters.Count
World.GameObjects.Count
```

## 5. Collections and flags

Build a list of characters:

```csharp
var players = new List<Character>();
foreach (var c in World.Characters) {
    if (!c.IsNpc) {
        players.Add(c);
    }
}
players.Count
```

A flag round trip:

```csharp
Self!.AffectedBy |= AffectedBy.Hide;
Self!.AffectedBy.HasFlag(AffectedBy.Hide)
Self!.AffectedBy &= ~AffectedBy.Hide;
Self!.AffectedBy
```

A string helper:

```csharp
Self!.Name.StartsWith("Test")
Self!.Name.ToLowerInvariant()
```

## 6. What to do when a recipe does not compile

The language reports a line and column, not a C# error code. Check:

1. Is the member in [the API reference](repl-api.md)? A member outside the generated registry does
   not exist, even if the C# type has it.
2. Is the expression LINQ or a lambda? Neither is supported. Use `foreach` and `if`.
3. Is the block finished? A `{`, `(`, `[`, string, or comment still open asks for another line.
4. Is the value the right type? Assignments convert numbers, strings, characters, enums, and
   objects, but a method with an incompatible argument is refused.

See [the guide](repl-guide.md) for the grammar and safety rules.
