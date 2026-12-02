using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// The three <c>*_gain</c> functions and <c>gain_condition</c>, ported from
/// <c>rot14-src/src/update.c</c>. Every figure is worked out by hand from the source, with a room
/// rate of 100 so that the ninetieths scaling is close to, but not exactly, neutral.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class RegenerationTests
{
    [Fact]
    public void HitGain_MobileScalesByPosition()
    {
        (MudWorld world, Character subject, Room room) = Mobile(level: 10);

        subject.Position = Positions.Standing;
        Assert.Equal(7, Regeneration.HitGain(subject, new ScriptedRandom(1)));

        subject.Position = Positions.Resting;
        Assert.Equal(16, Regeneration.HitGain(subject, new ScriptedRandom(1)));

        subject.Position = Positions.Sleeping;
        Assert.Equal(24, Regeneration.HitGain(subject, new ScriptedRandom(1)));

        subject.Position = Positions.Fighting;
        Assert.Equal(5, Regeneration.HitGain(subject, new ScriptedRandom(1)));

    }

    [Fact]
    public void HitGain_MobileWithRegenerationDoublesTheBaseBeforeThePosition()
    {
        (MudWorld world, Character subject, Room _) = Mobile(level: 10);

        subject.AffectedBy |= AffectedBy.Regeneration;
        subject.Position = Positions.Sleeping;

        // 3 * (2 * 15) / 2 = 45, then 45 * 100 / 90 = 50.
        Assert.Equal(50, Regeneration.HitGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void HitGain_ScalesWithTheRoomHealRate()
    {
        (MudWorld world, Character subject, Room room) = Mobile(level: 10, healRate: 45);

        subject.Position = Positions.Resting;

        // 15 * 45 / 90 = 7.
        Assert.Equal(7, Regeneration.HitGain(subject, new ScriptedRandom(1)));
        Assert.Equal(45, room.Prototype.HealRate);
    }

    [Fact]
    public void HitGain_DividesForPoisonPlagueAndHaste()
    {
        (MudWorld world, Character subject, Room _) = Mobile(level: 10);

        subject.Position = Positions.Resting;

        subject.AffectedBy |= AffectedBy.Poison;
        Assert.Equal(4, Regeneration.HitGain(subject, new ScriptedRandom(1)));

        subject.AffectedBy = AffectedBy.Plague;
        Assert.Equal(2, Regeneration.HitGain(subject, new ScriptedRandom(1)));

        subject.AffectedBy = AffectedBy.Haste;
        Assert.Equal(8, Regeneration.HitGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void HitGain_DividesByTheFurnitureRate()
    {
        (MudWorld world, Character subject, Room room) = Mobile(level: 10);

        subject.Position = Positions.Resting;

        GameObject bed = Furniture(world, rate: 45);
        subject.On = bed;

        // 15 * 100 / 90 = 16, then 16 * 45 / 90 = 8.
        Assert.Equal(8, Regeneration.HitGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void HitGain_IgnoresAFurnitureValueOnAnObjectThatIsNotFurniture()
    {
        (MudWorld world, Character subject, Room room) = Mobile(level: 10);

        subject.Position = Positions.Resting;

        GameObject rock = new(new ObjectData
        {
            Vnum = 3200,
            Name = "rock",
            ShortDescription = "a rock",
            Description = "",
            ItemType = ItemTypes.Trash,
            Value = [0, 0, 0, 1, 1],
        });

        subject.On = rock;

        Assert.Equal(16, Regeneration.HitGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void HitGain_CapsAtTheMissingHitPoints()
    {
        (MudWorld world, Character subject, Room _) = Mobile(level: 10);

        subject.Position = Positions.Standing;
        subject.Vitals.MaxHit = 100;
        subject.Vitals.Hit = 99;

        Assert.Equal(1, Regeneration.HitGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void HitGain_ReturnsZeroWithoutARoom()
    {
        (MudWorld world, Character subject, Room room) = Mobile(level: 10);

        room.RemoveCharacter(subject);

        Assert.Null(subject.InRoom);
        Assert.Equal(0, Regeneration.HitGain(subject, new ScriptedRandom(1)));
        Assert.Equal(0, Regeneration.ManaGain(subject, new ScriptedRandom(1)));
        Assert.Equal(0, Regeneration.MoveGain(subject));
    }

    [Fact]
    public void HitGain_PlayerIsHalvedByHungerAndAgainByThirst()
    {
        (MudWorld world, Character subject, Room _) = Player();

        // A level 1 mage standing: 8 base, then a quarter for the standing position.
        Assert.Equal(2, Regeneration.HitGain(subject, new ScriptedRandom(1)));

        subject.Conditions[Conditions.Hunger] = 0;
        Assert.Equal(1, Regeneration.HitGain(subject, new ScriptedRandom(1)));

        subject.Conditions[Conditions.Thirst] = 0;
        Assert.Equal(0, Regeneration.HitGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void HitGain_PlayerFastHealingRollAddsASliceOfItself()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.SetLearned(RegenSkills.FastHealing, 100);
        subject.Position = Positions.Resting;

        // 8 base halved by resting is 4, and a scripted 19 adds 19% of it.
        Assert.Equal(4, Regeneration.HitGain(subject, new ScriptedRandom(0)));

        // The same roll at 19 percent adds 19 * 4 / 100 = 0, so compare the unrounded path
        // through sleeping instead: 8 * 119 / 100 = 9, then 9 * 100 / 90 = 10.
        subject.Position = Positions.Sleeping;
        Assert.Equal(10, Regeneration.HitGain(subject, new ScriptedRandom(19)));
    }

    [Fact]
    public void ManaGain_PlayerUsesWisdomAndIntelligenceByPosition()
    {
        (MudWorld world, Character subject, Room _) = Player();

        // (13 + 13 + 1) / 3 * 2 = 18.
        subject.Position = Positions.Sleeping;
        Assert.Equal(20, Regeneration.ManaGain(subject, new ScriptedRandom(1)));

        subject.Position = Positions.Resting;
        Assert.Equal(10, Regeneration.ManaGain(subject, new ScriptedRandom(1)));

        subject.Position = Positions.Standing;
        Assert.Equal(4, Regeneration.ManaGain(subject, new ScriptedRandom(1)));

        subject.Position = Positions.Fighting;
        Assert.Equal(3, Regeneration.ManaGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void ManaGain_HalvesForAClassThatDoesNotGainMana()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.Class = 3;
        Assert.False(ClassTable.GainsMana(3));

        subject.Position = Positions.Sleeping;

        // 18 halved is 9, then 9 * 100 / 90 = 10.
        Assert.Equal(10, Regeneration.ManaGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void ManaGain_MobileMatchesHitGainWithoutTheRegenerationDouble()
    {
        (MudWorld world, Character subject, Room _) = Mobile(level: 10);

        subject.AffectedBy |= AffectedBy.Regeneration;
        subject.Position = Positions.Resting;

        Assert.Equal(16, Regeneration.ManaGain(subject, new ScriptedRandom(1)));
    }

    [Fact]
    public void MoveGain_PlayerHasAFifteenPointFloor()
    {
        (MudWorld world, Character subject, Room _) = Player();

        Assert.Equal(16, Regeneration.MoveGain(subject));

        // Thirsty halves the fifteen point floor to seven, then the rate takes it down again.
        subject.Conditions[Conditions.Thirst] = 0;
        Assert.Equal(7, Regeneration.MoveGain(subject));
    }

    [Fact]
    public void MoveGain_AddsDexterityWhileSleepingOrResting()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.Position = Positions.Sleeping;
        Assert.Equal(31, Regeneration.MoveGain(subject));

        subject.Position = Positions.Resting;
        Assert.Equal(23, Regeneration.MoveGain(subject));
    }

    [Fact]
    public void MoveGain_MobileIsItsLevel()
    {
        (MudWorld world, Character subject, Room _) = Mobile(level: 10);

        Assert.Equal(11, Regeneration.MoveGain(subject));
    }

    [Fact]
    public void GainCondition_ClampsToTheDayLongCeiling()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.Conditions[Conditions.Full] = 47;

        Assert.False(Regeneration.GainCondition(subject, Conditions.Full, 5));
        Assert.Equal(Conditions.Maximum, subject.Conditions[Conditions.Full]);
    }

    [Fact]
    public void GainCondition_AnnouncesHungerTheTickItReachesZero()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.Conditions[Conditions.Hunger] = 1;

        Assert.True(Regeneration.GainCondition(subject, Conditions.Hunger, -1));
        Assert.Equal(0, subject.Conditions[Conditions.Hunger]);

        // Staying at zero keeps announcing, exactly as the source does.
        Assert.True(Regeneration.GainCondition(subject, Conditions.Hunger, -1));
        Assert.Equal(Conditions.Minimum, subject.Conditions[Conditions.Hunger]);
    }

    [Fact]
    public void GainCondition_AnnouncesSobrietyOnlyWhenTheCharacterWasDrunk()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.Conditions[Conditions.Drunk] = 1;
        Assert.True(Regeneration.GainCondition(subject, Conditions.Drunk, -1));

        Assert.False(Regeneration.GainCondition(subject, Conditions.Drunk, -1));
        Assert.Equal(0, subject.Conditions[Conditions.Drunk]);
    }

    [Fact]
    public void GainCondition_DoesNothingForANoOpChange()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.Conditions[Conditions.Hunger] = 0;

        Assert.False(Regeneration.GainCondition(subject, Conditions.Hunger, 0));
    }

    [Fact]
    public void GainCondition_HonoursTheFrozenMinusOneCounter()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.Conditions[Conditions.Full] = -1;

        Assert.False(Regeneration.GainCondition(subject, Conditions.Full, -2));
        Assert.Equal(-1, subject.Conditions[Conditions.Full]);
    }

    [Fact]
    public void GainCondition_SkipsMobiles()
    {
        (MudWorld world, Character subject, Room _) = Mobile(level: 10);

        subject.Conditions[Conditions.Hunger] = 1;

        Assert.False(Regeneration.GainCondition(subject, Conditions.Hunger, -1));
        Assert.Equal(1, subject.Conditions[Conditions.Hunger]);
    }

    [Fact]
    public void GainCondition_SkipsImmortals()
    {
        (MudWorld world, Character subject, Room _) = Player(level: Levels.Immortal);

        subject.Conditions[Conditions.Hunger] = 1;

        Assert.False(Regeneration.GainCondition(subject, Conditions.Hunger, -1));
        Assert.Equal(1, subject.Conditions[Conditions.Hunger]);
    }

    [Fact]
    public void HitGain_ReportsTheFastHealingRollOnlyWhileHurt()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.SetLearned(RegenSkills.FastHealing, 100);

        Regeneration.HitGain(subject, new ScriptedRandom(0), out bool hurt);
        Assert.True(hurt);

        // The same roll against a full pool still came off, but there is nothing to learn from
        // a body that needed no healing.
        subject.Vitals.Hit = subject.Vitals.MaxHit;

        Regeneration.HitGain(subject, new ScriptedRandom(0), out bool full);
        Assert.False(full);
    }

    [Fact]
    public void ManaGain_ReportsTheMeditationRollOnlyWhileShort()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.SetLearned(RegenSkills.Meditation, 100);

        Regeneration.ManaGain(subject, new ScriptedRandom(0), out bool shortOfMana);
        Assert.True(shortOfMana);

        subject.Vitals.Mana = subject.Vitals.MaxMana;

        Regeneration.ManaGain(subject, new ScriptedRandom(0), out bool full);
        Assert.False(full);
    }

    [Fact]
    public void HitGain_ReportsNothingWhenTheRollMissesTheSkill()
    {
        (MudWorld world, Character subject, Room _) = Player();

        subject.SetLearned(RegenSkills.FastHealing, 20);

        Regeneration.HitGain(subject, new ScriptedRandom(50), out bool improved);
        Assert.False(improved);
    }

    private static (MudWorld World, Character Subject, Room Room) Mobile(int level, int healRate = 100)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, healRate: healRate));
        Room room = world.GetRoom(3001)!;
        Character subject = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        Grow(subject);
        subject.Level = level;

        return (world, subject, room);
    }

    private static (MudWorld World, Character Subject, Room Room) Player(int level = 1, int healRate = 100)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, healRate: healRate));
        Room room = world.GetRoom(3001)!;
        Character subject = CommandFixtures.CreatePlayer(world, "Hero", room, level);

        Grow(subject);

        return (world, subject, room);
    }

    /// <summary>Gives a character room to grow so a gain is never capped by the missing pool.</summary>
    /// <param name="subject">Character to widen.</param>
    private static void Grow(Character subject)
    {
        subject.Vitals.MaxHit = 500;
        subject.Vitals.Hit = 100;
        subject.Vitals.MaxMana = 500;
        subject.Vitals.Mana = 100;
        subject.Vitals.MaxMove = 500;
        subject.Vitals.Move = 100;
    }

    private static GameObject Furniture(MudWorld world, int rate)
    {
        GameObject bench = new(new ObjectData
        {
            Vnum = 3210,
            Name = "bench",
            ShortDescription = "a wooden bench",
            Description = "",
            ItemType = ItemTypes.Furniture,
            Value = [0, 0, 0, rate, 100],
        });

        world.AddGameObject(bench);
        return bench;
    }
}
