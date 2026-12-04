# REPL Cookbook

**Status:** Reference. Working recipes for the C# REPL: each one is a submission
you can paste, ordered from finding your bearings to auditing the whole world.
The main AOT app does not host the loopback listener; the live-world recipes
require a JIT host that references `RotMud.Server.Repl`. The sidecar
`--interactive` prompt is useful for the recipes that only inspect the shipped
world, but it cannot see the main app's live characters. Checked against the port
on 2026-12-03.

Each block below is one submission, meant to be pasted rather than retyped, and
each stands alone: nothing depends on a variable defined in an earlier block, so
a block can be read straight out of this file into a session. A block that ends
in an expression prints that value, which is how the recipes show their result.

Two habits make them safe. Read first (`Dump`, or a filter that prints), then
write. And remember that a write is live in the running world: it is picked up by
the next autosave or by the player's next `save`, and it fights any reset handler
that owns the same field, which [the safety rules](repl-guide.md#7-safety-rules)
explain.

Every live-world recipe works the same way from either account. With an immortal
character you sign in as that character and `Self` is them:

```
nc 127.0.0.1 4040          # JIT host with RotMud.Server.Repl
Name: Tester
Password: ********
```

With the development `admin` account
([the admin account](repl-guide.md#211-the-development-admin-account)) you sign in
as `admin` and `Self` is a transient Implementor in the start room:

```
nc 127.0.0.1 4040          # JIT host with RotMud.Server.Repl
Name: admin
Password: ********
```

For the sidecar's own world, use the local prompt instead:

```
dotnet run --project src/RotMud.Scripting.Sidecar -- --interactive
> World.Rooms.Count
4072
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

Every name these recipes use is listed in [the API reference](repl-api.md). If a
recipe will not compile, the missing member is usually there rather than in the
world.

## 1. Getting your bearings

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

## 2. Character issues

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
prompt tokens are the ones in
[ANSI and prompt](../reference/ansi-and-prompt.md):

```csharp
Self!.Prompt = "<%dhp %mm %vmv> ";
Self!.Lines = PageLengths.Default;
Self!.Prefix = "";

new { Self!.Prompt, Self!.Lines }
```

## 3. Mobile issues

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

## 4. Room issues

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

## 5. Area issues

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
here, because the save queue is in `RotMud.Server` too;
[what is out of reach](repl-api.md#10-what-is-out-of-reach-and-what-to-do-instead)
has the substitute.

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

## 6. Audits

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

## Related

- [REPL guide](repl-guide.md): connecting, the wire protocol, the session model,
  `eval`, safety, and troubleshooting.
- [REPL API reference](repl-api.md): every name these recipes use.
- [Staff tools](../operations/staff-tools.md): the in-game verbs that do the
  same repairs with messages attached.
