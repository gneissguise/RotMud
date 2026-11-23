using RotMud.Commands.Interp;
using RotMud.Commands.Progression;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// The trainer trio: <c>gain</c>, which spends training sessions on knowledge,
/// and <c>groups</c> and <c>class</c>, which are three views of the same group
/// table. <c>info</c> carries the <c>groups</c> handler.
/// </summary>
/// <remarks>
/// Every case runs as a thief, class 2, because a group's price is its
/// <c>rating</c> column for the character's class: <c>thief default</c> costs 40
/// for a thief and nothing at all for a mage, which is what the beyond-powers
/// case needs.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class TrainingCommandTests
{
    private const int Thief = 2;

    // ------------------------------------------------------------------- gain

    [Fact]
    public void Gain_AsAMobile_IsSilent()
    {
        Fixture f = Setup();
        Character mobile = CommandFixtures.CreateMobile(f.World, "keeper", "the keeper", f.Here);

        f.Trainer();
        f.RunAs(mobile, "gain list");

        Assert.Equal("", f.Sink.TextFor(mobile));
    }

    [Fact]
    public void Gain_WithoutATrainer_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains(TrainingCommands.NoTrainerLine, f.Run("gain list"), StringComparison.Ordinal);
    }

    [Fact]
    public void Gain_WithNoArgument_Asks()
    {
        Fixture f = Setup();

        f.Trainer();

        Assert.Contains("Pardon me?", f.Run("gain"), StringComparison.Ordinal);
    }

    [Fact]
    public void Gain_Convert_NeedsSixPractices()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Practice = 5;

        Assert.Contains("You are not yet ready.", f.Run("gain convert"), StringComparison.Ordinal);
        Assert.Equal(5, f.Actor.Practice);
    }

    [Fact]
    public void Gain_Convert_TradesSixPracticesForASession()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Practice = 6;

        f.Run("gain convert");

        Assert.Equal(0, f.Actor.Practice);
        Assert.Equal(1, f.Actor.Train);
    }

    [Fact]
    public void Gain_Study_TradesASessionForSixPractices()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 1;

        f.Run("gain study");

        Assert.Equal(0, f.Actor.Train);
        Assert.Equal(TrainingCommands.SessionsPerPractice, f.Actor.Practice);
    }

    [Fact]
    public void Gain_Points_CostsTwoSessionsAndOneCreationPoint()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 5;
        f.Actor.CreationPoints = 50;
        f.Actor.Level = 10;

        f.Run("gain points");

        Assert.Equal(3, f.Actor.Train);
        Assert.Equal(49, f.Actor.CreationPoints);
        Assert.Equal(Experience.Cost(f.Actor) * 10, f.Actor.Experience);
    }

    [Fact]
    public void Gain_Points_RefusesAtForty()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 5;
        f.Actor.CreationPoints = 40;

        Assert.Contains(
            "There would be no point in that.",
            f.Run("gain points"),
            StringComparison.Ordinal);
        Assert.Equal(5, f.Actor.Train);
    }

    [Fact]
    public void Gain_Group_ChargesTheClassRating()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 45;

        string text = f.Run("gain thief default");

        Assert.Contains("trains you in the art of thief default", text, StringComparison.Ordinal);
        Assert.Equal(5, f.Actor.Train);
        Assert.True(f.Actor.KnowsGroup(GroupTable.Lookup("thief default")));
    }

    [Fact]
    public void Gain_Group_ThatIsAlreadyKnown_IsRefused()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 80;
        f.Run("gain thief default");

        Assert.Contains(
            "You already know that group!",
            f.Run("gain thief default"),
            StringComparison.Ordinal);
        Assert.Equal(40, f.Actor.Train);
    }

    [Fact]
    public void Gain_Group_BeyondTheClass_IsRefused()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 80;
        f.Actor.Class = 0;

        Assert.Contains(
            "That group is beyond your powers.",
            f.Run("gain thief basics"),
            StringComparison.Ordinal);
        Assert.Equal(80, f.Actor.Train);
    }

    [Fact]
    public void Gain_Group_WithoutEnoughSessions_IsRefused()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 10;

        Assert.Contains(
            "You are not yet ready for that group.",
            f.Run("gain thief default"),
            StringComparison.Ordinal);
        Assert.Equal(10, f.Actor.Train);
    }

    [Fact]
    public void Gain_Skill_SetsItToOnePercent()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 6;

        f.Run("gain dodge");

        Assert.Equal(1, f.Actor.GetLearned(SkillTable.Lookup("dodge")));
        Assert.Equal(6 - SkillTable.RatingOf(SkillTable.Lookup("dodge"), Thief), f.Actor.Train);
    }

    [Fact]
    public void Gain_Skill_ThatIsAlreadyKnown_IsRefused()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 20;
        f.Actor.SetLearned(SkillTable.Lookup("dodge"), 1);

        Assert.Contains(
            "You already know that skill!",
            f.Run("gain dodge"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Gain_Spell_NeedsTheWholeGroup()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.Train = 20;

        Assert.Contains(
            "You must learn the full group.",
            f.Run("gain bless"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Gain_AnUnknownWord_IsNotUnderstood()
    {
        Fixture f = Setup();

        f.Trainer();

        Assert.Contains("I do not understand", f.Run("gain wobble"), StringComparison.Ordinal);
    }

    [Fact]
    public void Gain_List_ShowsGroupsAndSkillsWithTheirCosts()
    {
        Fixture f = Setup();

        f.Trainer();

        string text = f.Run("gain list");

        Assert.Contains("thief default", text, StringComparison.Ordinal);
        Assert.Contains("dodge", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Gain_List_LeavesOutWhatIsAlreadyKnown()
    {
        Fixture f = Setup();

        f.Trainer();
        f.Actor.LearnGroup(GroupTable.Lookup("thief default"));

        Assert.DoesNotContain("thief default", f.Run("gain list"), StringComparison.Ordinal);
    }

    // ----------------------------------------------------------------- groups

    [Fact]
    public void Groups_ListsWhatTheCharacterHolds()
    {
        Fixture f = Setup();

        f.Actor.LearnGroup(GroupTable.Lookup("thief basics"));
        f.Actor.CreationPoints = 42;

        string text = f.Run("groups");

        Assert.Contains(TrainingCommands.ClassHintLine, text, StringComparison.Ordinal);
        Assert.Contains("thief basics", text, StringComparison.Ordinal);
        Assert.Contains("Creation points: 42", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Groups_All_ListsTheWholeTable()
    {
        Fixture f = Setup();

        Assert.Contains("mage basics", f.Run("groups all"), StringComparison.Ordinal);
    }

    [Fact]
    public void Groups_Named_ShowsTheMembers()
    {
        Fixture f = Setup();

        string text = f.Run("groups thief basics");

        Assert.Contains("dagger", text, StringComparison.Ordinal);
        Assert.Contains("steal", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Groups_Unknown_SaysSo()
    {
        Fixture f = Setup();

        string text = f.Run("groups wobble");

        Assert.Contains("No group of that name exist.", text, StringComparison.Ordinal);
        Assert.Contains("Type 'groups all' or 'info all'", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Info_IsTheGroupsHandler()
    {
        Fixture f = Setup();

        Assert.Contains(TrainingCommands.ClassHintLine, f.Run("info"), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ class

    [Fact]
    public void Class_ListsWhatTheCharacterHolds()
    {
        Fixture f = Setup();

        f.Actor.LearnGroup(GroupTable.Lookup("thief basics"));

        string text = f.Run("class");

        Assert.Contains("Groups you currently have:", text, StringComparison.Ordinal);
        Assert.Contains("thief basics", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Class_All_FiltersByTheCharactersClass()
    {
        Fixture f = Setup();

        string text = f.Run("class all");

        Assert.Contains("thief default", text, StringComparison.Ordinal);
        Assert.DoesNotContain("mage default", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Class_Named_ShowsEachMemberWithItsLevel()
    {
        Fixture f = Setup();

        string text = f.Run("class thief default");

        Assert.Contains("Spells available in this group:", text, StringComparison.Ordinal);
        Assert.Contains("dodge", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Class_Unknown_SaysSo()
    {
        Fixture f = Setup();

        Assert.Contains(
            "Type 'class all' for a full listing.",
            f.Run("class wobble"),
            StringComparison.Ordinal);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3401));
        Room here = world.GetRoom(3401)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here, level: 20);

        actor.Class = Thief;
        actor.Vitals.MaxHit = 100;
        actor.Vitals.Hit = 100;

        return new Fixture(world, here, actor);
    }

    private sealed class Fixture(MudWorld world, Room here, Character actor)
    {
        public MudWorld World { get; } = world;

        public Room Here { get; } = here;

        public Character Actor { get; } = actor;

        public RecordingSink Sink { get; } = new();

        public Character Trainer()
        {
            Character trainer = CommandFixtures.CreateMobile(World, "trainer", "the trainer", Here);

            trainer.Act |= ActFlags.Gain;
            trainer.Level = 20;
            trainer.Vitals.MaxHit = 100;
            trainer.Vitals.Hit = 100;

            return trainer;
        }

        public string Run(string line) => RunAs(Actor, line);

        public string RunAs(Character ch, string line)
        {
            CommandContext context = new(ch, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(ch);
        }
    }
}
