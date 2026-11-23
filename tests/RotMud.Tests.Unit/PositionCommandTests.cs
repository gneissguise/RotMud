using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The five position verbs: <c>stand</c>, <c>rest</c>, <c>sit</c>, <c>sleep</c>, and
/// <c>wake</c>.
/// </summary>
/// <remarks>
/// Position is the whole assertion in most of these: every verb's job is to move
/// <see cref="Character.Position"/> and say so. The furniture cases add the two pieces of state a
/// named piece carries, <see cref="Character.On"/> and the capacity in <c>value[0]</c>.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PositionCommandTests
{
    [Fact]
    public void Stand_FromSleeping_WakesUpAndLooksAround()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Sleeping;

        string text = CommandFixtures.Run(world, ch, "stand");

        Assert.Equal(Positions.Standing, ch.Position);
        Assert.Contains("You wake and stand up.", text, StringComparison.Ordinal);
        Assert.Contains("A plain room.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Stand_WhenAlreadyStanding_SaysSo()
    {
        (MudWorld world, Character ch) = World();

        string text = CommandFixtures.Run(world, ch, "stand");

        Assert.Equal(Positions.Standing, ch.Position);
        Assert.Contains("You are already standing.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Stand_WhileFighting_RefusesWhenAFurnitureIsNamed()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Fighting;

        Assert.Contains(
            "Maybe you should finish fighting first?",
            CommandFixtures.Run(world, ch, "stand fountain"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Stand_WhileFighting_SaysSoWhenNoFurnitureIsNamed()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Fighting;

        Assert.Contains(
            "You are already fighting!",
            CommandFixtures.Run(world, ch, "stand"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Stand_FromResting_ClearsTheFurniture()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Resting;
        ch.On = new GameObject(Furniture(3801, "bench", FurnitureFlags.RestOn, capacity: 4));

        Assert.Contains("You stand up.", CommandFixtures.Run(world, ch, "stand"));
        Assert.Equal(Positions.Standing, ch.Position);
        Assert.Null(ch.On);
    }

    [Fact]
    public void Stand_AtAFountain_UsesTheAtWording()
    {
        (MudWorld world, Character ch) = World();
        GameObject fountain = Place(world, ch, Furniture(3802, "fountain", FurnitureFlags.StandAt, 2));

        ch.Position = Positions.Sleeping;

        string text = CommandFixtures.Run(world, ch, "stand fountain");

        Assert.Equal(Positions.Standing, ch.Position);
        Assert.Contains("You wake and stand at a fountain.", text, StringComparison.Ordinal);
        Assert.Same(fountain, ch.On);
    }

    [Fact]
    public void Stand_OnSomethingThatIsNotFurniture_Refuses()
    {
        (MudWorld world, Character ch) = World();

        Place(world, ch, new ObjectData
        {
            Vnum = 3803,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            Value = [0, 1, 6, 0, 0],
        });

        Assert.Contains(
            "You can't seem to find a place to stand.",
            CommandFixtures.Run(world, ch, "stand sword"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Stand_WhenTheFurnitureIsAbsent_SaysItCannotSeeIt()
    {
        (MudWorld world, Character ch) = World();

        Assert.Contains(
            "You don't see that here.",
            CommandFixtures.Run(world, ch, "stand bench"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Rest_FromStanding_SitsDownAndRests()
    {
        (MudWorld world, Character ch) = World();

        Assert.Contains("You rest.", CommandFixtures.Run(world, ch, "rest"));
        Assert.Equal(Positions.Resting, ch.Position);
    }

    [Fact]
    public void Rest_WhileFighting_Refuses()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Fighting;

        Assert.Contains(
            "You are already fighting!",
            CommandFixtures.Run(world, ch, "rest"),
            StringComparison.Ordinal);
        Assert.Equal(Positions.Fighting, ch.Position);
    }

    [Fact]
    public void Rest_OnACushion_UsesTheOnWording()
    {
        (MudWorld world, Character ch) = World();

        Place(world, ch, Furniture(3804, "cushion", FurnitureFlags.RestOn, 1));

        Assert.Contains("You sit on a cushion and rest.", CommandFixtures.Run(world, ch, "rest cushion"));
        Assert.Equal(Positions.Resting, ch.Position);
    }

    [Fact]
    public void Sit_FromStanding_SitsDown()
    {
        (MudWorld world, Character ch) = World();

        Assert.Contains("You sit down.", CommandFixtures.Run(world, ch, "sit"));
        Assert.Equal(Positions.Sitting, ch.Position);
    }

    [Fact]
    public void Sit_OnAStool_RecordsTheFurniture()
    {
        (MudWorld world, Character ch) = World();
        GameObject stool = Place(world, ch, Furniture(3805, "stool", FurnitureFlags.SitOn, 1));

        string text = CommandFixtures.Run(world, ch, "sit stool");

        Assert.Equal(Positions.Sitting, ch.Position);
        Assert.Same(stool, ch.On);
        Assert.Contains("You sit on a stool.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Sit_OnAFullBench_Refuses()
    {
        (MudWorld world, Character ch) = World();
        GameObject bench = Place(world, ch, Furniture(3806, "bench", FurnitureFlags.SitOn, 1));
        Character other = CommandFixtures.CreatePlayer(world, "Sitter", ch.InRoom!);

        other.On = bench;

        Assert.Contains(
            "There's no more room on a bench.",
            CommandFixtures.Run(world, ch, "sit bench"),
            StringComparison.Ordinal);
        Assert.Equal(Positions.Standing, ch.Position);
    }

    [Fact]
    public void Sit_OnThePieceAlreadyOccupied_IgnoresItsCapacity()
    {
        (MudWorld world, Character ch) = World();
        GameObject bench = Place(world, ch, Furniture(3807, "bench", FurnitureFlags.SitOn, 1));

        ch.On = bench;

        CommandFixtures.Run(world, ch, "sit bench");

        Assert.Equal(Positions.Sitting, ch.Position);
    }

    [Fact]
    public void Sleep_FromStanding_GoesToSleep()
    {
        (MudWorld world, Character ch) = World();

        Assert.Contains("You go to sleep.", CommandFixtures.Run(world, ch, "sleep"));
        Assert.Equal(Positions.Sleeping, ch.Position);
    }

    [Fact]
    public void Sleep_WhenAlreadyAsleep_SaysSo()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Sleeping;

        Assert.Contains("You are already sleeping.", CommandFixtures.Run(world, ch, "sleep"));
    }

    [Fact]
    public void Sleep_InABed_UsesTheInWording()
    {
        (MudWorld world, Character ch) = World();

        Place(world, ch, Furniture(3808, "bed", FurnitureFlags.SleepIn, 1));

        Assert.Contains("You go to sleep in a bed.", CommandFixtures.Run(world, ch, "sleep bed"));
        Assert.Equal(Positions.Sleeping, ch.Position);
    }

    [Fact]
    public void Wake_WithNoArgument_StandsUp()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Sleeping;

        Assert.Contains("You wake and stand up.", CommandFixtures.Run(world, ch, "wake"));
        Assert.Equal(Positions.Standing, ch.Position);
    }

    [Fact]
    public void Wake_WhenAsleep_SaysItCannotSeeThem()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Sleeping;

        Assert.Contains(
            "You are asleep yourself!",
            CommandFixtures.Run(world, ch, "wake someone"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Wake_ASleepingCompanion_StandsThemUp()
    {
        Fixture fixture = Setup();
        Character sleeper = fixture.Other;

        sleeper.Position = Positions.Sleeping;

        fixture.Run("wake sleeper");

        Assert.Equal(Positions.Standing, sleeper.Position);
        Assert.Contains(" wakes you.", fixture.Sink.TextFor(sleeper), StringComparison.Ordinal);
    }

    [Fact]
    public void Wake_ACompanionWithoutTheSleepAffect_StillStands()
    {
        Fixture fixture = Setup();

        fixture.Other.Position = Positions.Sleeping;

        fixture.Run("wake sleeper");

        Assert.Equal(Positions.Standing, fixture.Other.Position);
    }

    [Fact]
    public void Wake_SomeoneAwake_SaysSo()
    {
        Fixture fixture = Setup();

        Assert.Contains(
            " is already awake.",
            fixture.Run("wake sleeper"),
            StringComparison.Ordinal);
        Assert.Equal(Positions.Standing, fixture.Other.Position);
    }

    [Fact]
    public void Wake_SomebodyAbsent_SaysTheyAreNotHere()
    {
        Fixture fixture = Setup();

        Assert.Contains(
            "They aren't here.",
            fixture.Run("wake nobody"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Stand_WhenHeldByTheSleepSpell_Refuses()
    {
        (MudWorld world, Character ch) = World();

        ch.Position = Positions.Sleeping;
        ch.AffectedBy |= AffectedBy.Sleep;

        Assert.Contains("You can't wake up!", CommandFixtures.Run(world, ch, "stand"));
        Assert.Equal(Positions.Sleeping, ch.Position);
    }

    private static (MudWorld World, Character Character) World()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character ch = CommandFixtures.CreatePlayer(world, "Sleeper", world.GetRoom(3001)!);

        return (world, ch);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", room);
        Character other = CommandFixtures.CreatePlayer(world, "Sleeper", room);

        return new Fixture(world, actor, other);
    }

    private static ObjectData Furniture(int vnum, string name, int bits, int capacity) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Furniture,
            WearFlags = WearFlags.Take,
            Value = [capacity, 0, bits, 0, 0],
        };

    private static GameObject Place(MudWorld world, Character ch, ObjectData prototype)
    {
        GameObject item = new(prototype);

        world.AddGameObject(item);
        ch.InRoom!.AddObject(item);

        return item;
    }

    private sealed class Fixture(MudWorld world, Character actor, Character other)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Character Other { get; } = other;

        public RecordingSink Sink { get; } = new();

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink);
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
