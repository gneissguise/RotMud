using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ActTests
{
    private static (MudWorld World, Room Room, Character Actor, RecordingSink Sink) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        RecordingSink sink = new();

        return (world, room, actor, sink);
    }

    [Fact]
    public void WriteSkipsTheActorForRoomMessages()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        Act.Write(new CommandContext(actor, world, sink), "$n has arrived.", ActTarget.ToRoom);

        Assert.Equal("", sink.TextFor(actor));
        Assert.Contains("Tester has arrived.", sink.TextFor(bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void WriteUppercasesTheFirstLetterOfAnObjectMessage()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();
        GameObject sword = new(new ObjectData
        {
            Vnum = 3100,
            Name = "sword",
            ShortDescription = "an elven longsword",
            Description = "",
        });

        Act.Write(new CommandContext(actor, world, sink), "$p feels a little clumsy in your hands.", ActTarget.ToChar, null, sword);

        Assert.Equal("An elven longsword feels a little clumsy in your hands.\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void WriteLeavesALeadingColourTokenAlone()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();

        Act.Write(new CommandContext(actor, world, sink), "{xa small stone sits here.", ActTarget.ToChar);

        Assert.Equal("{xa small stone sits here.\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void WriteUppercasesAOneCharacterMessage()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();

        Act.Write(new CommandContext(actor, world, sink), "a", ActTarget.ToChar);

        Assert.Equal("A\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void WriteExpandsTheObjectTokens()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);
        GameObject sword = new(new ObjectData
        {
            Vnum = 3100,
            Name = "sword",
            ShortDescription = "a long sword",
            Description = "",
        });

        Act.Write(
            new CommandContext(actor, world, sink),
            "$n puts $p into $P.",
            ActTarget.ToRoom,
            null,
            sword,
            sword);

        Assert.Contains("Tester puts a long sword into a long sword.", sink.TextFor(bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void WriteHidesAnInvisibleObjectFromEveryoneButTheActor()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);
        GameObject stone = new(new ObjectData
        {
            Vnum = 3101,
            Name = "stone",
            ShortDescription = "a glowing stone",
            Description = "",
            ExtraFlags = ExtraFlags.Invis,
        });

        Act.Write(new CommandContext(actor, world, sink), "$n holds $p.", ActTarget.ToRoom, null, stone);
        Act.Write(new CommandContext(actor, world, sink), "You hold $p.", ActTarget.ToChar, null, stone);

        Assert.Contains("holds something.", sink.TextFor(bystander), StringComparison.Ordinal);
        Assert.Contains("You hold a glowing stone.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void WriteUsesTheMobileShortDescription()
    {
        (MudWorld world, Room room, _, RecordingSink sink) = Setup();
        Character guard = CommandFixtures.CreateMobile(world, "guard city", "the city guard", room);
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        Act.Write(new CommandContext(guard, world, sink), "$n has arrived.", ActTarget.ToRoom);

        Assert.Contains("The city guard has arrived.", sink.TextFor(bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void WriteSkipsACharacterWhoCannotSeeTheActor()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);
        actor.ShieldedBy |= ShieldFlags.Invisible;

        Act.Write(new CommandContext(actor, world, sink), "$n has arrived.", ActTarget.ToRoom);

        Assert.Equal("", sink.TextFor(bystander));
    }

    [Fact]
    public void WriteSkipsAnOccupantBelowResting()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character sleeper = CommandFixtures.CreatePlayer(world, "Sleeper", room);
        sleeper.Position = Positions.Sleeping;

        Act.Write(new CommandContext(actor, world, sink), "$n has arrived.", ActTarget.ToRoom);

        Assert.Equal("", sink.TextFor(sleeper));
    }

    [Fact]
    public void WriteDoesNothingWithoutARoom()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();
        actor.LeaveRoom();

        Act.Write(new CommandContext(actor, world, sink), "$n has arrived.", ActTarget.ToRoom);

        Assert.Empty(sink.Writes);
    }

    [Fact]
    public void WriteEndsEveryMessageWithACarriageReturnLineFeed()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        Act.Write(new CommandContext(actor, world, sink), "$n has arrived.", ActTarget.ToRoom);

        Assert.Equal("Tester has arrived.\n\r", sink.TextFor(bystander));
    }

    [Fact]
    public void WriteDeliversToCharOnlyToTheActor()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);
        actor.Sex = 1;

        Act.Write(new CommandContext(actor, world, sink), "You feel $s warmth.", ActTarget.ToChar);

        Assert.Equal("You feel his warmth.\n\r", sink.TextFor(actor));
        Assert.Equal("", sink.TextFor(bystander));
    }

    [Fact]
    public void WriteDeliversToVictimOnlyToTheVictim()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character victim = CommandFixtures.CreatePlayer(world, "Healer", room);

        Act.Write(new CommandContext(actor, world, sink), "$n greets you.", ActTarget.ToVictim, victim);

        Assert.Equal("", sink.TextFor(actor));
        Assert.Equal("Tester greets you.\n\r", sink.TextFor(victim));
    }

    [Fact]
    public void WriteSkipsTheVictimForNotVictimMessages()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        Character victim = CommandFixtures.CreatePlayer(world, "Healer", room);
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        Act.Write(new CommandContext(actor, world, sink), "$n greets $N.", ActTarget.ToNotVictim, victim);

        Assert.Equal("", sink.TextFor(actor));
        Assert.Equal("", sink.TextFor(victim));
        Assert.Equal("Tester greets Healer.\n\r", sink.TextFor(bystander));
    }

    [Fact]
    public void WriteUsesTheVictimPronounsForCapitalTokens()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup();
        actor.Sex = 1;
        Character victim = CommandFixtures.CreatePlayer(world, "Healer", room);
        victim.Sex = 2;

        Act.Write(new CommandContext(actor, world, sink), "$n pats $N on $S head.", ActTarget.ToRoom, victim);

        Assert.Contains("Tester pats Healer on her head.", sink.TextFor(victim), StringComparison.Ordinal);
    }

    [Fact]
    public void WriteFallsBackToItForNeutralSex()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();
        actor.Sex = 0;

        Act.Write(new CommandContext(actor, world, sink), "$e shrugs $s shoulders.", ActTarget.ToChar);

        Assert.Equal("It shrugs its shoulders.\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void WriteExpandsADoubleDollar()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();

        Act.Write(new CommandContext(actor, world, sink), "It costs 10$$.", ActTarget.ToChar);

        Assert.Equal("It costs 10$.\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void WriteKeepsATrailingDollarLiteral()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();

        Act.Write(new CommandContext(actor, world, sink), "The price is $", ActTarget.ToChar);

        Assert.Equal("The price is $\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void WriteReportsAnUnknownTokenLikeTheCSource()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();

        Act.Write(new CommandContext(actor, world, sink), "Hello $z there.", ActTarget.ToChar);

        Assert.Equal("Hello  <@@@>  there.\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void WriteSuppressesAnEmptyFormat()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup();

        Act.Write(new CommandContext(actor, world, sink), "", ActTarget.ToChar);

        Assert.Empty(sink.Writes);
    }
}
