using RotMud.Commands.Interp;
using RotMud.Commands.Socials;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SocialCheckTests
{
    private static SocialData Smile() => new()
    {
        Name = "smile",
        CharNoArg = "You smile happily.",
        OthersNoArg = "$n smiles happily.",
        CharFound = "You smile at $N.",
        OthersFound = "$n smiles at $N.",
        VictFound = "$n smiles at you.",
        CharAuto = "You smile at yourself.",
        OthersAuto = "$n smiles at $ns self.",
    };

    private static SocialData Snore() => new()
    {
        Name = "snore",
        CharNoArg = "Zzzzz....",
        OthersNoArg = "$n snores loudly.",
    };

    [Fact]
    public void AMobileMirrorsTheSocialNineTimesInSixteen()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        Character healer = CommandFixtures.CreateMobile(world, "healer", "the healer", room);

        bool handled = SocialCheck.Check(
            new CommandContext(actor, world, sink, new ScriptedRandom(0)),
            "smile",
            "healer");

        Assert.True(handled);

        // The answer is played as the mobile, so the speaker reads it back as if aimed at them.
        Assert.Contains("smiles at you.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void AMobileSlapsTheSpeakerFourTimesInSixteen()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        CommandFixtures.CreateMobile(world, "healer", "the healer", room);

        SocialCheck.Check(
            new CommandContext(actor, world, sink, new ScriptedRandom(9)),
            "smile",
            "healer");

        Assert.Contains("slaps you.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void AMobileIgnoresTheSocialThreeTimesInSixteen()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        CommandFixtures.CreateMobile(world, "healer", "the healer", room);

        SocialCheck.Check(
            new CommandContext(actor, world, sink, new ScriptedRandom(13)),
            "smile",
            "healer");

        Assert.Contains("You smile at the healer.", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.DoesNotContain("slaps", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.DoesNotContain("smiles at you.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void ACharmedOrSleepingMobileNeverAnswers()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        Character healer = CommandFixtures.CreateMobile(world, "healer", "the healer", room);

        healer.AffectedBy |= AffectedBy.Charm;

        SocialCheck.Check(
            new CommandContext(actor, world, sink, new ScriptedRandom(0)),
            "smile",
            "healer");

        healer.AffectedBy = AffectedBy.None;
        healer.Position = Positions.Sleeping;

        SocialCheck.Check(
            new CommandContext(actor, world, sink, new ScriptedRandom(0)),
            "smile",
            "healer");

        Assert.DoesNotContain("smiles at you.", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.DoesNotContain("slaps", sink.TextFor(actor), StringComparison.Ordinal);
    }

    private static (MudWorld World, Room Room, Character Actor, RecordingSink Sink) Setup(params SocialData[] socials)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        foreach (SocialData social in socials)
        {
            world.AddSocial(social);
        }

        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);

        return (world, room, actor, new RecordingSink());
    }

    [Fact]
    public void CheckRunsTheNoArgumentForm()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "smile", "");

        Assert.True(handled);
        Assert.Equal("You smile happily.\n\r", sink.TextFor(actor));
        Assert.Equal("Tester smiles happily.\n\r", sink.TextFor(bystander));
    }

    [Fact]
    public void CheckRunsTheVictimForm()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        Character victim = CommandFixtures.CreatePlayer(world, "Healer", room);
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "smile", "healer");

        Assert.True(handled);
        Assert.Equal("You smile at Healer.\n\r", sink.TextFor(actor));
        Assert.Equal("Tester smiles at Healer.\n\r", sink.TextFor(bystander));
        Assert.Equal("Tester smiles at you.\n\r", sink.TextFor(victim));
    }

    [Fact]
    public void CheckRunsTheSelfForm()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "smile", "self");

        Assert.True(handled);
        Assert.Equal("You smile at yourself.\n\r", sink.TextFor(actor));
        Assert.Equal("Tester smiles at Testers self.\n\r", sink.TextFor(bystander));
    }

    [Fact]
    public void CheckReportsAMissingVictim()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "smile", "nobody");

        Assert.True(handled);
        Assert.Equal("They aren't here.\n", sink.TextFor(actor));
    }

    [Fact]
    public void CheckRefusesWhenTheCharacterIsAntiSocial()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        actor.Comm |= CommFlags.NoEmote;

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "smile", "");

        Assert.True(handled);
        Assert.Equal("You are anti-social!\n", sink.TextFor(actor));
    }

    [Theory]
    [InlineData(Positions.Dead, "Lie still; you are DEAD.")]
    [InlineData(Positions.Mortal, "You are hurt far too bad for that.")]
    [InlineData(Positions.Incap, "You are hurt far too bad for that.")]
    [InlineData(Positions.Stunned, "You are too stunned to do that.")]
    [InlineData(Positions.Sleeping, "In your dreams, or what?")]
    public void CheckRefusesBelowTheRequiredPosition(int position, string expected)
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());
        actor.Position = position;

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "smile", "");

        Assert.True(handled);
        Assert.Equal(expected + "\n", sink.TextFor(actor));
    }

    [Fact]
    public void CheckAllowsSnoreWhileSleeping()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Snore());
        actor.Position = Positions.Sleeping;

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "snore", "");

        Assert.True(handled);
        Assert.Equal("Zzzzz....\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void CheckMatchesByPrefix()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(Smile());

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "smi", "");

        Assert.True(handled);
        Assert.Equal("You smile happily.\n\r", sink.TextFor(actor));
    }

    [Fact]
    public void CheckReturnsFalseForAnUnknownWord()
    {
        (MudWorld world, _, Character actor, RecordingSink sink) = Setup(Smile());

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "wibble", "");

        Assert.False(handled);
        Assert.Empty(sink.Writes);
    }

    [Fact]
    public void CheckSuppressesAnEmptyMessage()
    {
        (MudWorld world, Room room, Character actor, RecordingSink sink) = Setup(
            new SocialData { Name = "wave", OthersFound = "$n waves at $N." });
        Character victim = CommandFixtures.CreatePlayer(world, "Healer", room);
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        bool handled = SocialCheck.Check(new CommandContext(actor, world, sink), "wave", "healer");

        Assert.True(handled);
        Assert.Equal("", sink.TextFor(actor));
        Assert.Equal("", sink.TextFor(victim));
        Assert.Equal("Tester waves at Healer.\n\r", sink.TextFor(bystander));
    }

    [Fact]
    public void InterpreterPlaysASocialWhenTheCommandTableMisses()
    {
        (MudWorld world, Room room, Character actor, _) = Setup(Smile());
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room);

        string line = CommandFixtures.Run(world, actor, "smile");

        Assert.Contains("You smile happily.", line, StringComparison.Ordinal);
        Assert.NotNull(bystander);
    }

    [Fact]
    public void InterpreterAnswersHuhForAWordThatIsNeitherCommandNorSocial()
    {
        (MudWorld world, _, Character actor, _) = Setup(Smile());

        string line = CommandFixtures.Run(world, actor, "wibble");

        Assert.Equal("Huh?", line.TrimEnd('\r', '\n'));
    }
}
