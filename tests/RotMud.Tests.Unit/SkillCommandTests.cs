using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SkillCommandTests
{
    private static (MudWorld World, Character Actor, RecordingSink Sink) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);

        actor.Race = RaceTable.Lookup("human")!.Index;
        actor.Class = 3; // warrior
        actor.Sex = 1;
        actor.PermStats = [13, 13, 13, 13, 13];
        actor.Practice = 5;
        actor.Train = 3;

        return (world, actor, new RecordingSink());
    }

    [Fact]
    public void SkillTable_ResolvesAKnownSkillAndItsLevel()
    {
        int sword = SkillTable.Lookup("sword");

        Assert.True(sword > 0);
        Assert.Equal("sword", SkillTable.NameOf(sword).ToString());
        Assert.True(SkillTable.LevelOf(sword, 3) < Levels.Hero);
        Assert.False(SkillTable.IsSpell(sword));
    }

    [Fact]
    public void SkillTable_FindsSpellsAndRejectsNonsense()
    {
        int armor = SkillTable.Lookup("armor");

        Assert.True(armor > 0);
        Assert.True(SkillTable.IsSpell(armor));
        Assert.Equal(2, SkillTable.LevelOf(armor, 1));
        Assert.Equal(-1, SkillTable.Lookup("not a skill"));
    }

    [Fact]
    public void GrantStartingSkills_GivesTheBasicGroupBaseGroupAndRecall()
    {
        (MudWorld _, Character actor, RecordingSink _) = Setup();

        SkillGrants.GrantStartingSkills(actor);

        Assert.True(actor.KnowsSkill(SkillTable.Lookup("recall")));
        Assert.Equal(SkillGrants.RecallLearned, actor.GetLearned(SkillTable.Lookup("recall")));
        Assert.True(actor.KnowsSkill(SkillTable.Lookup("sword")));
        Assert.True(actor.KnowsSkill(SkillTable.Lookup("scrolls")));
    }

    [Fact]
    public void Practice_WithoutArgument_ListsKnownSkillsAndTheSessionsLeft()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        SkillGrants.GrantStartingSkills(actor);

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("recall", text, StringComparison.Ordinal);
        Assert.Contains("50%", text, StringComparison.Ordinal);
        Assert.Contains("You have 5 practice sessions left.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Practice_WithoutATrainerInTheRoom_Refuses()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        SkillGrants.GrantStartingSkills(actor);

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "sword");

        Assert.Contains("You can't do that here.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Practice_WithATrainer_RaisesTheSkillAndSpendsASession()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        SkillGrants.GrantStartingSkills(actor);
        CommandFixtures.CreateMobile(world, "guildmaster", "the guildmaster", world.GetRoom(3001)!)
            .Act |= ActFlags.Practice;

        int sword = SkillTable.Lookup("sword");
        int before = actor.GetLearned(sword);

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "sword");

        Assert.True(actor.GetLearned(sword) > before);
        Assert.Equal(4, actor.Practice);
        Assert.Contains("You practice sword.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Practice_QuotedMultiWordName_Refuses()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "guildmaster", "the guildmaster", world.GetRoom(3001)!)
            .Act |= ActFlags.Practice;

        int skill = SkillTable.Lookup("enhanced damage");
        actor.SetLearned(skill, 1);
        actor.Level = SkillTable.LevelOf(skill, actor.Class);
        actor.Practice = 5;

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "'enhanced damage'");

        Assert.Contains("You can't practice that.", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Equal(5, actor.Practice);
    }

    [Fact]
    public void Practice_UnquotedMultiWordName_RaisesTheSkill()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "guildmaster", "the guildmaster", world.GetRoom(3001)!)
            .Act |= ActFlags.Practice;

        int skill = SkillTable.Lookup("enhanced damage");
        actor.SetLearned(skill, 1);
        actor.Level = SkillTable.LevelOf(skill, actor.Class);
        actor.Practice = 5;

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "enhanced damage");

        Assert.True(actor.GetLearned(skill) > 1);
        Assert.Equal(4, actor.Practice);
        Assert.Contains("You practice enhanced damage.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Practice_AnUnknownSkill_Refuses()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "guildmaster", "the guildmaster", world.GetRoom(3001)!)
            .Act |= ActFlags.Practice;

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "fireball");

        Assert.Contains("You can't practice that.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Practice_AtAdept_SaysTheCharacterIsAlreadyLearned()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "guildmaster", "the guildmaster", world.GetRoom(3001)!)
            .Act |= ActFlags.Practice;

        int sword = SkillTable.Lookup("sword");
        actor.SetLearned(sword, SkillGrants.SkillAdept);

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "sword");

        Assert.Contains("You are already learned at sword.", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Equal(5, actor.Practice);
    }

    [Fact]
    public void Train_WithoutATrainer_Refuses()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        TrainCommand.Execute(new CommandContext(actor, world, sink), "str");

        Assert.Contains("You can't do that here.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Train_WithoutArgument_ListsTheMenu()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "trainer", "the trainer", world.GetRoom(3001)!)
            .Act |= ActFlags.Train;

        TrainCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("You have 3 training sessions.", text, StringComparison.Ordinal);
        Assert.Contains("You can train:", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Train_AnAttribute_RaisesThePermanentScoreAndSpendsASession()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "trainer", "the trainer", world.GetRoom(3001)!)
            .Act |= ActFlags.Train;

        TrainCommand.Execute(new CommandContext(actor, world, sink), "str");

        Assert.Equal(14, actor.PermStats[Stats.Strength]);
        Assert.Equal(2, actor.Train);
        Assert.Contains("Your strength increases!", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Train_AnAttributeBeyondItsCeiling_Refuses()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "trainer", "the trainer", world.GetRoom(3001)!)
            .Act |= ActFlags.Train;

        actor.PermStats[Stats.Strength] = actor.GetMaximumTrain(Stats.Strength);

        TrainCommand.Execute(new CommandContext(actor, world, sink), "str");

        Assert.Contains("is already at maximum", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Equal(3, actor.Train);
    }

    [Fact]
    public void Train_HP_AddsTenToTheMaximumAndTheCurrent()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "trainer", "the trainer", world.GetRoom(3001)!)
            .Act |= ActFlags.Train;

        short maxBefore = actor.Vitals.MaxHit;

        TrainCommand.Execute(new CommandContext(actor, world, sink), "hp");

        Assert.Equal(maxBefore + 10, actor.Vitals.MaxHit);
        Assert.Equal(actor.Vitals.MaxHit, actor.Vitals.Hit);
        Assert.Contains("Your durability increases!", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Practice_Asleep_RefusesBeforeTheTrainerCheck()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        SkillGrants.GrantStartingSkills(actor);
        actor.Position = Positions.Sleeping;

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "sword");

        Assert.Contains("In your dreams, or what?", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Practice_Resting_IsAwakeAndReachesTheTrainerCheck()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        SkillGrants.GrantStartingSkills(actor);
        actor.Position = Positions.Resting;

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "sword");

        Assert.Contains("You can't do that here.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Practice_WithAZeroLearningRate_StillSpendsTheSession()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        CommandFixtures.CreateMobile(world, "guildmaster", "the guildmaster", world.GetRoom(3001)!)
            .Act |= ActFlags.Practice;

        // Intelligence 3 learns at 3 per session; the rate is divided by the class rating
        // with no floor, which is what do_practice does.
        actor.PermStats[Stats.Intelligence] = Stats.Minimum;

        int skill = SkillTable.Lookup("sword");
        actor.SetLearned(skill, 1);

        int expected = AttributeTables.LearnRate(Stats.Minimum) / SkillTable.RatingOf(skill, actor.Class);

        PracticeCommand.Execute(new CommandContext(actor, world, sink), "sword");

        Assert.Equal(1 + expected, actor.GetLearned(skill));
        Assert.Equal(4, actor.Practice);
    }

    [Fact]
    public void Skills_ListsKnownSkillsByLevel()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        SkillGrants.GrantStartingSkills(actor);
        actor.SetLearned(SkillTable.Lookup("second attack"), 1);

        SkillsCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("Level ", text, StringComparison.Ordinal);
        Assert.Contains("recall", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Skills_PadsTheLevelColumnAndEndsWithOneBreak()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        SkillGrants.GrantStartingSkills(actor);

        int recall = SkillTable.Lookup("recall");
        int level = SkillTable.LevelOf(recall, actor.Class);

        SkillsCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        // do_skills writes "\n\rLevel %2d: " per block and one break after the last.
        string header = "Level " + level.ToString(CultureInfo.InvariantCulture).PadLeft(2, ' ') + ":";

        Assert.Contains(header, text, StringComparison.Ordinal);
        Assert.EndsWith("\n\r", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\n\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Skills_WithNoLearnedSkills_SaysSo()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        SkillsCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains("You know no skills.", sink.TextFor(actor), StringComparison.Ordinal);
    }
}
