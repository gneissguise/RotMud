using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The record verbs of milestone 2.69: <c>delete</c>, <c>delet</c>, <c>reroll</c>,
/// <c>rerol</c>, and <c>restring</c>.
/// </summary>
/// <remarks>
/// The two abbreviations and <c>restring</c> sit at level zero, so their rows are reachable
/// from any character. <c>rerol</c> and <c>reroll</c> are second-tier rows, which is why every
/// reroll case builds a speaker with a second-tier class or a hero level.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class RecordCommandTests
{
    // ---------------------------------------------------- delete, dele

    [Fact]
    public void DeleteShort_DemandsTheFullWord()
    {
        Fixture f = Setup();

        Assert.Equal(
            RecordCommands.DeleteNeedsFullWordLine,
            f.Run("delet").Trim());
    }

    [Fact]
    public void Delete_StagesAConfirmationThatAnArgumentWithdraws()
    {
        Fixture f = Setup();

        string output = f.Run("delete");

        Assert.True(f.Actor.ConfirmDelete);
        Assert.Contains(RecordCommands.DeleteConfirmLine, output, StringComparison.Ordinal);
        Assert.Contains(RecordCommands.DeleteWarningLine, output, StringComparison.Ordinal);
        Assert.Contains(RecordCommands.DeleteHowToUndoLine, output, StringComparison.Ordinal);

        Assert.Equal(RecordCommands.DeleteWithdrawnLine, f.Run("delete yes").Trim());
        Assert.False(f.Actor.ConfirmDelete);
        Assert.Empty(f.Sink.DeletedCharacters);
    }

    [Fact]
    public void Delete_RefusesAnArgumentBeforeConfirming()
    {
        Fixture f = Setup();

        Assert.Equal(RecordCommands.DeleteNoArgumentLine, f.Run("delete soon").Trim());
        Assert.False(f.Actor.ConfirmDelete);
        Assert.Empty(f.Sink.DeletedCharacters);
    }

    [Fact]
    public void Delete_ConfirmedQuitsAndRemovesTheRecord()
    {
        Fixture f = Setup();

        f.Run("delete");
        f.Run("delete");

        Assert.Contains(f.Actor, f.Sink.SavedCharacters);
        Assert.Contains(f.Actor, f.Sink.ClosedSessions);
        Assert.Contains(f.Actor, f.Sink.DeletedCharacters);
        Assert.Contains("has left the game", f.Sink.TextFor(f.Watcher), StringComparison.Ordinal);
    }

    [Fact]
    public void Delete_DeadCharacterLosesTheRecordButKeepsTheSession()
    {
        // do_delete runs do_quit and then unlink unconditionally, so a dead character who
        // confirms loses the record while the refusal keeps the connection open. The row is
        // standing gated, so only a direct call reaches this pair.
        Fixture f = Setup();
        f.Actor.Position = Positions.Dead;
        f.Actor.ConfirmDelete = true;

        RecordCommands.Delete(f.Context(), default);

        Assert.Contains("You're not DEAD yet.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.Contains(f.Actor, f.Sink.DeletedCharacters);
        Assert.Empty(f.Sink.ClosedSessions);
    }

    [Fact]
    public void Delete_AnnouncesToTheStaff()
    {
        Fixture f = Setup();
        f.AddStaffReader();

        f.Run("delete");

        Assert.Contains(
            "Actor is contemplating deletion.",
            f.Sink.TextFor(f.Reader),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Delete_IgnoresAMobile()
    {
        Fixture f = Setup();
        Character mobile = CommandFixtures.CreateMobile(f.World, "guard", "a guard", f.Room);
        CommandContext context = f.ContextFor(mobile);

        RecordCommands.Delete(context, default);

        Assert.False(mobile.ConfirmDelete);
        Assert.Empty(f.Sink.DeletedCharacters);
    }

    [Fact]
    public void Delete_TakesAnImmortalOffTheRoster()
    {
        Fixture f = Setup(level: 105);
        f.AddStaffReader();
        f.World.Wizards.Add(f.Actor.Name, 105);

        f.Run("delete");
        f.Run("delete");

        Assert.Equal(0, f.World.Wizards.Count);
        Assert.Equal(1, f.Sink.WizardSaves);
        Assert.Contains("turns", f.Sink.TextFor(f.Reader), StringComparison.Ordinal);
    }

    // ------------------------------------------------ reroll, rerol

    [Fact]
    public void RerollShort_DemandsTheFullWord()
    {
        Fixture f = Setup(level: 40, characterClass: Levels.TierClassMinimum);

        Assert.Equal(
            RecordCommands.RerollNeedsFullWordLine,
            f.Run("rerol").Trim());
    }

    [Fact]
    public void Reroll_RefusesAFirstTierCharacterBelowHero()
    {
        // The row is second tier, and interp.c:534 unlocks it on the same test the handler
        // refuses on, so a player this early never reaches the handler at all.
        Fixture f = Setup(level: 40, characterClass: 2);

        Assert.Equal("Huh?", f.Run("reroll").Trim());
        Assert.False(f.Actor.ConfirmReroll);
    }

    [Fact]
    public void Reroll_TierRefusalIsUnreachableThroughTheTable()
    {
        // do_reroll's own gate is dead code: the dispatch gate already demanded a second-tier
        // class or a hero, which is the exact complement. Calling the handler is the only way
        // to run the branch, the same way 2.67 had to reach do_trust's ceiling.
        Fixture f = Setup(level: 40, characterClass: 2);

        RecordCommands.Reroll(f.Context(), default);

        Assert.Equal(RecordCommands.RerollTierLine, f.Sink.TextFor(f.Actor).Trim());
        Assert.False(f.Actor.ConfirmReroll);
    }

    [Fact]
    public void Reroll_AcceptsAFirstTierHero()
    {
        Fixture f = Setup(level: Levels.Hero, characterClass: 2);

        Assert.Contains(RecordCommands.RerollConfirmLine, f.Run("reroll"), StringComparison.Ordinal);
        Assert.True(f.Actor.ConfirmReroll);
    }

    [Fact]
    public void Reroll_StagesAConfirmationThatAnArgumentWithdraws()
    {
        Fixture f = Setup(level: 40, characterClass: Levels.TierClassMinimum);

        string output = f.Run("reroll");

        Assert.True(f.Actor.ConfirmReroll);
        Assert.Contains(RecordCommands.RerollConfirmLine, output, StringComparison.Ordinal);
        Assert.Contains(RecordCommands.RerollHowToUndoLine, output, StringComparison.Ordinal);

        Assert.Equal(RecordCommands.RerollWithdrawnLine, f.Run("reroll yes").Trim());
        Assert.False(f.Actor.ConfirmReroll);
    }

    [Fact]
    public void Reroll_RefusesAnArgumentBeforeConfirming()
    {
        Fixture f = Setup(level: 40, characterClass: Levels.TierClassMinimum);

        Assert.Equal(RecordCommands.RerollNoArgumentLine, f.Run("reroll soon").Trim());
        Assert.False(f.Actor.ConfirmReroll);
    }

    [Fact]
    public void Reroll_ConfirmedMarksTheCharacterAndQuitsWithoutDeleting()
    {
        Fixture f = Setup(level: 40, characterClass: Levels.TierClassMinimum);

        f.Run("reroll");
        f.Run("reroll");

        Assert.True((f.Actor.Act & (ActFlags)PlayerFlags.Reroll) != 0);
        Assert.Equal(Character.RerollTier, f.Actor.Tier);
        Assert.Contains(f.Actor, f.Sink.SavedCharacters);
        Assert.Contains(f.Actor, f.Sink.ClosedSessions);
        Assert.Empty(f.Sink.DeletedCharacters);
    }

    // ------------------------------------------------------- restring

    [Fact]
    public void Restring_NeedsATrainer()
    {
        Fixture f = Setup();

        Assert.Equal(RecordCommands.RestringNoTrainerLine, f.Run("restring sword a blade").Trim());
    }

    [Fact]
    public void Restring_RenamesTheShortLineForSixQuestPoints()
    {
        Fixture f = Setup();
        f.AddTrainer();
        GameObject sword = f.Carry(Sword());
        f.Actor.QuestPoints = 8;

        string output = f.Run("restring sword an ornate long sword");

        Assert.Equal("an ornate long sword{x", sword.ShortDescription);
        Assert.Equal(2, f.Actor.QuestPoints);

        // The first pair names the old short line and the second the new one, which is what
        // the source's two act calls produce. $N is the trainer, so the sentence opens on a
        // lowercase short description.
        Assert.Contains("You give a long sword to the trainer.", output, StringComparison.Ordinal);
        Assert.Contains(
            "The trainer gives an ornate long sword{x to you.",
            output,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Restring_CostsNothingBeforeTheChecksPass()
    {
        Fixture f = Setup();
        f.AddTrainer();
        f.Carry(Sword());
        f.Actor.QuestPoints = 5;

        Assert.Equal(RecordCommands.RestringCostLine, f.Run("restring sword a blade").Trim());
        Assert.Equal(5, f.Actor.QuestPoints);
    }

    [Fact]
    public void Restring_RefusesABareCommandAndAnUncarriedObject()
    {
        Fixture f = Setup();
        f.AddTrainer();
        f.Actor.QuestPoints = 20;

        Assert.Equal(RecordCommands.RestringSyntaxLine, f.Run("restring sword").Trim());
        Assert.Equal(RecordCommands.RestringNotCarriedLine, f.Run("restring axe a blade").Trim());
    }

    [Fact]
    public void Restring_RefusesAWornPiece()
    {
        Fixture f = Setup();
        f.AddTrainer();
        GameObject sword = f.Carry(Sword());
        f.Actor.SetWearLoc(sword, WearSlots.Wield);
        f.Actor.QuestPoints = 20;

        // get_obj_carry skips equipped objects, so the source's own wear_loc check is
        // unreachable and the answer is the not-carried line.
        Assert.Equal(RecordCommands.RestringNotCarriedLine, f.Run("restring sword a blade").Trim());
        Assert.Equal("a long sword", sword.ShortDescription);
        Assert.Equal(20, f.Actor.QuestPoints);
    }

    // ---------------------------------------------------------- fixture

    private static ObjectData Sword() =>
        new()
        {
            Vnum = 3600,
            Name = "sword long",
            ShortDescription = "a long sword",
            Description = "",
            WearFlags = WearFlags.Take,
        };

    private static Fixture Setup(int level = 1, int characterClass = 0)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3501));
        Room room = world.GetRoom(3501)!;

        Character actor = CommandFixtures.CreatePlayer(world, "Actor", room, level);
        actor.Class = characterClass;

        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", room, level: 1);

        return new Fixture(world, actor, room, watcher);
    }

    private sealed class Fixture(MudWorld world, Character actor, Room room, Character watcher)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Room Room { get; } = room;

        public Character Watcher { get; } = watcher;

        public Character Reader { get; private set; } = watcher;

        public RecordingSink Sink { get; } = new();

        public CommandContext Context() => new(Actor, World, Sink, new Random(11));

        public CommandContext ContextFor(Character character) =>
            new(character, World, Sink, new Random(11));

        public string Run(string line)
        {
            int before = Sink.Writes.Count;

            new Interpreter().Execute(Context(), line);

            return string.Concat(Sink.Writes
                .Skip(before)
                .Where(write => ReferenceEquals(write.Target, Actor))
                .Select(write => write.Line ? write.Text + "\n" : write.Text));
        }

        public void AddStaffReader()
        {
            Reader = CommandFixtures.CreatePlayer(World, "Helper", Room, level: 101);
            Reader.Wiznet = WiznetFlags.On;
        }

        public void AddTrainer() =>
            CommandFixtures.CreateMobile(World, "trainer", "the trainer", Room)
                .Act |= ActFlags.Gain;

        public GameObject Carry(ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            Actor.AddCarried(item);

            return item;
        }
    }
}
