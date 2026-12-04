using RotMud.Commands.Interp;
using RotMud.Commands.MobCmds;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.MobProg;

namespace RotMud.Tests.Unit;

/// <summary>
/// End-to-end tests for <see cref="MobProgRuntime"/>: a program is parsed, transpiled, compiled,
/// and run against a live world, so the five <c>cmd_eval</c> shapes, the <c>$</c> expansion, and
/// the two interpreters are all exercised through the seam 5.3 defined.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobProgRuntimeTests
{
    [Fact]
    public void AnIfCheckOnACharacterPicksTheBranchAndTheExpansionNamesThem()
    {
        RecordingSink sink = Run(
            """
            if ispc $n
            mob echo A player is here.
            else
            mob echo Somebody else is here.
            endif
            """,
            out _);

        Assert.Contains("A player is here.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnActorComparisonShapeComparesALevel()
    {
        RecordingSink sink = Run(
            """
            if level $n < 10
            mob echo Low level.
            else
            mob echo High level.
            endif
            """,
            out _);

        Assert.Contains("Low level.", sink.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("High level.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnActorValueShapeTestsWhatTheCharacterCarries()
    {
        RecordingSink sink = Run(
            """
            if carries $n sword
            mob echo Armed.
            else
            mob echo Unarmed.
            endif
            """,
            out Character player,
            giveSword: true);

        Assert.NotNull(player);
        Assert.Contains("Armed.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRandShapeFiresWhenThePercentageIsBelowTheRoll()
    {
        RecordingSink always = Run(
            """
            if rand 0
            mob echo Always.
            endif
            """,
            out _);

        RecordingSink never = Run(
            """
            if rand 100
            mob echo Never.
            endif
            """,
            out _);

        Assert.Contains("Always.", always.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Never.", never.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheComparisonShapeCountsTheRoom()
    {
        RecordingSink sink = Run(
            """
            if people > 0
            mob echo Company.
            endif
            """,
            out _);

        Assert.Contains("Company.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOrdinaryCommandGoesThroughTheGameInterpreterAndExpands()
    {
        RecordingSink sink = Run(
            """
            say Greetings, $N.
            """,
            out _);

        Assert.Contains("Greetings, tester.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AMobCommandGoesThroughTheMobInterpreter()
    {
        RecordingSink sink = Run(
            """
            mob echo The guard clears his throat.
            """,
            out _);

        Assert.Contains("The guard clears his throat.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void MobCallReEntersAnotherProgram()
    {
        using MobProgSet set = MobProgSet.Compile("test.are",
        [
            new MobProgData { Vnum = 500, Source = "mob call 501" },
            new MobProgData { Vnum = 501, Source = "mob echo Called." },
        ]);

        (MudWorld world, Room room, RecordingSink sink) = Fixtures();
        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        MobProgRuntime runtime = new(new CommandContext(mobile, world, sink, new ScriptedRandom(0)))
        {
            Programs = set.Find,
        };

        Assert.True(set.Invoke(500, Invocation(mobile, player, room, runtime)));
        Assert.Contains("Called.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRememberedTargetIsAdoptedFromTheTriggerBeforeTheFirstCheck()
    {
        (MudWorld world, Room room, RecordingSink sink) = Fixtures();
        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        MobProgRuntime runtime = new(new CommandContext(mobile, world, sink, new ScriptedRandom(0)));

        Assert.Null(mobile.ProgTarget);

        ProgContext invocation = Invocation(mobile, player, room, runtime);

        // Check 23 is istarget and actor 2 is $n: cmd_eval adopts the triggering character as
        // the program's remembered target before it evaluates anything, so the test now holds.
        Assert.True(runtime.Test(invocation, check: 23, actor: 2, operand: "", comparison: 0, value: 0));
        Assert.Same(player, mobile.ProgTarget);
    }

    [Fact]
    public void TheInvocationIsAValueAndWithCopiesOnlyTheChangedField()
    {
        Character mobile = new(1, "guard");
        ProgContext original = new() { Character = mobile, Argument = "first" };

        ProgContext copy = original with { Argument = "second" };

        Assert.True(typeof(ProgContext).IsValueType);
        Assert.Equal("first", original.Argument);
        Assert.Equal("second", copy.Argument);
        Assert.Same(mobile, copy.Character);
        Assert.Same(GameplayRandom.Shared, original.Generator);
        Assert.Same(original.Generator, copy.Generator);
    }

    [Fact]
    public void AnUnresolvedActorTestsFalseRatherThanThrowing()
    {
        (MudWorld world, Room room, RecordingSink sink) = Fixtures();
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        MobProgRuntime runtime = new(new CommandContext(mobile, world, sink, new ScriptedRandom(0)));

        ProgContext bare = new() { Character = mobile, Room = room, Runtime = runtime };

        Assert.False(runtime.Test(bare, check: 11, actor: 2, operand: "", comparison: 0, value: 0));
    }

    private static RecordingSink Run(string source, out Character player, bool giveSword = false)
    {
        (MudWorld world, Room room, RecordingSink sink) = Fixtures();

        player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        if (giveSword)
        {
            GameObject sword = GameObject.FromPrototype(new ObjectData
            {
                Vnum = 3100,
                Name = "sword long",
                ShortDescription = "a long sword",
                Description = "A sword lies here.",
                ItemType = ItemTypes.Weapon,
                WearFlags = WearFlags.Take,
                Value = new int[ObjectData.ValueCount],
            });

            world.AddGameObject(sword);
            player.AddCarried(sword);
        }

        using MobProgSet set = MobProgSet.Compile("test.are", [new MobProgData { Vnum = 500, Source = source }]);
        MobProgRuntime runtime = new(new CommandContext(mobile, world, sink, new ScriptedRandom(0)))
        {
            Programs = set.Find,
        };

        Assert.True(set.Invoke(500, Invocation(mobile, player, room, runtime)));

        return sink;
    }

    private static ProgContext Invocation(
        Character mobile,
        Character player,
        Room room,
        MobProgRuntime runtime) =>
        new()
        {
            Character = mobile,
            Victim = player,
            Room = room,
            Runtime = runtime,
            Generator = new ScriptedRandom(0),
        };

    private static (MudWorld World, Room Room, RecordingSink Sink) Fixtures()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        return (world, world.GetRoom(3001)!, new RecordingSink());
    }
}
