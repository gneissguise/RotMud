using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class TitleTableTests
{
    [Fact]
    public void Levels_CoversEveryLevel()
    {
        Assert.Equal(Levels.MaxLevel + 1, TitleTable.Levels);
    }

    [Fact]
    public void TitleOf_ReturnsTheLevelZeroTitleForEachSex()
    {
        // Level 0 holds the plain "Man" and "Woman" pair; level 1 is the first rank.
        Assert.Equal("Man", TitleTable.TitleOf(0, 0, female: false));
        Assert.Equal("Woman", TitleTable.TitleOf(0, 0, female: true));
        Assert.Equal("Novice of Magic", TitleTable.TitleOf(0, 1, female: false));
    }

    [Fact]
    public void TitleOf_ReturnsTheFinalTitleAtTheTopOfTheTable()
    {
        Assert.Equal("Supreme Deity", TitleTable.TitleOf(3, Levels.MaxLevel, female: false));
    }

    [Fact]
    public void TitleOf_KeepsTheSourceTypos()
    {
        // The druid table spells the top rank "Diety"; the port keeps the source text.
        Assert.Equal("Supreme Diety", TitleTable.TitleOf(5, Levels.MaxLevel, female: false));
        Assert.Equal("Supreme Deity", TitleTable.TitleOf(3, Levels.MaxLevel, female: false));
    }

    [Fact]
    public void TitleOf_EveryClassHasATitleAtEveryLevel()
    {
        for (int classIndex = 0; classIndex < ClassTable.Count; classIndex++)
        {
            for (int level = 0; level <= Levels.MaxLevel; level++)
            {
                Assert.False(string.IsNullOrEmpty(TitleTable.TitleOf(classIndex, level, female: false)));
                Assert.False(string.IsNullOrEmpty(TitleTable.TitleOf(classIndex, level, female: true)));
            }
        }
    }

    [Fact]
    public void TitleOf_RejectsAnUnknownClassOrLevel()
    {
        Assert.Equal("", TitleTable.TitleOf(-1, 1, female: false));
        Assert.Equal("", TitleTable.TitleOf(ClassTable.Count, 1, female: false));
        Assert.Equal("", TitleTable.TitleOf(0, -1, female: false));
        Assert.Equal("", TitleTable.TitleOf(0, TitleTable.Levels, female: false));
    }

    [Fact]
    public void TitleFor_FormatsTheStoredTitleWithALeadingSpace()
    {
        Character character = new(1, "Tester")
        {
            Class = 0,
            Level = 1,
            Sex = 1,
        };

        Assert.Equal(" the Novice of Magic", CharacterCreation.TitleFor(character));

        character.Sex = 2;
        Assert.Equal(" the Novice of Magic", CharacterCreation.TitleFor(character));

        character.Level = 0;
        character.Sex = 2;
        Assert.Equal(" the Woman", CharacterCreation.TitleFor(character));
    }

    [Fact]
    public void TitleFor_IgnoresAMobile()
    {
        Character mobile = new(1, "guard city") { Act = Core.Flags.ActFlags.IsNpc };

        Assert.Equal("", CharacterCreation.TitleFor(mobile));
    }

    [Fact]
    public void Finish_AppliesTheNewCharacterBonuses()
    {
        Character character = new(1, "Tester")
        {
            Race = RaceTable.Lookup("human")!.Index,
            Class = 3,
            Level = 44,
            CreationPoints = 0,
            PermStats = [13, 13, 13, 13, 13],
        };

        character.Vitals.MaxHit = 120;
        character.Vitals.Hit = 10;
        character.Vitals.MaxMana = 130;
        character.Vitals.Mana = 20;
        character.Vitals.MaxMove = 140;
        character.Vitals.Move = 30;

        CharacterCreation.Finish(character);

        // Warrior prime is strength.
        Assert.Equal(16, character.PermStats[Stats.Strength]);
        Assert.Equal(1, character.Level);
        Assert.Equal(Experience.Cost(character), character.Experience);
        Assert.Equal(120, character.Vitals.Hit);
        Assert.Equal(130, character.Vitals.Mana);
        Assert.Equal(140, character.Vitals.Move);
        Assert.Equal(CharacterCreation.StartingPractice, character.Practice);
        Assert.Equal(CharacterCreation.StartingTrain, character.Train);
        Assert.Equal(" the Swordpupil", character.Title);
    }
}
