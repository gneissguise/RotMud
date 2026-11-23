using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The travel spells and the gate command: <c>pass door</c>, <c>word of recall</c>,
/// <c>teleport</c>, <c>summon</c>, <c>portal</c>, <c>nexus</c>, <c>locate object</c>, and
/// <c>enter</c>.
/// </summary>
/// <remarks>
/// A scripted generator makes the random room a fact: the draw reads the value modulo the vnum
/// range, so a value of nine hundred and ninety-nine always lands on room 999 when that room
/// exists. The object searches use the same value, which is why the cases that need a lucky roll
/// pass zero and the ones that need an unlucky one pass nine hundred and ninety-nine.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class TravelSpellTests
{
    private const int Lands = 999;
    private const int Lucky = 0;

    [Fact]
    public void Find_ResolvesEveryTravelSpell()
    {
        int[] slots =
        [
            SpellSlots.PassDoor,
            SpellSlots.WordOfRecall,
            SpellSlots.Teleport,
            SpellSlots.Summon,
            SpellSlots.Portal,
            SpellSlots.Nexus,
            SpellSlots.LocateObject,
        ];

        Assert.All(slots, slot =>
        {
            Assert.True(slot > 0);
            Assert.NotNull(Spells.Find(slot));
        });
    }

    [Fact]
    public void PassDoor_TurnsTheTargetTranslucent()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Spells.Find(SpellSlots.PassDoor)!(context, SpellSlots.PassDoor, 20, caster, caster, null);

        Assert.NotEqual(0UL, (ulong)(caster.AffectedBy & AffectedBy.PassDoor));
        Assert.Contains("You turn translucent.", sink.TextFor(caster));
    }

    [Fact]
    public void PassDoor_RefusesASecondCasting()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Spells.Find(SpellSlots.PassDoor)!(context, SpellSlots.PassDoor, 20, caster, caster, null);
        Spells.Find(SpellSlots.PassDoor)!(context, SpellSlots.PassDoor, 20, caster, caster, null);

        Assert.Contains("You are already out of phase.", sink.TextFor(caster));
    }

    [Fact]
    public void WordOfRecall_TakesAGoodCasterToTheTemple()
    {
        (MudWorld world, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        caster.Alignment = 500;
        caster.Vitals.Move = 100;

        Spells.Find(SpellSlots.WordOfRecall)!(context, SpellSlots.WordOfRecall, 20, caster, caster, null);

        Assert.Equal(RoomVnums.Temple, caster.InRoom!.Vnum);
        Assert.Equal(50, caster.Vitals.Move);
        Assert.Same(world.GetRoom(RoomVnums.Temple), caster.InRoom);
        Assert.Contains("The Temple", sink.TextFor(caster));
    }

    [Fact]
    public void WordOfRecall_TakesAnEvilCasterToTheDarkTemple()
    {
        (_, Character caster, RecordingSink _, SpellContext context) = Setup(Lands);

        caster.Alignment = -500;

        Spells.Find(SpellSlots.WordOfRecall)!(context, SpellSlots.WordOfRecall, 20, caster, caster, null);

        Assert.Equal(RoomVnums.TempleEvil, caster.InRoom!.Vnum);
    }

    [Fact]
    public void WordOfRecall_RefusesANoRecallRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3900, flags: RoomFlags.NoRecall),
            CommandFixtures.CreateRoomData(RoomVnums.Temple),
            CommandFixtures.CreateRoomData(RoomVnums.TempleEvil));

        Room start = world.GetRoom(3900)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", start, level: 20);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random));

        Spells.Find(SpellSlots.WordOfRecall)!(context, SpellSlots.WordOfRecall, 20, caster, caster, null);

        Assert.Same(start, caster.InRoom);
        Assert.Contains("Spell failed.", sink.TextFor(caster));
    }

    [Fact]
    public void WordOfRecall_RefusesACursedCaster()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        caster.AffectedBy |= AffectedBy.Curse;

        Spells.Find(SpellSlots.WordOfRecall)!(context, SpellSlots.WordOfRecall, 20, caster, caster, null);

        Assert.Contains("Spell failed.", sink.TextFor(caster));
    }

    [Fact]
    public void Teleport_SendsTheCasterToTheDrawnRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(999));
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", world.GetRoom(3001)!, level: 20);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random));

        Spells.Find(SpellSlots.Teleport)!(context, SpellSlots.Teleport, 20, caster, caster, null);

        Assert.Equal(999, caster.InRoom!.Vnum);
    }

    [Fact]
    public void Teleport_RefusesANoRecallRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, flags: RoomFlags.NoRecall),
            CommandFixtures.CreateRoomData(999));
        Room start = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", start, level: 20);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random));

        Spells.Find(SpellSlots.Teleport)!(context, SpellSlots.Teleport, 20, caster, caster, null);

        Assert.Same(start, caster.InRoom);
        Assert.Contains("You failed.", sink.TextFor(caster));
    }

    [Fact]
    public void Teleport_GivesUpWhenEveryRoomIsRefused()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(999, flags: RoomFlags.Safe));
        Room start = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", start, level: 20);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random));

        Spells.Find(SpellSlots.Teleport)!(context, SpellSlots.Teleport, 20, caster, caster, null);

        Assert.Same(start, caster.InRoom);
        Assert.Contains("You failed.", sink.TextFor(caster));
    }

    [Fact]
    public void Summon_PullsTheVictimToTheCaster()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Room here = world.GetRoom(3001)!;
        Room there = world.GetRoom(3002)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", here, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", there, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random), "Victim");

        Spells.Find(SpellSlots.Summon)!(context, SpellSlots.Summon, 20, caster, null, null);

        Assert.Same(here, victim.InRoom);
        Assert.Contains("Caster has summoned you!", sink.TextFor(victim));
    }

    [Fact]
    public void Summon_RefusesAFightingVictim()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Room here = world.GetRoom(3001)!;
        Room there = world.GetRoom(3002)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", here, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", there, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random), "Victim");

        victim.StartFighting(caster);

        Spells.Find(SpellSlots.Summon)!(context, SpellSlots.Summon, 20, caster, null, null);

        Assert.Same(there, victim.InRoom);
        Assert.Contains("You failed.", sink.TextFor(caster));
    }

    [Fact]
    public void Summon_RefusesASafeRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002, flags: RoomFlags.Safe));
        Room here = world.GetRoom(3001)!;
        Room there = world.GetRoom(3002)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", here, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", there, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random), "Victim");

        Spells.Find(SpellSlots.Summon)!(context, SpellSlots.Summon, 20, caster, null, null);

        Assert.Same(there, victim.InRoom);
        Assert.Contains("You failed.", sink.TextFor(caster));
    }

    [Fact]
    public void Portal_RaisesAGateAndSpendsTheStone()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            PortalSetup();

        GameObject stone = Hold(caster, ItemTypes.WarpStone);

        Spells.Find(SpellSlots.Portal)!(context, SpellSlots.Portal, 20, caster, victim, null);

        Assert.Null(stone.CarriedBy);
        Assert.DoesNotContain(stone, world.GameObjects);
        Assert.Contains("It flares brightly and vanishes!", sink.TextFor(caster));

        GameObject portal = Assert.Single(Gates(world), gate => ReferenceEquals(gate.InRoom, caster.InRoom));

        Assert.Equal(victim.InRoom!.Vnum, portal.Value[3]);
        Assert.Equal(2 + (20 / 25), portal.Timer);
    }

    [Fact]
    public void Portal_RefusesWithoutAStone()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            PortalSetup();

        Spells.Find(SpellSlots.Portal)!(context, SpellSlots.Portal, 20, caster, victim, null);

        Assert.Empty(Gates(world));
        Assert.Contains("You lack the proper component for this spell.", sink.TextFor(caster));
    }

    [Fact]
    public void Nexus_RaisesTwoGatesThatPointAtEachOther()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink _, SpellContext context) =
            PortalSetup();

        Hold(caster, ItemTypes.WarpStone);

        Spells.Find(SpellSlots.Nexus)!(context, SpellSlots.Nexus, 20, caster, victim, null);

        List<GameObject> gates = Gates(world);

        Assert.Equal(2, gates.Count);
        Assert.Contains(gates, gate => gate.Value[3] == victim.InRoom!.Vnum);
        Assert.Contains(gates, gate => gate.Value[3] == caster.InRoom!.Vnum);
        Assert.All(gates, gate => Assert.Equal(1 + (20 / 10), gate.Timer));
    }

    [Fact]
    public void LocateObject_ReportsTheRoomAnItemSitsIn()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001, name: "The Square"));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lucky);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random), "sword");

        Item(world, room, "a long sword");

        Spells.Find(SpellSlots.LocateObject)!(context, SpellSlots.LocateObject, 20, caster, null, null);

        Assert.Contains("one is in The Square", sink.TextFor(caster));
    }

    [Fact]
    public void LocateObject_ReportsWhoCarriesAnItem()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character holder = CommandFixtures.CreatePlayer(world, "Holder", room, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lucky);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random), "sword");

        Item(world, room, "a long sword").MoveToCharacter(holder);

        Spells.Find(SpellSlots.LocateObject)!(context, SpellSlots.LocateObject, 20, caster, null, null);

        Assert.Contains("one is carried by Holder", sink.TextFor(caster));
    }

    [Fact]
    public void LocateObject_SaysSoWhenTheRollFails()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random), "sword");

        Item(world, room, "a long sword");

        Spells.Find(SpellSlots.LocateObject)!(context, SpellSlots.LocateObject, 20, caster, null, null);

        Assert.Contains("Nothing like that in heaven or earth.", sink.TextFor(caster));
    }

    [Fact]
    public void Enter_WalksThroughAGate()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Room start = world.GetRoom(3001)!;
        Room destination = world.GetRoom(3002)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", start, level: 20);

        Gate(world, start, destination.Vnum, charges: 3);

        CommandFixtures.Run(world, caster, "enter gate");

        Assert.Same(destination, caster.InRoom);
    }

    [Fact]
    public void Enter_RefusesAClosedGate()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Room start = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", start, level: 20);

        Gate(world, start, world.GetRoom(3002)!.Vnum, charges: 3, doorFlags: ExitFlags.Closed);

        Assert.Contains("You can't seem to find a way in.", CommandFixtures.Run(world, caster, "enter gate"));
        Assert.Same(start, caster.InRoom);
    }

    [Fact]
    public void Enter_SaysSoWhenThereIsNoGate()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", world.GetRoom(3001)!, level: 20);

        Assert.Contains("You don't see that here.", CommandFixtures.Run(world, caster, "enter gate"));
    }

    [Fact]
    public void Enter_RefusesACursedTraveller()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Room start = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", start, level: 20);

        caster.AffectedBy |= AffectedBy.Curse;
        Gate(world, start, world.GetRoom(3002)!.Vnum, charges: 3);

        Assert.Contains("Something prevents you from leaving...", CommandFixtures.Run(world, caster, "enter gate"));
        Assert.Same(start, caster.InRoom);
    }

    private static GameObject Item(MudWorld world, Room room, string description)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 8001,
            Name = "sword long",
            ShortDescription = description,
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Level = 1,
            Value = [0, 1, 4, 0, 0],
        })
        {
            Level = 1,
        };

        world.AddGameObject(item);
        item.MoveToRoom(room);
        return item;
    }

    private static GameObject Gate(
        MudWorld world,
        Room room,
        int destination,
        int charges,
        ExitFlags doorFlags = ExitFlags.None)
    {
        GameObject portal = new(new ObjectData
        {
            Vnum = ObjectVnums.Portal,
            Name = "gate portal",
            ShortDescription = "a shimmering gate",
            Description = "",
            ItemType = ItemTypes.Portal,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = [charges, (int)doorFlags, 0, destination],
        })
        {
            Level = 1,
        };

        world.AddGameObject(portal);
        portal.MoveToRoom(room);
        return portal;
    }

    private static GameObject Hold(Character character, int itemType)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 8101,
            Name = "stone warp",
            ShortDescription = "a warp stone",
            Description = "",
            ItemType = itemType,
            WearFlags = WearFlags.Take | WearFlags.Hold,
            Level = 1,
            Value = [0, 0, 0, 0, 0],
        })
        {
            Level = 1,
        };

        character.AddCarried(item);
        character.Wear(item, WearSlots.Hold);
        return item;
    }

    private static List<GameObject> Gates(MudWorld world) =>
        [.. world.GameObjects.Where(item => item.Prototype.ItemType == ItemTypes.Portal)];

    private static (
        MudWorld World,
        Character Caster,
        Character Victim,
        RecordingSink Sink,
        SpellContext Context) PortalSetup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Room here = world.GetRoom(3001)!;
        Room there = world.GetRoom(3002)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", here, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", there, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = ObjectVnums.Portal,
            Name = "gate portal",
            ShortDescription = "a shimmering gate",
            Description = "",
            ItemType = ItemTypes.Portal,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

        return (world, caster, victim, sink, new SpellContext(world, sink, random, new Fight(world, sink, random), "Victim"));
    }

    private static (MudWorld World, Character Caster, RecordingSink Sink, SpellContext Context) Setup(int roll)
    {
        (MudWorld world, Character caster, Character _, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll);

        return (world, caster, sink, context);
    }

    private static (
        MudWorld World,
        Character Caster,
        Character Victim,
        RecordingSink Sink,
        SpellContext Context) SetupWithSink(int roll)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3900),
            CommandFixtures.CreateRoomData(RoomVnums.Temple, name: "The Temple"),
            CommandFixtures.CreateRoomData(RoomVnums.TempleEvil, name: "The Dark Temple"));

        Room room = world.GetRoom(3900)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(roll);

        return (world, caster, victim, sink, new SpellContext(world, sink, random, new Fight(world, sink, random)));
    }
}
