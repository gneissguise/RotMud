using RotMud.Commands.Interp;
using RotMud.Commands.Progression;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// The raise and gain lines of <c>gain_exp</c>: one line pair per level, the running totals on
/// the right of each slash, silence when nothing was gained, and the queued save.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LevelUpsTests
{
    [Fact]
    public void Announce_SaysNothingWhenNoLevelWasGained()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup();

        LevelUps.Announce(context, ch, new ExperienceGrant([], ch.Experience));

        Assert.Equal("", sink.TextFor(ch));
        Assert.Empty(sink.SavedCharacters);
    }

    [Fact]
    public void Announce_WritesTheRaiseLineAndTheGainLineOnOneLine()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup();

        LevelGain gain = new(HitPoints: 10, Mana: 5, Movement: 20, Practice: 2);

        // The maxima as they stand after the level, which is what the character holds by the
        // time the message is written.
        ch.Vitals.MaxHit = 110;
        ch.Vitals.MaxMana = 55;
        ch.Vitals.MaxMove = 60;
        ch.Practice = 12;

        LevelUps.Announce(context, ch, new ExperienceGrant([gain], ch.Experience));

        Assert.Equal(
            "You raise a level!!  Your gain is: 10/110 hp, 5/55 m, 20/60 mv 2/12 prac.\n",
            sink.TextFor(ch));
    }

    [Fact]
    public void Announce_ReplaysTheTotalsOneLevelAtATime()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup();

        // Maxima as they stand after both levels: 100+10+12, 50+5+6, 40+20+22, 10+2+3.
        ch.Vitals.MaxHit = 122;
        ch.Vitals.MaxMana = 61;
        ch.Vitals.MaxMove = 82;
        ch.Practice = 15;

        LevelUps.Announce(
            context,
            ch,
            new ExperienceGrant(
                [
                    new LevelGain(HitPoints: 10, Mana: 5, Movement: 20, Practice: 2),
                    new LevelGain(HitPoints: 12, Mana: 6, Movement: 22, Practice: 3),
                ],
                ch.Experience));

        Assert.Equal(
            "You raise a level!!  Your gain is: 10/110 hp, 5/55 m, 20/60 mv 2/12 prac.\n"
            + "You raise a level!!  Your gain is: 12/122 hp, 6/61 m, 22/82 mv 3/15 prac.\n",
            sink.TextFor(ch));
    }

    [Fact]
    public void Announce_QueuesOneSaveForTheWholeBatch()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup();

        ch.Vitals.MaxHit = 122;
        ch.Vitals.MaxMana = 61;
        ch.Vitals.MaxMove = 82;
        ch.Practice = 15;

        LevelUps.Announce(
            context,
            ch,
            new ExperienceGrant(
                [
                    new LevelGain(HitPoints: 10, Mana: 5, Movement: 20, Practice: 2),
                    new LevelGain(HitPoints: 12, Mana: 6, Movement: 22, Practice: 3),
                ],
                ch.Experience));

        Assert.Same(ch, Assert.Single(sink.SavedCharacters));
    }

    [Fact]
    public void GainLine_MatchesTheSourceFormat()
    {
        Assert.Equal(
            "Your gain is: 3/120 hp, 4/70 m, 12/90 mv 1/8 prac.",
            LevelUps.GainLine(
                new LevelGain(HitPoints: 3, Mana: 4, Movement: 12, Practice: 1),
                maxHit: 120,
                maxMana: 70,
                maxMove: 90,
                practice: 8));
    }

    [Fact]
    public void Announce_FiresWhenASkillImprovementCrossesTheLevel()
    {
        (CommandContext context, Character ch, RecordingSink sink) = Setup();

        ch.Class = 3;
        ch.SetLearned(CombatSkills.Bash, 10);
        ch.Experience = Experience.NextLevelThreshold(ch) - 1;

        int level = ch.Level;

        Assert.True(SkillImprove.Check(context, ch, CombatSkills.Bash, true, multiplier: 1));

        Assert.Equal(level + 1, ch.Level);
        Assert.Contains(LevelUps.Raised, sink.TextFor(ch));
        Assert.Contains("Your gain is:", sink.TextFor(ch));
        Assert.Same(ch, Assert.Single(sink.SavedCharacters));
    }

    private static (CommandContext Context, Character Character, RecordingSink Sink) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", world.GetRoom(3001)!, level: 10);
        RecordingSink sink = new();

        return (new CommandContext(ch, world, sink, new ScriptedRandom(0)), ch, sink);
    }
}
