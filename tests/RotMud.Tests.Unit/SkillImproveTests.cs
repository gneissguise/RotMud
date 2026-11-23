using RotMud.Commands.Interp;
using RotMud.Commands.Progression;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>check_improve</c>: the gate that decides whether a use is worth learning from, the two
/// improvement rolls, the experience award, and the guards that keep a mobile or an unlearned
/// skill silent.
/// </summary>
/// <remarks>
/// <c>bash</c> is the skill under test because class three learns it at level one with a rating
/// of two, so a fixture character can reach it without any other setup. The scripted generator
/// returns the same value for every draw, which is why the gate roll and the improvement roll
/// are chosen together: a small value passes the gate and also beats the improvement chance.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SkillImproveTests
{
    [Fact]
    public void Check_DoesNothingForAMobile()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "A guard", room);
        RecordingSink sink = new();
        CommandContext context = new(mobile, world, sink, new ScriptedRandom(0));

        mobile.SetLearned(CombatSkills.Bash, 10);

        Assert.False(Check(context, mobile));
        Assert.Equal(10, mobile.GetLearned(CombatSkills.Bash));
        Assert.Equal("", sink.TextFor(mobile));
    }

    [Fact]
    public void Check_DoesNothingWhenTheSkillIsNotLearned()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup(learned: 0);

        Assert.False(Check(context, ch));
        Assert.Equal(0, ch.GetLearned(CombatSkills.Bash));
        Assert.Equal("", sink.TextFor(ch));
    }

    [Fact]
    public void Check_DoesNothingWhenTheSkillIsAtMastery()
    {
        (CommandContext context, Character ch, _) = Setup(learned: 100);

        Assert.False(Check(context, ch));
        Assert.Equal(100, ch.GetLearned(CombatSkills.Bash));
    }

    [Fact]
    public void Check_DoesNothingBelowTheSkillLevel()
    {
        (CommandContext context, Character ch, _) = Setup(learned: 10, level: 1);

        ch.SetLearned(CombatSkills.Kick, 10);

        Assert.True(SkillTable.LevelOf(CombatSkills.Kick, ch.Class) > ch.Level);
        Assert.False(Check(context, ch, CombatSkills.Kick));
        Assert.Equal(10, ch.GetLearned(CombatSkills.Kick));
    }

    [Fact]
    public void Check_DoesNothingForAClassThatCannotUseTheSkill()
    {
        (CommandContext context, Character ch, _) = Setup(learned: 10, level: 50);

        ch.Class = 0;

        Assert.Equal(0, SkillTable.RatingOf(CombatSkills.Bash, 0));
        Assert.False(Check(context, ch));
        Assert.Equal(10, ch.GetLearned(CombatSkills.Bash));
    }

    [Fact]
    public void Check_IgnoresASkillOutsideTheTable()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup(learned: 10);

        // -1 is what get_weapon_skill answers for an exotic weapon, and the slot past the end is
        // a caller bug; both return before rolling.
        Assert.False(SkillImprove.Check(context, ch, -1, true, multiplier: 1));
        Assert.False(SkillImprove.Check(context, ch, SkillTable.Count, true, multiplier: 1));
        Assert.Equal("", sink.TextFor(ch));
    }

    [Fact]
    public void Check_DoesNothingWhenTheCoarseGateFails()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup(learned: 10, roll: 999);

        // A thousand on a thousand always loses the gate, whose ceiling is the level plus a
        // hundred or so.
        Assert.False(Check(context, ch));
        Assert.Equal(10, ch.GetLearned(CombatSkills.Bash));
        Assert.Equal("", sink.TextFor(ch));
    }

    [Fact]
    public void Check_ASuccessRaisesTheSkillByOne()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup(learned: 10);

        Assert.True(Check(context, ch));

        Assert.Equal(11, ch.GetLearned(CombatSkills.Bash));
        Assert.Contains("You have become better at bash!", sink.TextFor(ch));
    }

    [Fact]
    public void Check_ASuccessAwardsTwiceTheRatingInExperience()
    {
        (CommandContext context, Character ch, _) = Setup(learned: 10);

        // Just under the next level, so the award cannot cross it and the assertion is exact.
        ch.Experience = Experience.NextLevelThreshold(ch) - 25;
        long before = ch.Experience;
        int rating = SkillTable.RatingOf(CombatSkills.Bash, ch.Class);

        Assert.True(Check(context, ch));

        Assert.Equal(before + (SkillImprove.ExperiencePerRating * rating), ch.Experience);
    }

    [Fact]
    public void Check_AFailureRaisesTheSkillByAtLeastOne()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup(learned: 10);

        Assert.True(Check(context, ch, success: false));

        Assert.Equal(11, ch.GetLearned(CombatSkills.Bash));
        Assert.Contains(
            "You learn from your mistakes, and your bash skill improves.",
            sink.TextFor(ch));
    }

    [Fact]
    public void Check_AFailureDoesNotImproveANearlyMasteredSkill()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup(learned: 60, roll: 29);

        // The failure chance is the learned half, capped at thirty, and this roll is exactly
        // thirty.
        Assert.False(Check(context, ch, success: false));

        Assert.Equal(60, ch.GetLearned(CombatSkills.Bash));
        Assert.Equal("", sink.TextFor(ch));
    }

    [Fact]
    public void Check_ASuccessDoesNotImproveAtTheSuccessCeiling()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup(learned: 96, roll: 4);

        // The success chance is a hundred minus what is known, floored at five, and this roll
        // is exactly five.
        Assert.False(Check(context, ch));

        Assert.Equal(96, ch.GetLearned(CombatSkills.Bash));
        Assert.Equal("", sink.TextFor(ch));
    }

    [Fact]
    public void Check_WritesTheImprovementToTheCharacterWhoImproved()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup(learned: 10);
        Character other = CommandFixtures.CreatePlayer(context.World, "Watcher", ch.InRoom!, level: 10);

        Assert.True(SkillImprove.Check(context, ch, CombatSkills.Bash, true, multiplier: 1));

        Assert.Contains("You have become better at bash!", sink.TextFor(ch));
        Assert.Equal("", sink.TextFor(other));
    }

    [Fact]
    public void Bash_ImprovesTheSkillWhenItLands()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level: 10);
        Character victim = CommandFixtures.CreateMobile(world, "brute", "the brute", room);

        ch.Class = 3;
        ch.SetLearned(CombatSkills.Bash, 10);
        ch.SetLearned(CombatSkills.Dodge, 0);
        victim.Level = 10;
        victim.Vitals.MaxHit = 500;
        victim.Vitals.Hit = 500;
        ch.Vitals.MaxHit = 500;
        ch.Vitals.Hit = 500;

        ch.StartFighting(victim);
        victim.StartFighting(ch);

        RecordingSink sink = new();
        new RotMud.Commands.Combat.Fight(world, sink, new ScriptedRandom(0)).Bash(ch, default);

        Assert.Equal(11, ch.GetLearned(CombatSkills.Bash));
        Assert.Contains("You have become better at bash!", sink.TextFor(ch));
    }

    private static (CommandContext Context, Character Character, RecordingSink Sink) Setup(
        int learned,
        int level = 10,
        int roll = 0)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", world.GetRoom(3001)!, level);
        RecordingSink sink = new();

        ch.Class = 3;
        ch.SetLearned(CombatSkills.Bash, learned);

        return (new CommandContext(ch, world, sink, new ScriptedRandom(roll)), ch, sink);
    }

    private static bool Check(
        in CommandContext context,
        Character ch,
        int skill = -1,
        bool success = true) =>
        SkillImprove.Check(
            context,
            ch,
            skill >= 0 ? skill : CombatSkills.Bash,
            success,
            multiplier: 1);
}
