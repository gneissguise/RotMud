using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Progression;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit;

/// <summary>
/// The <c>wiznet</c> lines the engine raises for itself: the area reset, the level gain, the two
/// clan penalties, the failed theft, the burnt offering, and the arrival, departure, lost link,
/// site, new-player, kill, and spam reports added with them.
/// </summary>
/// <remarks>
/// Each case pins the same two things: the line says what the source says, and it reaches only the
/// readers who asked for that class of news, at the trust floor the source passes.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class WiznetLineTests
{
    [Fact]
    public void AreaReset_AnnouncesEachResetOnTheResetsChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Resets);
        Character other = Wire(world, room, "Other", WiznetFlags.None);
        RecordingSink sink = new();

        new AreaResetHandler(world, sink, NullLogger<AreaResetHandler>.Instance, new ScriptedRandom(0))
            .Execute();

        Assert.Contains("Test has just been reset.", sink.TextFor(watcher), StringComparison.Ordinal);
        Assert.DoesNotContain("has just been reset.", sink.TextFor(other), StringComparison.Ordinal);
    }

    [Fact]
    public void AreaReset_StaysQuietOnTheBootPassWhenNobodySubscribes()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character mortal = CommandFixtures.CreatePlayer(world, "Mortal", room, level: 10);

        mortal.Wiznet = WiznetFlags.On | WiznetFlags.Resets;

        RecordingSink sink = new();

        new AreaResetHandler(world, sink, NullLogger<AreaResetHandler>.Instance, new ScriptedRandom(0))
            .Execute();

        Assert.Equal("", sink.TextFor(mortal));
    }

    [Fact]
    public void LevelUp_AnnouncesTheLevelOnTheLevelsChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character hero = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Levels);
        Character other = Wire(world, room, "Other", WiznetFlags.None);
        RecordingSink sink = new();

        LevelUps.Announce(
            new CommandContext(hero, world, sink),
            hero,
            new ExperienceGrant([new LevelGain(18, 20, 12, 3)], hero.Experience));

        Assert.Contains("Tester has attained level 5!", sink.TextFor(watcher), StringComparison.Ordinal);
        Assert.DoesNotContain("has attained level", sink.TextFor(other), StringComparison.Ordinal);
    }

    [Fact]
    public void LevelUp_AnnouncesEveryLevelInABatch()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character hero = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Levels);
        RecordingSink sink = new();

        LevelUps.Announce(
            new CommandContext(hero, world, sink),
            hero,
            new ExperienceGrant(
                [new LevelGain(18, 20, 12, 3), new LevelGain(19, 21, 13, 4)],
                hero.Experience));

        string text = sink.TextFor(watcher);

        Assert.Contains("Tester has attained level 4!", text, StringComparison.Ordinal);
        Assert.Contains("Tester has attained level 5!", text, StringComparison.Ordinal);
        Assert.True(
            text.IndexOf("level 4!", StringComparison.Ordinal)
                < text.IndexOf("level 5!", StringComparison.Ordinal),
            "the batch is reported in the order it was gained");
    }

    [Fact]
    public void NoClan_ForbidsOnThePenaltiesChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character staff = CommandFixtures.CreatePlayer(world, "Staffer", room, level: Levels.MaxLevel);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 5);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Penalties);
        RecordingSink sink = new();

        staff.Wiznet = WiznetFlags.On;

        new Interpreter().Execute(
            new CommandContext(staff, world, sink, new ScriptedRandom(0)),
            "noclan victim");

        Assert.Contains(
            "Staffer forbids Victim to join pkill clans.",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.Equal(0, victim.Clan);
    }

    [Fact]
    public void NoClan_AllowsOnThePenaltiesChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character staff = CommandFixtures.CreatePlayer(world, "Staffer", room, level: Levels.MaxLevel);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 5);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Penalties);
        RecordingSink sink = new();

        victim.Act |= (ActFlags)PlayerFlags.NoClan;

        new Interpreter().Execute(
            new CommandContext(staff, world, sink, new ScriptedRandom(0)),
            "noclan victim");

        Assert.Contains(
            "Staffer allows Victim to join pkill clans.",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.Equal(0UL, (ulong)(victim.Act & (ActFlags)PlayerFlags.NoClan));
    }

    [Fact]
    public void NoClan_SkipsAReaderWhoHidThePenaltiesBehindSecure()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character staff = CommandFixtures.CreatePlayer(world, "Staffer", room, level: Levels.MaxLevel);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 5);
        Character quiet = CommandFixtures.CreatePlayer(world, "Quiet", room, level: Levels.Immortal);
        RecordingSink sink = new();

        quiet.Wiznet = WiznetFlags.On | WiznetFlags.Penalties | WiznetFlags.Secure;

        new Interpreter().Execute(
            new CommandContext(staff, world, sink, new ScriptedRandom(0)),
            "noclan victim");

        Assert.Equal("", sink.TextFor(quiet));
    }

    [Fact]
    public void FailedTheft_ReportsTheAttemptOnTheFlagsChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character thief = CommandFixtures.CreatePlayer(world, "Thief", room, level: 20);
        Character mark = CommandFixtures.CreatePlayer(world, "Victim", room, level: 20);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Flags);
        RecordingSink sink = new();

        // Two clans keep the attempt out of `is_safe`, and a mark seven levels above the thief is
        // outmatched, so the attempt fails whatever the roll does.
        thief.Clan = 1;
        mark.Clan = 2;
        mark.Level = 30;

        new Interpreter().Execute(
            new CommandContext(thief, world, sink, new ScriptedRandom(0)),
            "steal coins victim");

        string text = sink.TextFor(watcher);

        Assert.Contains("tried to steal from Victim.", text, StringComparison.Ordinal);
        Assert.Equal(0, mark.Currency.Silver);
    }

    [Fact]
    public void Sacrifice_SendsUpTheOfferingOnTheSaccingChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character ch = CommandFixtures.CreatePlayer(world, "Tester", room, level: 20);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Saccing);
        RecordingSink sink = new();

        GameObject rock = new(new ObjectData
        {
            Vnum = 3121,
            Name = "rock",
            ShortDescription = "a big rock",
            Description = "",
            WearFlags = WearFlags.Take,
            Level = 10,
            Cost = 100,
        });

        world.AddGameObject(rock);
        room.AddObject(rock);

        new Interpreter().Execute(
            new CommandContext(ch, world, sink, new ScriptedRandom(0)),
            "sacrifice rock");

        Assert.Contains(
            "Tester sends up a big rock as a burnt offering.",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Arrival_ReachesReadersWhoAskedForEitherChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character both = Wire(world, room, "Both", WiznetFlags.Logins | WiznetFlags.Sites);
        Character loginsOnly = Wire(world, room, "Logins", WiznetFlags.Logins);
        Character sitesOnly = Wire(world, room, "Sites", WiznetFlags.Sites);
        Character neither = Wire(world, room, "Neither", WiznetFlags.None);
        Character arriver = CommandFixtures.CreatePlayer(world, "Arriver", room, level: Levels.Immortal);
        RecordingSink sink = new();

        WiznetLines.EnteredWorld(world, sink, arriver);

        // IS_SET is an overlap test, so the two bits together admit a reader who asked for
        // either one.
        Assert.Contains("Arriver has entered the realm.", sink.TextFor(both), StringComparison.Ordinal);
        Assert.Contains("Arriver has entered the realm.", sink.TextFor(loginsOnly), StringComparison.Ordinal);
        Assert.Contains("Arriver has entered the realm.", sink.TextFor(sitesOnly), StringComparison.Ordinal);
        Assert.Equal("", sink.TextFor(neither));
        Assert.Equal("", sink.TextFor(arriver));
    }

    [Fact]
    public void Departure_ReachesTheLoginsChannelAndSkipsTheDepartingCharacter()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character quitter = CommandFixtures.CreatePlayer(world, "Quitter", room, level: Levels.Immortal);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Logins);
        Character other = Wire(world, room, "Other", WiznetFlags.None);
        RecordingSink sink = new();

        new Interpreter().Execute(
            new CommandContext(quitter, world, sink, new ScriptedRandom(0)),
            "quit");

        Assert.Contains(
            "Quitter rejoins the real world.",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.DoesNotContain("rejoins the real world", sink.TextFor(other), StringComparison.Ordinal);
        Assert.DoesNotContain("rejoins the real world", sink.TextFor(quitter), StringComparison.Ordinal);
        Assert.Contains(quitter, sink.ClosedSessions);
    }

    [Fact]
    public void LostLink_ReportsOnTheLinksChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character lost = CommandFixtures.CreatePlayer(world, "Lost", room, level: Levels.Immortal);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Links);
        Character other = Wire(world, room, "Other", WiznetFlags.Deaths);
        RecordingSink sink = new();

        WiznetLines.NetDeath(world, sink, lost);

        Assert.Contains(
            "Net death has claimed Lost.",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.Equal("", sink.TextFor(other));
    }

    [Fact]
    public void Connected_ReportsTheSiteOnTheSitesChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Sites);
        Character other = Wire(world, room, "Other", WiznetFlags.Logins);
        RecordingSink sink = new();

        WiznetLines.Connected(world, sink, "Tester", "10.0.0.7", trust: 1);

        Assert.Contains(
            "Tester@10.0.0.7 has connected.",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.Equal("", sink.TextFor(other));
    }

    [Fact]
    public void Connected_KeepsTheSiteLineAboveTheConnectingTrust()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Sites);
        RecordingSink sink = new();

        WiznetLines.Connected(world, sink, "Tester", "10.0.0.7", trust: Levels.MaxLevel);

        Assert.Equal("", sink.TextFor(watcher));
    }

    [Fact]
    public void NewCharacter_ReportsTheCreationNoticeAndTheSiteSeparately()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character newbies = Wire(world, room, "Newbies", WiznetFlags.Newbie);
        Character sites = Wire(world, room, "Sites", WiznetFlags.Sites);
        RecordingSink sink = new();

        WiznetLines.Newbie(world, sink, "Fresh");
        WiznetLines.NewPlayer(world, sink, "Fresh", "10.0.0.9", trust: 1);

        Assert.Contains(
            "Newbie alert!  Fresh sighted.",
            sink.TextFor(newbies),
            StringComparison.Ordinal);
        Assert.DoesNotContain("new player", sink.TextFor(newbies), StringComparison.Ordinal);
        Assert.Contains(
            "Fresh@10.0.0.9 new player.",
            sink.TextFor(sites),
            StringComparison.Ordinal);
        Assert.DoesNotContain("Newbie alert", sink.TextFor(sites), StringComparison.Ordinal);
    }

    [Fact]
    public void Kill_ReportsAMobileDeathOnTheMobileDeathsChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.MobDeaths);
        Character other = Wire(world, room, "Other", WiznetFlags.Deaths);
        Character killer = CommandFixtures.CreatePlayer(world, "Killer", room, level: 20);
        Character victim = CommandFixtures.CreateMobile(world, "goblin", "a goblin", room);
        RecordingSink sink = new();

        WiznetLines.Toasted(world, sink, victim, killer);

        Assert.Contains(
            "a goblin got toasted by Killer at The Test Room [room 3001]",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.Equal("", sink.TextFor(other));
    }

    [Fact]
    public void Kill_ReportsAPlayerDeathOnTheDeathsChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Deaths);
        Character other = Wire(world, room, "Other", WiznetFlags.MobDeaths);
        Character killer = CommandFixtures.CreateMobile(world, "troll", "a troll", room);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 20);
        RecordingSink sink = new();

        WiznetLines.Toasted(world, sink, victim, killer);

        Assert.Contains(
            "Victim got toasted by a troll at The Test Room [room 3001]",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.Equal("", sink.TextFor(other));
    }

    [Fact]
    public void RepeatedInput_ReportsTheComplaintAndTheLineOnTheSpamChannel()
    {
        (MudWorld world, Room room) = MakeWorld();
        Character spammer = CommandFixtures.CreatePlayer(world, "Spammer", room, level: 10);
        Character watcher = Wire(world, room, "Watcher", WiznetFlags.Spam);
        Character other = Wire(world, room, "Other", WiznetFlags.None);
        RecordingSink sink = new();

        WiznetLines.Spam(world, sink, spammer, "north");

        string text = sink.TextFor(watcher);

        Assert.Contains(
            "Spam spam spam Spammer spam spam spam spam spam!",
            text,
            StringComparison.Ordinal);
        Assert.Contains("north", text, StringComparison.Ordinal);
        Assert.Equal("", sink.TextFor(other));
        Assert.Single(sink.LoggedCommands);
        Assert.Equal(spammer, sink.LoggedCommands[0].Author);
    }

    private static (MudWorld World, Room Room) MakeWorld()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        return (world, world.GetRoom(3001)!);
    }

    /// <summary>Places an immortal who subscribed to one class of news.</summary>
    /// <param name="world">World to register the character in.</param>
    /// <param name="room">Room to stand in.</param>
    /// <param name="name">Character name.</param>
    /// <param name="flags">The one class of news they asked for.</param>
    /// <returns>The reader.</returns>
    private static Character Wire(MudWorld world, Room room, string name, WiznetFlags flags)
    {
        Character reader = CommandFixtures.CreatePlayer(world, name, room, level: Levels.Immortal);

        reader.Wiznet = WiznetFlags.On | flags;

        return reader;
    }
}
