using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CharacterStatsTests
{
    private static Character CreatePlayer(string name, int race, int @class) =>
        new(1, name)
        {
            Race = race,
            Class = @class,
            Level = 1,
            PermStats = [13, 13, 13, 13, 13],
        };

    private static GameObject Item(int weight) =>
        GameObject.FromPrototype(new ObjectData
        {
            Vnum = 3301,
            Name = "item",
            ShortDescription = "an item",
            Description = "An item lies here.",
            Weight = weight,
        });

    [Fact]
    public void NewCharacter_StartsWithThirteenInEveryAttribute()
    {
        Character character = new(1, "Tester");

        Assert.Equal(Stats.Count, character.PermStats.Length);
        Assert.All(character.PermStats, value => Assert.Equal(Stats.Default, value));
        Assert.All(character.ModStats, value => Assert.Equal(0, value));
    }

    [Fact]
    public void GetCurrentStat_AddsTheModifier()
    {
        Character character = CreatePlayer("Tester", RaceTable.Lookup("human")!.Index, 0);
        character.ModStats[Stats.Strength] = 3;

        Assert.Equal(16, character.GetCurrentStat(Stats.Strength));
    }

    [Fact]
    public void GetCurrentStat_ClampsToTheRaceCeiling()
    {
        // Human maximum strength is 18, so a warrior's ceiling is 18 + 4 + 2 + 1 and
        // wisdom caps at 18 + 4 + 1.
        Character character = CreatePlayer("Tester", RaceTable.Lookup("human")!.Index, 3);
        character.PermStats = [40, 40, 40, 40, 40];

        Assert.Equal(Stats.Maximum, character.GetCurrentStat(Stats.Strength));
        Assert.Equal(23, character.GetCurrentStat(Stats.Wisdom));
    }

    [Fact]
    public void GetCurrentStat_AppliesThePrimeBonusBelowTheCap()
    {
        // Gnome maximum wisdom is 19, so a cleric's ceiling is 19 + 4 + 2 = 25 and a
        // mage's, without the prime, is 23.
        int gnome = RaceTable.Lookup("gnome")!.Index;
        Character cleric = CreatePlayer("Tester", gnome, 1);
        cleric.PermStats = [13, 13, 40, 13, 13];

        Character mage = CreatePlayer("Tester", gnome, 0);
        mage.PermStats = [13, 13, 40, 13, 13];

        Assert.Equal(25, cleric.GetCurrentStat(Stats.Wisdom));
        Assert.Equal(23, mage.GetCurrentStat(Stats.Wisdom));
    }

    [Fact]
    public void GetCurrentStat_NeverDropsBelowThree()
    {
        Character character = CreatePlayer("Tester", RaceTable.Lookup("human")!.Index, 0);
        character.PermStats[Stats.Strength] = 1;
        character.ModStats[Stats.Strength] = -10;

        Assert.Equal(Stats.Minimum, character.GetCurrentStat(Stats.Strength));
    }

    [Fact]
    public void GetCurrentStat_GivesMobilesTheFullCeiling()
    {
        Character mobile = new(1, "guard city")
        {
            Act = Core.Flags.ActFlags.IsNpc,
            PermStats = [40, 40, 40, 40, 40],
        };

        Assert.Equal(Stats.Maximum, mobile.GetCurrentStat(Stats.Constitution));
    }

    [Fact]
    public void GetCurrentStat_GivesImmortalsTheFullCeiling()
    {
        Character immortal = CreatePlayer("Tester", RaceTable.Lookup("human")!.Index, 0);
        immortal.Level = Levels.Immortal + 1;
        immortal.PermStats = [40, 40, 40, 40, 40];

        Assert.Equal(Stats.Maximum, immortal.GetCurrentStat(Stats.Strength));
    }

    [Fact]
    public void GetCurrentStat_RejectsAnOutOfRangeIndex()
    {
        Character character = CreatePlayer("Tester", RaceTable.Lookup("human")!.Index, 0);

        Assert.Equal(Stats.Minimum, character.GetCurrentStat(Stats.Count));
        Assert.Equal(Stats.Minimum, character.GetCurrentStat(-1));
    }

    [Fact]
    public void GetCurrentStat_TracksAClassChangeAgainstTheCachedCeiling()
    {
        // Gnome strength tops out at 16, so a warrior ceilings at 16 + 4 + 2 and a mage at 16 + 4.
        int gnome = RaceTable.Lookup("gnome")!.Index;
        Character character = CreatePlayer("Tester", gnome, 3);
        character.PermStats = [30, 30, 30, 30, 30];

        Assert.Equal(22, character.GetCurrentStat(Stats.Strength));

        character.Class = 0;

        Assert.Equal(20, character.GetCurrentStat(Stats.Strength));
    }

    [Fact]
    public void GetCurrentStat_TracksALevelChangeAgainstTheCachedCeiling()
    {
        // Gnome dexterity tops out at 15, so a mortal mage ceilings at 19 and an immortal at 25.
        int gnome = RaceTable.Lookup("gnome")!.Index;
        Character character = CreatePlayer("Tester", gnome, 0);
        character.PermStats = [30, 30, 30, 30, 30];

        Assert.Equal(19, character.GetCurrentStat(Stats.Dexterity));

        character.Level = Levels.Immortal + 1;

        Assert.Equal(Stats.Maximum, character.GetCurrentStat(Stats.Dexterity));
    }

    [Fact]
    public void CheckCarry_ReportsTheSlotCountBeforeTheWeight()
    {
        Character character = CreatePlayer("Tester", RaceTable.Lookup("human")!.Index, 0);
        GameObject item = Item(weight: 1);

        Assert.Equal(CarryLimit.None, character.CheckCarry(item));
        Assert.Equal(CarryLimit.Count, character.CheckCarry(item, 1000));
    }

    [Fact]
    public void CheckCarry_ReportsTheWeightWhenTheSlotsFit()
    {
        Character character = CreatePlayer("Tester", RaceTable.Lookup("human")!.Index, 0);
        GameObject item = Item(character.CarryCapacityWeight + 1);

        Assert.Equal(CarryLimit.Weight, character.CheckCarry(item));
    }
}
