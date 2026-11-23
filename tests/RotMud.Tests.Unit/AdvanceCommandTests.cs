using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AdvanceCommandTests
{
    private static (MudWorld World, Character Actor, Character Victim, RecordingSink Sink) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Builder", room, Levels.MaxLevel);
        Character victim = CommandFixtures.CreatePlayer(world, "Tester", room);

        victim.Race = RaceTable.Lookup("human")!.Index;
        victim.Class = 3;
        victim.Sex = 1;
        victim.PermStats = [13, 13, 13, 13, 13];
        victim.Title = CharacterCreation.TitleFor(victim);

        return (world, actor, victim, new RecordingSink());
    }

    [Fact]
    public void Execute_RaisingALevel_TakesItsRollsFromTheContextGenerator()
    {
        (MudWorld world, Character actor, Character victim, RecordingSink sink) = Setup();

        AdvanceCommand.Execute(new CommandContext(actor, world, sink, random: new Random(42)), "tester 5");

        (MudWorld otherWorld, Character otherActor, Character otherVictim, RecordingSink otherSink) = Setup();

        AdvanceCommand.Execute(new CommandContext(otherActor, otherWorld, otherSink, random: new Random(42)), "tester 5");

        // Five levels of hit, mana, and move rolls from the same seed land on the same numbers.
        Assert.Equal(victim.Vitals.MaxHit, otherVictim.Vitals.MaxHit);
        Assert.Equal(victim.Vitals.MaxMana, otherVictim.Vitals.MaxMana);
        Assert.Equal(victim.Vitals.MaxMove, otherVictim.Vitals.MaxMove);
    }

    [Fact]
    public void Execute_WithoutArguments_ShowsTheSyntaxLine()
    {
        (MudWorld world, Character actor, Character _, RecordingSink sink) = Setup();

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains("Syntax: advance <char> <level>.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_OnAMobile_RefusesWithNotOnNpcs()
    {
        (MudWorld world, Character actor, Character _, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "guard", "the guard", world.GetRoom(3001)!);

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "guard 5");

        Assert.Contains("Not on NPC's.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_OnAnUnknownName_ReportsThePlayerIsNotHere()
    {
        (MudWorld world, Character actor, Character _, RecordingSink sink) = Setup();

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "nobody 5");

        Assert.Contains("That player is not here.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_AboveTheTrustCeiling_Refuses()
    {
        (MudWorld world, Character actor, Character victim, RecordingSink sink) = Setup();
        actor.Level = 5;

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "tester 6");

        Assert.Contains("Limited to your trust level.", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Equal(1, victim.Level);
    }

    [Fact]
    public void Execute_RaisingALevel_SendsTheGainLineToTheVictim()
    {
        (MudWorld world, Character actor, Character victim, RecordingSink sink) = Setup();

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "tester 2");

        string text = sink.TextFor(victim);

        Assert.Contains("Raising a player's level!", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Contains("You've been advanced to level 2", text, StringComparison.Ordinal);
        Assert.Contains("Your gain is: ", text, StringComparison.Ordinal);
        Assert.Contains(" prac.", text, StringComparison.Ordinal);
        Assert.Equal(2, victim.Level);
    }

    [Fact]
    public void Execute_RaisingALevel_GrantsAPracticeAndATraining()
    {
        (MudWorld world, Character actor, Character victim, RecordingSink sink) = Setup();
        int practices = victim.Practice;
        int trains = victim.Train;

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "tester 2");

        Assert.True(victim.Practice > practices);
        Assert.Equal(trains + 1, victim.Train);
    }

    [Fact]
    public void Execute_RaisingALevel_SetsTheTitleExperienceAndSaves()
    {
        (MudWorld world, Character actor, Character victim, RecordingSink sink) = Setup();

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "tester 2");

        Assert.Equal(CharacterCreation.TitleFor(victim), victim.Title);
        Assert.Equal(Experience.Cost(victim) * 2, victim.Experience);
        Assert.Contains(victim, sink.SavedCharacters);
    }

    [Fact]
    public void Execute_LoweringALevel_ResetsVitalsAndKeepsPractices()
    {
        (MudWorld world, Character actor, Character victim, RecordingSink sink) = Setup();
        victim.Level = 5;
        victim.Practice = 7;
        victim.Vitals.MaxHit = 400;
        victim.Vitals.MaxMana = 300;
        victim.Vitals.MaxMove = 200;

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "tester 3");

        Assert.Contains("Lowering a player's level!", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Contains("You've been demoted to level 3", sink.TextFor(victim), StringComparison.Ordinal);
        Assert.Equal(3, victim.Level);

        // The re-raise loop grants a practice per level, so the total only goes up from
        // the seven the character had before the demotion.
        Assert.True(victim.Practice >= 7);
        Assert.True(victim.Vitals.MaxHit < 400);
    }

    [Fact]
    public void Execute_DemotingToLevelOne_ResetsTheTitleToTheFirstRank()
    {
        (MudWorld world, Character actor, Character victim, RecordingSink sink) = Setup();
        victim.Level = 4;
        victim.Title = CharacterCreation.TitleFor(victim);

        AdvanceCommand.Execute(new CommandContext(actor, world, sink), "tester 1");

        Assert.Equal(1, victim.Level);
        Assert.Equal(CharacterCreation.TitleFor(victim), victim.Title);
    }
}
