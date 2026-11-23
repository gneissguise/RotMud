using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers <c>mock</c>: the verb's refusals and the report it writes, which has to be the number
/// the real swing would have produced.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MockCommandTests
{
    [Fact]
    public void Mock_WithNoArgument_SaysMockWhom()
    {
        Fixture f = Setup();

        Assert.Contains("Mock hit whom?", f.Run("mock"), StringComparison.Ordinal);
    }

    [Fact]
    public void Mock_WithAStranger_SaysTheyAreNotHere()
    {
        Fixture f = Setup();

        Assert.Contains("They aren't here.", f.Run("mock nobody"), StringComparison.Ordinal);
    }

    [Fact]
    public void Mock_OnAMobile_SaysTheVerbIsForPlayers()
    {
        Fixture f = Setup();
        CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        Assert.Contains(
            "{RYou can only use this on a player.{x",
            f.Run("mock guard"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Mock_InASafeRoom_Refuses()
    {
        Fixture f = Setup();
        f.Here.Flags |= RoomFlags.Safe;

        Assert.Contains("Not in this room.", f.Run("mock victim"), StringComparison.Ordinal);
    }

    [Fact]
    public void Mock_OnABusyPlayer_Refuses()
    {
        Fixture f = Setup();
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        f.Victim.StartFighting(guard);

        Assert.Contains(
            "{gThis player is busy at the moment.{x",
            f.Run("mock victim"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Mock_WhileFighting_Refuses()
    {
        Fixture f = Setup();
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        f.Actor.StartFighting(guard);

        Assert.Contains(
            "{gYou've already got your hands full!{x",
            f.Run("mock victim"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Mock_ThatLands_ReportsWithoutTouchingAnybody()
    {
        Fixture f = Setup();

        // Nineteen is the one five bit roll that always hits, whatever thac0 and armour say.
        string output = f.Run("mock victim", new ScriptedRandom(19));

        Assert.Contains("would have done {R", output, StringComparison.Ordinal);
        Assert.DoesNotContain("would have done {R0 hp", output, StringComparison.Ordinal);

        // A mock is a measurement: no hit points lost, no fight started, nobody moved.
        Assert.Equal(100, f.Victim.Vitals.Hit);
        Assert.Null(f.Victim.Fighting);
        Assert.Null(f.Actor.Fighting);
        Assert.Equal(Positions.Standing, f.Victim.Position);
    }

    [Fact]
    public void Mock_ThatMisses_ReportsNothing()
    {
        Fixture f = Setup();

        string output = f.Run("mock victim", new ScriptedRandom(0));

        Assert.Contains("would have done {R0 hp", output, StringComparison.Ordinal);
        Assert.Equal(100, f.Victim.Vitals.Hit);
    }

    [Fact]
    public void Mock_OnYourself_UsesTheSelfForm()
    {
        Fixture f = Setup();

        string output = f.Run("mock actor", new ScriptedRandom(19));

        Assert.Contains("damage to {yyourself{g.{x", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Mock_ByAnImmortal_MayMeasureAMobile()
    {
        Fixture f = Setup();
        CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        f.Actor.Level = Levels.MaxLevel;

        Assert.Contains("would have done {R", f.Run("mock guard", new ScriptedRandom(19)), StringComparison.Ordinal);
    }

    [Fact]
    public void Mock_ReportsTheNumberTheRealSwingWouldTake()
    {
        // Two identical worlds and one seed. The mock must name the figure the real pipeline
        // subtracts, which is the whole contract of the verb. Both attackers are immortal so a
        // mobile is a legal target for the real swing and for the mock alike.
        Fixture mocked = Setup();
        Fixture real = Setup();

        mocked.Actor.Level = Levels.Immortal;
        real.Actor.Level = Levels.Immortal;

        Character mockedTarget = CommandFixtures.CreateMobile(mocked.World, "guard", "the guard", mocked.Here);
        Character realTarget = CommandFixtures.CreateMobile(real.World, "guard", "the guard", real.Here);

        mockedTarget.Vitals.MaxHit = 100;
        mockedTarget.Vitals.Hit = 100;
        realTarget.Vitals.MaxHit = 100;
        realTarget.Vitals.Hit = 100;

        string report = mocked.Run("mock guard", new ScriptedRandom(19));

        Fight fight = new(real.World, real.Sink, new ScriptedRandom(19));

        fight.OneHit(real.Actor, realTarget, AttackTable.TypeUndefined, secondary: false);

        int taken = 100 - realTarget.Vitals.Hit;

        Assert.True(taken > 0, "The scripted swing was expected to land.");
        Assert.Contains(
            string.Concat("would have done {R", taken.ToString(), " hp"),
            report,
            StringComparison.Ordinal);
    }

    /// <summary>A world with two players in one room, each at full vitals.</summary>
    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3401));
        Room here = world.GetRoom(3401)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here, level: 30);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", here, level: 30);

        foreach (Character character in new[] { actor, victim })
        {
            character.Vitals.MaxHit = 100;
            character.Vitals.Hit = 100;
            character.Vitals.MaxMove = 100;
            character.Vitals.Move = 100;
        }

        return new Fixture(world, here, actor, victim);
    }

    private sealed class Fixture(MudWorld world, Room here, Character actor, Character victim)
    {
        public MudWorld World { get; } = world;

        public Room Here { get; } = here;

        public Character Actor { get; } = actor;

        public Character Victim { get; } = victim;

        public RecordingSink Sink { get; } = new();

        public string Run(string line) => Run(line, new ScriptedRandom(0));

        public string Run(string line, Random random)
        {
            CommandContext context = new(Actor, World, Sink, random);
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }

    /// <summary>Answers each draw from a script, then zero, so a swing can be pinned.</summary>
    private sealed class ScriptedRandom(params int[] values) : Random
    {
        private readonly Queue<int> _values = new(values);

        public override int Next(int maxValue) =>
            _values.Count > 0 ? _values.Dequeue() % maxValue : 0;

        public override int Next(int minValue, int maxValue) =>
            _values.Count > 0 ? minValue + (_values.Dequeue() % (maxValue - minValue)) : minValue;
    }
}
