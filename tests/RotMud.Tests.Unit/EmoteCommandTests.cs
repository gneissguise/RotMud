using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The emote family (<c>pmote</c>, <c>smote</c>, <c>pose</c>) and the two builder toggles
/// (<c>mquest</c> and <c>mpoint</c>).
/// </summary>
/// <remarks>
/// The name rewrite both emotes run is the interesting part, so the cases here check what the
/// observer sees as well as what the speaker sees, including the possessive and plural
/// courtesies and the partial-match-the-source-drops case.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class EmoteCommandTests
{
    [Fact]
    public void Pmote_ShowsTheSpeakersOwnNameToTheSpeaker()
    {
        Fixture f = Setup();

        string text = f.Run("pmote waves.");

        Assert.Contains("Actor waves.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Pmote_LeavesAnUnnamedObserverAlone()
    {
        Fixture f = Setup();
        Character other = f.Player("Bob");

        f.Run("pmote waves.");

        Assert.Contains("Actor waves.", f.Sink.TextFor(other), StringComparison.Ordinal);
    }

    [Fact]
    public void Pmote_TurnsTheObserversNameIntoYou()
    {
        Fixture f = Setup();
        Character other = f.Player("Bob");

        f.Run("pmote looks at Bob.");

        Assert.Contains("Actor looks at Bob.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.Contains("Actor looks at you.", f.Sink.TextFor(other), StringComparison.Ordinal);
    }

    [Fact]
    public void Pmote_TurnsAPossessiveIntoYour()
    {
        Fixture f = Setup();
        Character other = f.Player("Bob");

        f.Run("pmote takes Bob's coin.");

        Assert.Contains("takes your coin.", f.Sink.TextFor(other), StringComparison.Ordinal);
    }

    [Fact]
    public void Pmote_TurnsATrailingPluralIntoTours()
    {
        Fixture f = Setup();
        Character other = f.Player("Bob");

        f.Run("pmote eyes Bobs boots.");

        // The loop eats the `s` that follows a full name match, so `Bobs` reads `you`.
        Assert.Contains("eyes you boots.", f.Sink.TextFor(other), StringComparison.Ordinal);
    }

    [Fact]
    public void Pmote_DropsAPartialMatchThatReachesTheEndOfTheLine()
    {
        Fixture f = Setup();
        Character other = f.Player("Bob");

        f.Run("pmote looks at Bob and Bo");

        // The first `Bob` becomes `you`; the trailing `Bo` is buffered as a partial match and
        // never flushed, which is the source's own bug.
        Assert.Contains("looks at you and", f.Sink.TextFor(other), StringComparison.Ordinal);
        Assert.DoesNotContain("and Bo", f.Sink.TextFor(other), StringComparison.Ordinal);
    }

    /// <remarks>
    /// The source skips every occupant without a descriptor, so a mobile in the room is not a
    /// recipient of <c>pmote</c> at all rather than a recipient of the unrewritten text.
    /// </remarks>
    [Fact]
    public void Pmote_SendsNothingToAMobile()
    {
        Fixture f = Setup();
        Character mobile = CommandFixtures.CreateMobile(f.World, "bob", "the bob", f.Actor.InRoom!);

        f.Run("pmote looks at bob.");

        Assert.Equal("", f.Sink.TextFor(mobile));
    }

    [Fact]
    public void Pmote_RefusesWhenEmotesAreOff()
    {
        Fixture f = Setup();

        f.Actor.Comm |= CommFlags.NoEmote;

        Assert.Contains(EmoteCommands.NoEmoteLine, f.Run("pmote waves."), StringComparison.Ordinal);
    }

    [Fact]
    public void Pmote_WithNoText_Asks()
    {
        Fixture f = Setup();

        Assert.Contains(EmoteCommands.EmoteWhatLine, f.Run("pmote"), StringComparison.Ordinal);
    }

    [Fact]
    public void Smote_RequiresTheSpeakersName()
    {
        Fixture f = Setup(immortal: true);

        Assert.Contains(EmoteCommands.SmoteNeedsNameLine, f.Run("smote waves."), StringComparison.Ordinal);
    }

    [Fact]
    public void Smote_RequiresAnImmortal()
    {
        Fixture f = Setup();

        // The row is level 102 in the source table, so a mortal does not even resolve it.
        Assert.Contains("Huh?", f.Run("smote Actor waves."), StringComparison.Ordinal);
    }

    [Fact]
    public void Smote_DeliversTheLineWithTheObserversNameRewritten()
    {
        Fixture f = Setup(immortal: true);
        Character other = f.Player("Bob");

        string text = f.Run("smote Actor looks at Bob.");

        Assert.Contains("Actor looks at Bob.", text, StringComparison.Ordinal);
        Assert.Contains("Actor looks at you.", f.Sink.TextFor(other), StringComparison.Ordinal);
    }

    [Fact]
    public void Smote_RefusesWhenEmotesAreOff()
    {
        Fixture f = Setup(immortal: true);

        f.Actor.Comm |= CommFlags.NoEmote;

        Assert.Contains(EmoteCommands.NoEmoteLine, f.Run("smote Actor waves."), StringComparison.Ordinal);
    }

    [Fact]
    public void Pose_PrintsABandNoHigherThanTheLevel()
    {
        Fixture f = Setup(level: 5, classIndex: 0);

        string text = f.Run("pose");

        // The scripted generator answers zero, so the band is always the lowest one.
        Assert.Contains(PoseTable.Message(0, 0, toRoom: false), text, StringComparison.Ordinal);
    }

    [Fact]
    public void Pose_TellsTheRoomTheRoomLine()
    {
        Fixture f = Setup(level: 5, classIndex: 0);
        Character other = f.Player("Bob");

        f.Run("pose");

        Assert.Contains("$n sizzles", PoseTable.Message(0, 0, toRoom: true), StringComparison.Ordinal);
        Assert.Contains("sizzles", f.Sink.TextFor(other), StringComparison.Ordinal);
        Assert.Contains("Actor", f.Sink.TextFor(other), StringComparison.Ordinal);
    }

    [Fact]
    public void Pose_FoldsASecondHalfClassOntoTheSameSlots()
    {
        Fixture f = Setup(level: 0, classIndex: 7);

        string text = f.Run("pose");

        Assert.Contains(PoseTable.Message(0, 0, toRoom: false), text, StringComparison.Ordinal);
    }

    [Fact]
    public void Pose_DoesNothingForAMobile()
    {
        Fixture f = Setup();
        Character mobile = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Actor.InRoom!);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(mobile, f.World, sink, new ScriptedRandom(0)), "pose");

        Assert.Equal("", sink.TextFor(mobile));
    }

    [Fact]
    public void Mquest_TogglesTheQuestFlag()
    {
        Fixture f = Setup(immortal: true);
        GameObject sword = f.Give("sword");

        string text = f.Run("mquest sword");

        Assert.Contains("a sword is now a quest item.", text, StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(sword.ExtraFlags & ExtraFlags.Quest));

        Assert.Contains("a sword is no longer a quest item.", f.Run("mquest sword"), StringComparison.Ordinal);
        Assert.Equal(0UL, (ulong)(sword.ExtraFlags & ExtraFlags.Quest));
    }

    [Fact]
    public void Mpoint_TogglesTheQuestPointFlag()
    {
        Fixture f = Setup(immortal: true);
        GameObject sword = f.Give("sword");

        Assert.Contains("a sword is now a questpoint item.", f.Run("mpoint sword"), StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(sword.ExtraFlags & ExtraFlags.QuestPoint));
    }

    [Fact]
    public void Mquest_RefusesAnEmptyArgumentOrAMissingObject()
    {
        Fixture f = Setup(immortal: true);

        Assert.Contains(QuestItemCommands.QuestItemWhatLine, f.Run("mquest"), StringComparison.Ordinal);
        Assert.Contains(QuestItemCommands.NotCarriedLine, f.Run("mquest sword"), StringComparison.Ordinal);
        Assert.Contains(QuestItemCommands.QuestPointWhatLine, f.Run("mpoint"), StringComparison.Ordinal);
    }

    private static Fixture Setup(int level = 5, int classIndex = 0, bool immortal = false)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(
            world,
            "Actor",
            world.GetRoom(3001)!,
            level: immortal ? Levels.Immortal : level);

        actor.Class = classIndex;

        return new Fixture(world, actor);
    }

    private sealed class Fixture(MudWorld world, Character actor)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public RecordingSink Sink { get; } = new();

        public Character Player(string name) =>
            CommandFixtures.CreatePlayer(World, name, Actor.InRoom!, level: 5);

        public GameObject Give(string name)
        {
            ObjectData prototype = new()
            {
                Vnum = 5701,
                Name = name,
                ShortDescription = "a " + name,
                Description = "",
                ItemType = ItemTypes.Weapon,
                WearFlags = WearFlags.Take,
                Value = [0, 1, 6, 0, 0],
            };

            World.AddObjectPrototype(prototype);

            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);
            Actor.AddCarried(item);

            return item;
        }

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
