using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ExperienceTests
{
    private static Character CreateCharacter(string raceName = "human", int classIndex = 3, int points = 0)
    {
        PlayerRace race = RaceTable.Lookup(raceName)!;

        return new Character(1, "Tester")
        {
            Race = race.Index,
            Class = classIndex,
            Level = 1,
            CreationPoints = points,
            PermStats = [.. race.StartingStats],
        };
    }

    [Fact]
    public void Cost_UsesTheFlatThousandBelowFortyPoints()
    {
        // A human warrior has a multiplier of 100.
        Character character = CreateCharacter(points: 0);

        Assert.Equal(1000, Experience.Cost(character));
    }

    [Fact]
    public void Cost_TreatsThirtyNinePointsAsFlatToo()
    {
        Assert.Equal(1000, Experience.Cost(CreateCharacter(points: 39)));
    }

    [Fact]
    public void Cost_StartsEscalatingAtFortyPoints()
    {
        // 40 points is the free tier: expl stays 1000 because the loop never runs.
        Assert.Equal(1000, Experience.Cost(CreateCharacter(points: 40)));
    }

    [Fact]
    public void Cost_AddsFiveHundredForTheFirstTenExtraPoints()
    {
        Character character = CreateCharacter(points: 50);

        // Points 50 - 40 = 10, which the loop consumes: 1000 + 500 = 1500.
        Assert.Equal(1500, Experience.Cost(character));
    }

    [Fact]
    public void Cost_DoublesTheIncrementForTheSecondStep()
    {
        // 60 points: one full step (500), then the inner step (500, increment 1000).
        Assert.Equal(2000, Experience.Cost(CreateCharacter(points: 60)));
    }

    [Fact]
    public void Cost_AppliesTheRemainderInsideTheStep()
    {
        // 65 points: 1000 + 500 + 500 = 2000, then 5 points * 1000 / 10 = 500.
        Assert.Equal(2500, Experience.Cost(CreateCharacter(points: 65)));
    }

    [Fact]
    public void Cost_AppliesTheRaceAndClassMultiplierLast()
    {
        // An elf mage has a multiplier of 100, an elf warrior 120.
        Character elfMage = CreateCharacter("elf", 0);
        Character elfWarrior = CreateCharacter("elf", 3);

        Assert.Equal(1000, Experience.Cost(elfMage));
        Assert.Equal(1200, Experience.Cost(elfWarrior));
    }

    [Fact]
    public void Cost_ClampsAnImpossiblePointTotal()
    {
        // A corrupt document, or an argument that already wrapped, must not spin the doubling
        // staircase or overflow its increment.
        long ceiling = Experience.CostAt(CreateCharacter(), Experience.MaximumPoints);

        Assert.Equal(ceiling, Experience.CostAt(CreateCharacter(), int.MaxValue));
        Assert.True(ceiling > 0);
        Assert.Equal(1000, Experience.CostAt(CreateCharacter(), int.MinValue));
    }

    [Fact]
    public void Cost_IsAThousandForAMobile()
    {
        Character mobile = new(1, "guard city") { Act = Core.Flags.ActFlags.IsNpc };

        Assert.Equal(1000, Experience.Cost(mobile));
    }

    [Fact]
    public void NextLevelThreshold_MultipliesByTheNextLevel()
    {
        Character character = CreateCharacter();
        character.Level = 4;

        Assert.Equal(5000, Experience.NextLevelThreshold(character));
    }

    [Fact]
    public void Grant_RaisesALevelWhenTheThresholdIsMet()
    {
        Character character = CreateCharacter();
        character.Experience = 0;

        ExperienceGrant grant = Experience.Grant(character, 2000, new Random(1));

        Assert.True(grant.LeveledUp);
        Assert.Equal(2, character.Level);
        Assert.Single(grant.Gained);
        Assert.Equal(character.Vitals.MaxHit, 100 + grant.Gained[0].HitPoints);
    }

    [Fact]
    public void Grant_DoesNotLevelBelowTheThreshold()
    {
        Character character = CreateCharacter();

        ExperienceGrant grant = Experience.Grant(character, 1999, new Random(1));

        Assert.False(grant.LeveledUp);
        Assert.Equal(1, character.Level);
        Assert.Equal(1999, character.Experience);
    }

    [Fact]
    public void Grant_RaisesSeveralLevelsFromOneLargeGain()
    {
        Character character = CreateCharacter();

        // The threshold for level N is cost * (N + 1), so 6000 experience clears
        // 2000, 3000, 4000, 5000, and 6000 and stops at level 6.
        ExperienceGrant grant = Experience.Grant(character, 6000, new Random(2));

        Assert.Equal(6, character.Level);
        Assert.Equal(5, grant.Gained.Count);
        Assert.Equal(6000, grant.Experience);
    }

    [Fact]
    public void Grant_FloorsExperienceAtOneLevelsCost()
    {
        Character character = CreateCharacter();
        character.Level = 5;
        character.Experience = 1200;

        ExperienceGrant grant = Experience.Grant(character, -5000, new Random(3));

        Assert.Equal(1000, grant.Experience);
        Assert.Equal(1000, character.Experience);
        Assert.Equal(5, character.Level);
    }

    [Fact]
    public void Grant_StopsAtTheHeroBoundary()
    {
        Character character = CreateCharacter();
        character.Level = Levels.Hero;
        character.Experience = 10_000_000;

        ExperienceGrant grant = Experience.Grant(character, 10_000_000, new Random(4));

        Assert.False(grant.LeveledUp);
        Assert.Equal(Levels.Hero, character.Level);
    }

    [Fact]
    public void Grant_IgnoresAMobile()
    {
        Character mobile = new(1, "guard city")
        {
            Act = Core.Flags.ActFlags.IsNpc,
            Level = 1,
            Experience = 0,
        };

        ExperienceGrant grant = Experience.Grant(mobile, 1_000_000, new Random(5));

        Assert.False(grant.LeveledUp);
        Assert.Equal(1, mobile.Level);
        Assert.Equal(0, mobile.Experience);
    }

    [Fact]
    public void Grant_IsReproducibleForASeededGenerator()
    {
        Character first = CreateCharacter();
        Character second = CreateCharacter();

        first.PermStats = [16, 13, 13, 14, 15];
        second.PermStats = [16, 13, 13, 14, 15];

        ExperienceGrant a = Experience.Grant(first, 6000, new Random(42));
        ExperienceGrant b = Experience.Grant(second, 6000, new Random(42));

        Assert.Equal(a.Gained, b.Gained);
        Assert.Equal(a.Experience, b.Experience);
    }
}
