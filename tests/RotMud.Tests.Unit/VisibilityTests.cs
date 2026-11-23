using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The four visibility predicates in <c>handler.c</c>, including the clauses the port used to
/// skip: the sneak roll in <c>can_see</c>, the clan clause in <c>can_see_room</c>, the owner
/// clause in <c>room_is_private</c>, and the whole tail of <c>can_see_obj</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class VisibilityTests
{
    [Fact]
    public void CanSee_ASneakerHidesWhenTheRollIsBelowTheirChance()
    {
        (Character viewer, Character sneaker) = Pair();

        // 0 skill, dexterity 13 (+19), observer intelligence 13 (-26), and the level gap of
        // 60 against 60 with the sneaker's three halves counted, which adds 30: a chance of 23.
        Assert.False(Visibility.CanSee(viewer, sneaker, new MudWorld(), new ScriptedRandom(21)));
    }

    [Fact]
    public void CanSee_ASneakerShowsWhenTheRollReachesTheirChance()
    {
        (Character viewer, Character sneaker) = Pair();

        Assert.True(Visibility.CanSee(viewer, sneaker, new MudWorld(), new ScriptedRandom(22)));
    }

    [Fact]
    public void CanSee_DetectHiddenSkipsTheSneakRoll()
    {
        (Character viewer, Character sneaker) = Pair();
        viewer.AffectedBy |= AffectedBy.DetectHidden;

        Assert.True(Visibility.CanSee(viewer, sneaker, new MudWorld(), new ScriptedRandom(0)));
    }

    [Fact]
    public void CanSee_ASneakingCharacterWhoIsFightingIsVisible()
    {
        (Character viewer, Character sneaker) = Pair();
        sneaker.Fighting = viewer;

        Assert.True(Visibility.CanSee(viewer, sneaker, new MudWorld(), new ScriptedRandom(0)));
    }

    [Fact]
    public void CanSee_ASharpObserverSeesThroughEvenTheBestRoll()
    {
        (Character viewer, Character sneaker) = Pair();
        viewer.Level = Levels.Immortal;
        viewer.PermStats[Stats.Intelligence] = Stats.Maximum;

        // 0 + 19 - 50 - (100 - 90) is minus 41, so even a roll of one clears it.
        Assert.True(Visibility.CanSee(viewer, sneaker, new MudWorld(), new ScriptedRandom(0)));
    }

    [Fact]
    public void CanSeeRoom_RefusesAMortalOutsideTheRoomsClan()
    {
        (MudWorld world, Character walker) = ClanWorld(roomClan: 5);
        walker.Clan = 0;

        Assert.False(Visibility.CanSeeRoom(walker, walker.InRoom!));
        Assert.NotNull(world);
    }

    [Fact]
    public void CanSeeRoom_LetsTheClanInAndExemptsImmortals()
    {
        (_, Character member) = ClanWorld(roomClan: 5);
        member.Clan = 5;

        (_, Character immortal) = ClanWorld(roomClan: 5);
        immortal.Level = Levels.MaxLevel;

        (_, Character outsider) = ClanWorld(roomClan: 0);
        outsider.Clan = 9;

        Assert.True(Visibility.CanSeeRoom(member, member.InRoom!));
        Assert.True(Visibility.CanSeeRoom(immortal, immortal.InRoom!));
        Assert.True(Visibility.CanSeeRoom(outsider, outsider.InRoom!));
    }

    [Fact]
    public void RoomIsPrivate_AnOwnerClosesTheRoomToEverybody()
    {
        (_, Character walker) = ClanWorld(roomClan: 0, owner: "Bilbo");

        Assert.True(Visibility.RoomIsPrivate(walker, walker.InRoom!));
    }

    [Fact]
    public void RoomIsPrivate_AnUnownedRoomWithNoFlagsIsOpen()
    {
        (_, Character walker) = ClanWorld(roomClan: 0);

        Assert.False(Visibility.RoomIsPrivate(walker, walker.InRoom!));
    }

    [Fact]
    public void CanSeeObject_AnExitObjectIsNeverVisible()
    {
        (MudWorld world, Character viewer) = ObjectWorld();
        GameObject gate = Place(world, viewer.InRoom!, Item(vnum: 4001, ItemTypes.Exit));

        Assert.False(Visibility.CanSeeObject(viewer, gate));

        viewer.Act |= (ActFlags)(ulong)PlayerFlags.HolyLight;
        Assert.False(Visibility.CanSeeObject(viewer, gate));
    }

    [Fact]
    public void CanSeeObject_ALitTorchShowsInADarkRoom()
    {
        (MudWorld world, Character viewer) = ObjectWorld(RoomFlags.Dark);
        GameObject torch = Place(world, viewer.InRoom!, Item(vnum: 4002, ItemTypes.Light, value: [0, 0, 1, 0, 0]));
        GameObject glowing = Place(world, viewer.InRoom!, Item(vnum: 4003, extra: ExtraFlags.Glow));

        Assert.True(Visibility.CanSeeObject(viewer, torch));
        Assert.True(Visibility.CanSeeObject(viewer, glowing));
    }

    [Fact]
    public void CanSeeObject_ABurnedOutTorchIsHiddenByTheDark()
    {
        (MudWorld world, Character viewer) = ObjectWorld(RoomFlags.Dark);
        GameObject torch = Place(world, viewer.InRoom!, Item(vnum: 4004, ItemTypes.Light, value: [0, 0, 0, 0, 0]));

        Assert.False(Visibility.CanSeeObject(viewer, torch));
    }

    [Fact]
    public void CanSeeObject_BlindnessSparesAPotion()
    {
        (MudWorld world, Character viewer) = ObjectWorld();
        viewer.AffectedBy |= AffectedBy.Blind;

        GameObject potion = Place(world, viewer.InRoom!, Item(vnum: 4005, ItemTypes.Potion));
        GameObject scroll = Place(world, viewer.InRoom!, Item(vnum: 4006, ItemTypes.Scroll));
        GameObject glowing = Place(world, viewer.InRoom!, Item(vnum: 4007, extra: ExtraFlags.Glow));

        Assert.True(Visibility.CanSeeObject(viewer, potion));
        Assert.False(Visibility.CanSeeObject(viewer, scroll));
        Assert.False(Visibility.CanSeeObject(viewer, glowing));
    }

    [Fact]
    public void CanSeeObject_InfravisionSeesThroughTheDark()
    {
        (MudWorld world, Character viewer) = ObjectWorld(RoomFlags.Dark);
        GameObject scroll = Place(world, viewer.InRoom!, Item(vnum: 4008, ItemTypes.Scroll));

        Assert.False(Visibility.CanSeeObject(viewer, scroll));

        viewer.AffectedBy |= AffectedBy.Infrared;
        Assert.True(Visibility.CanSeeObject(viewer, scroll));
    }

    [Fact]
    public void CanSeeObject_ADarkFlagHidesAnObjectFromAPlainEye()
    {
        (MudWorld world, Character viewer) = ObjectWorld();
        GameObject scroll = Place(world, viewer.InRoom!, Item(vnum: 4009, extra: ExtraFlags.Dark));

        Assert.False(Visibility.CanSeeObject(viewer, scroll));

        viewer.AffectedBy |= AffectedBy.DetectHidden;
        Assert.True(Visibility.CanSeeObject(viewer, scroll));
    }

    [Fact]
    public void CanSeeObject_AVisDeathObjectIsNeverVisible()
    {
        (MudWorld world, Character viewer) = ObjectWorld();
        GameObject corpse = Place(world, viewer.InRoom!, Item(vnum: 4010, extra: ExtraFlags.VisDeath));

        Assert.False(Visibility.CanSeeObject(viewer, corpse));
    }

    [Fact]
    public void RoomIsDark_TakesTheOpenSkyFromTheWeather()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3101, "A Field", "Grass.\n\r", Sectors.Field),
            CommandFixtures.CreateRoomData(3102, "A Hall", "Stone.\n\r", Sectors.Inside));

        Room field = world.GetRoom(3101)!;
        Room hall = world.GetRoom(3102)!;

        Assert.False(Visibility.RoomIsDark(field, world));

        world.Sunlight = Sunlight.Dark;

        Assert.True(Visibility.RoomIsDark(field, world));
        Assert.False(Visibility.RoomIsDark(field, null));
        Assert.False(Visibility.RoomIsDark(hall, world));
    }

    /// <summary>A lit indoor room with a level sixty observer and a sneaking target.</summary>
    private static (Character Viewer, Character Sneaker) Pair()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        Character viewer = CommandFixtures.CreatePlayer(world, "Viewer", room, level: 60);
        Character sneaker = CommandFixtures.CreatePlayer(world, "Sneaker", room, level: 60);

        sneaker.AffectedBy |= AffectedBy.Sneak;

        return (viewer, sneaker);
    }

    /// <summary>One room, optionally owned or held by a clan, with a walker standing in it.</summary>
    private static (MudWorld World, Character Walker) ClanWorld(int roomClan, string owner = "")
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001) with { Clan = roomClan, Owner = owner });

        Room room = world.GetRoom(3001)!;

        return (world, CommandFixtures.CreatePlayer(world, "Walker", room));
    }

    /// <summary>A one room world, so an object can be tested where a character stands.</summary>
    private static (MudWorld World, Character Viewer) ObjectWorld(RoomFlags flags = RoomFlags.None)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001, flags: flags));
        Room room = world.GetRoom(3001)!;

        return (world, CommandFixtures.CreatePlayer(world, "Viewer", room));
    }

    private static ObjectData Item(
        int vnum,
        int itemType = ItemTypes.Treasure,
        ExtraFlags extra = ExtraFlags.None,
        int[]? value = null) =>
        new()
        {
            Vnum = vnum,
            Name = "thing",
            ShortDescription = "a thing",
            Description = "It is a thing.\n\r",
            ItemType = itemType,
            ExtraFlags = extra,
            Level = 1,
            Value = value ?? new int[ObjectData.ValueCount],
        };

    private static GameObject Place(MudWorld world, Room room, ObjectData prototype)
    {
        world.AddObjectPrototype(prototype);

        GameObject item = new(prototype);

        world.AddGameObject(item);
        item.MoveToRoom(room);

        return item;
    }
}
