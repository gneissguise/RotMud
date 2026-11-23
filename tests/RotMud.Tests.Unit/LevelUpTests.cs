using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LevelUpTests
{
    private static Character CreateWarrior()
    {
        Character character = new(1, "Tester")
        {
            Race = RaceTable.Lookup("human")!.Index,
            Class = 3,
            Level = 1,
            PermStats = [13, 13, 13, 13, 13],
        };

        return character;
    }

    [Fact]
    public void Apply_RebuildsTheArmourOfAClanPiece()
    {
        Character character = CreateWarrior();
        character.Clan = 1;
        character.Level = 5;
        character.ArmorClass = [0, 0, 0, 0];

        GameObject armor = GameObject.FromPrototype(new ObjectData
        {
            Vnum = 3300,
            Name = "plate mail",
            ShortDescription = "a suit of plate",
            Description = "A suit of plate lies here.",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            Clan = 1,
            Value = [0, 0, 0, 0, 0],
        });

        character.AddCarried(armor);
        Assert.True(character.Wear(armor, WearSlots.Body));

        // apply_ac gives a clan piece five points a slot plus one every six levels, so at level
        // five the four slots hold five, five, five, and nothing for exotic.
        Assert.Equal([-5, -5, -5, 0], character.ArmorClass);

        character.Level = 6;
        LevelUp.Apply(character, new Random(1));

        Assert.Equal([-6, -6, -6, -1], character.ArmorClass);
    }

    [Fact]
    public void Apply_LeavesOrdinaryArmourAlone()
    {
        Character character = CreateWarrior();
        character.Level = 5;
        character.ArmorClass = [0, 0, 0, 0];

        GameObject armor = GameObject.FromPrototype(new ObjectData
        {
            Vnum = 3301,
            Name = "vest leather",
            ShortDescription = "a leather vest",
            Description = "A leather vest lies here.",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            Value = [2, 2, 2, 2, 0],
        });

        character.AddCarried(armor);
        Assert.True(character.Wear(armor, WearSlots.Body));

        // A body covering counts triple, so the four slots start at minus six.
        Assert.Equal([-6, -6, -6, -6], character.ArmorClass);

        character.Level = 6;
        LevelUp.Apply(character, new Random(1));

        Assert.Equal([-6, -6, -6, -6], character.ArmorClass);
    }

    [Fact]
    public void Compute_IsDeterministicForASeededGenerator()
    {
        Character first = CreateWarrior();
        Character second = CreateWarrior();

        LevelGain a = LevelUp.Compute(first, new Random(1234));
        LevelGain b = LevelUp.Compute(second, new Random(1234));

        Assert.Equal(a, b);
    }

    [Fact]
    public void Compute_AppliesTheNineTenthsAndSevenQuartersMultipliers()
    {
        // Warrior hit dice are 13 to 18 and constitution 13 adds nothing, so every
        // roll lands between (13 * 9 / 10 * 7 / 4) = 19 and (18 * 9 / 10 * 7 / 4) = 28.
        Character character = CreateWarrior();
        Random random = new(7);

        for (int attempt = 0; attempt < 50; attempt++)
        {
            LevelGain gain = LevelUp.Compute(character, random);

            Assert.InRange(gain.HitPoints, 19, 28);
            Assert.True(gain.Mana >= 4);
            Assert.True(gain.Movement >= 12);
        }
    }

    [Fact]
    public void Compute_DividesManaByThreeForNonManaClasses()
    {
        // A warrior's raw mana is divided by three before the multipliers, which keeps
        // the result below what a mage of the same attributes can roll.
        Character warrior = CreateWarrior();
        Character mage = CreateWarrior();
        mage.Class = 0;

        Random warriorRandom = new(9);
        Random mageRandom = new(9);
        bool mageExceededWarrior = false;

        for (int attempt = 0; attempt < 40; attempt++)
        {
            LevelGain warriorGain = LevelUp.Compute(warrior, warriorRandom);
            LevelGain mageGain = LevelUp.Compute(mage, mageRandom);

            Assert.InRange(warriorGain.Mana, 4, 15);
            mageExceededWarrior |= mageGain.Mana > warriorGain.Mana;
        }

        Assert.True(mageExceededWarrior, "A mana class should out-gain a warrior on mana.");
    }

    [Fact]
    public void Compute_FloorsManaAndMovement()
    {
        // The weakest race and class still roll a positive hit die, but the mana and
        // movement formulas collapse to zero before the multipliers and hit their
        // floors of four and twelve. A warrior is chosen because a mana class skips the
        // division by three.
        Character weak = new(1, "Tester")
        {
            Race = RaceTable.Lookup("heucuva")!.Index,
            Class = 3,
            Level = 1,
            PermStats = [3, 3, 3, 3, 3],
        };

        for (int attempt = 0; attempt < 20; attempt++)
        {
            LevelGain gain = LevelUp.Compute(weak, new Random(attempt));

            Assert.True(gain.HitPoints >= 4);
            Assert.Equal(4, gain.Mana);
            Assert.Equal(12, gain.Movement);
        }
    }

    [Fact]
    public void Apply_RaisesTheMaximumsAndLeavesCurrentValuesAlone()
    {
        Character character = CreateWarrior();
        character.Vitals.MaxHit = 100;
        character.Vitals.Hit = 60;
        character.Vitals.MaxMana = 100;
        character.Vitals.Mana = 40;
        character.Vitals.MaxMove = 100;
        character.Vitals.Move = 55;

        LevelGain gain = LevelUp.Apply(character, new Random(5));

        Assert.Equal(100 + gain.HitPoints, character.Vitals.MaxHit);
        Assert.Equal(60, character.Vitals.Hit);
        Assert.Equal(100 + gain.Mana, character.Vitals.MaxMana);
        Assert.Equal(40, character.Vitals.Mana);
        Assert.Equal(100 + gain.Movement, character.Vitals.MaxMove);
        Assert.Equal(55, character.Vitals.Move);
    }

    [Fact]
    public void Apply_ClampsAtTheShortMaximum()
    {
        Character character = CreateWarrior();
        character.Vitals.MaxHit = short.MaxValue;

        LevelGain gain = LevelUp.Apply(character, new Random(5));

        Assert.Equal(short.MaxValue, character.Vitals.MaxHit);
        Assert.True(gain.HitPoints > 0);
    }

    [Fact]
    public void PracticesPerLevel_FollowsTheWisdomTable()
    {
        Character character = CreateWarrior();

        character.PermStats[Stats.Wisdom] = 14;
        Assert.Equal(1, LevelUp.PracticesPerLevel(character));

        character.PermStats[Stats.Wisdom] = 15;
        Assert.Equal(2, LevelUp.PracticesPerLevel(character));

        // A human warrior's wisdom ceiling is 23, which is worth four practices.
        character.PermStats[Stats.Wisdom] = 25;
        Assert.Equal(4, LevelUp.PracticesPerLevel(character));
    }
}
