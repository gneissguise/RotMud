using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>where</c>, <c>worth</c>, <c>spells</c>, and <c>socials</c>, the four verbs that describe the
/// character rather than the room.
/// </summary>
/// <remarks>
/// The `where` cases build a world with several players so the area, privacy, invisibility, and
/// hide filters all have something to filter. The `spells` cases find a spell the chosen class
/// learns below the character's level rather than naming one, so a table change cannot break them.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CharacterInfoCommandTests
{
    [Fact]
    public void Where_ListsPlayersInTheArea()
    {
        Fixture f = Setup();

        CommandFixtures.CreatePlayer(f.World, "Neighbour", f.Here);
        CommandFixtures.CreatePlayer(f.World, "Distant", f.There);

        string text = f.Run("where");

        Assert.Contains("Players near you:", text, StringComparison.Ordinal);
        Assert.Contains("Neighbour", text, StringComparison.Ordinal);
        Assert.Contains("Distant", text, StringComparison.Ordinal);
        Assert.Contains("The Far Room", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Where_DoesNotListMobiles()
    {
        Fixture f = Setup();

        CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        string text = f.Run("where");

        // The actor is a player in the area, so they list themselves; the guard does not.
        Assert.Contains("Actor", text, StringComparison.Ordinal);
        Assert.DoesNotContain("guard", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Where_SkipsAPrivateRoom()
    {
        Fixture f = Setup();

        f.There.Flags = RoomFlags.Private;

        // A room counts as private once two players are in it, which is the source's test.
        CommandFixtures.CreatePlayer(f.World, "Distant", f.There);
        CommandFixtures.CreatePlayer(f.World, "Companion", f.There);

        Assert.DoesNotContain("Distant", f.Run("where"), StringComparison.Ordinal);
    }

    [Fact]
    public void Where_Named_FindsThatCharacter()
    {
        Fixture f = Setup();

        CommandFixtures.CreatePlayer(f.World, "Distant", f.There);

        string text = f.Run("where distant");

        Assert.Contains("Distant", text, StringComparison.Ordinal);
        Assert.Contains("The Far Room", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Where_Named_SkipsAHiddenCharacter()
    {
        Fixture f = Setup();

        Character hidden = CommandFixtures.CreatePlayer(f.World, "Distant", f.There);

        hidden.AffectedBy |= AffectedBy.Hide;

        Assert.Contains(
            "You didn't find any distant.",
            f.Run("where distant"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Where_Named_WhenAbsent_SaysSo()
    {
        Fixture f = Setup();

        Assert.Contains(
            "You didn't find any nobody.",
            f.Run("where nobody"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Worth_APlayer_ReportsThePurseAndTheNextLevel()
    {
        Fixture f = Setup();

        f.Actor.Currency = new Currency(Platinum: 1, Gold: 2, Silver: 3);
        f.Actor.Experience = 500;

        string text = f.Run("worth");

        Assert.Contains("You have 1 platinum, 2 gold, 3 silver,", text, StringComparison.Ordinal);
        Assert.Contains("and 500 experience (", text, StringComparison.Ordinal);
        Assert.Contains(
            $"({Experience.NextLevelThreshold(f.Actor) - 500} exp to level)",
            text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Worth_AMobile_ReportsOnlyThePurse()
    {
        Fixture f = Setup();
        Character mobile = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        mobile.Currency = new Currency(Platinum: 0, Gold: 4, Silver: 9);

        CommandContext context = new(mobile, f.World, f.Sink);
        new Interpreter().Execute(context, "worth");

        string text = f.Sink.TextFor(mobile);

        Assert.Contains("You have 0 platinum, 4 gold and 9 silver.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("experience", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Spells_WithNothingLearned_SaysNoSpells()
    {
        Fixture f = Setup();

        Assert.Contains("You know no spells.", f.Run("spells"), StringComparison.Ordinal);
    }

    [Fact]
    public void Spells_ListsALearnedSpellWithItsMana()
    {
        Fixture f = Setup();

        int skill = FirstSpellBelow(f.Actor);

        f.Actor.SetLearned(skill, 40);

        string text = f.Run("spells");

        Assert.Contains(SkillTable.NameOf(skill).ToString(), text, StringComparison.Ordinal);
        Assert.Contains("mana", text, StringComparison.Ordinal);
        Assert.Contains("Level ", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Spells_MarksASpellLearnedAheadOfTheLevel()
    {
        Fixture f = Setup();

        int skill = FirstSpellAbove(f.Actor);

        f.Actor.SetLearned(skill, 40);

        string text = f.Run("spells");

        Assert.Contains(SkillTable.NameOf(skill).ToString(), text, StringComparison.Ordinal);
        Assert.Contains("n/a", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Spells_APlayerWithNoSpellAtAll_SaysSo()
    {
        Fixture f = Setup();

        f.Actor.Class = 3;

        Assert.Contains("You know no spells.", f.Run("spells"), StringComparison.Ordinal);
    }

    [Fact]
    public void Socials_ListsTheLoadedSocialsSixToARow()
    {
        Fixture f = Setup();

        for (int index = 0; index < 7; index++)
        {
            f.World.AddSocial(new SocialData { Name = "social" + index });
        }

        string text = f.Run("socials");

        Assert.Contains("social0", text, StringComparison.Ordinal);
        Assert.Contains("social6", text, StringComparison.Ordinal);
        Assert.Equal(2, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    /// <summary>Finds a spell the character's class learns at or below their level.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns>The skill slot.</returns>
    private static int FirstSpellBelow(Character character)
    {
        for (int skill = 1; skill < SkillTable.Count; skill++)
        {
            if (SkillTable.IsSpell(skill) && SkillTable.LevelOf(skill, character.Class) <= character.Level)
            {
                return skill;
            }
        }

        throw new InvalidOperationException("The class learns no spell at this level.");
    }

    /// <summary>Finds a spell the character's class learns above their level.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns>The skill slot.</returns>
    private static int FirstSpellAbove(Character character)
    {
        for (int skill = 1; skill < SkillTable.Count; skill++)
        {
            int level = SkillTable.LevelOf(skill, character.Class);

            if (SkillTable.IsSpell(skill) && level > character.Level && level < Levels.Hero)
            {
                return skill;
            }
        }

        throw new InvalidOperationException("The class learns no spell above this level.");
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Test Room"),
            CommandFixtures.CreateRoomData(3002, "The Far Room"));

        Room here = world.GetRoom(3001)!;
        Room there = world.GetRoom(3002)!;

        CommandFixtures.Link(here, Directions.North, there);

        // A mage at level twenty: the class learns its first spells well before that, so both the
        // ready and the ahead-of-level branches are reachable from the generated table.
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here, level: 20);

        actor.Class = 0;

        return new Fixture(world, actor, here, there);
    }

    private sealed class Fixture(MudWorld world, Character actor, Room here, Room there)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Room Here { get; } = here;

        public Room There { get; } = there;

        public RecordingSink Sink { get; } = new();

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
