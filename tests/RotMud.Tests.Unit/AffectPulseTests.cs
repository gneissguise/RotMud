using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Commands.World;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit;

/// <summary>
/// The tick that ages affects: the countdown, the wear-off line, the once-only rule for a spell
/// with two affects, poison, and the slow death of a character who cannot get up.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AffectPulseTests
{
    [Fact]
    public void ExpireAffects_CountsDownAndRemovesAtZeroWithTheWearOffLine()
    {
        (MudWorld world, Character subject) = Setup();
        RecordingSink sink = new();

        AffectEngine.Add(subject, Armor(duration: 1));

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        // The first tick spends the last point of duration and says nothing.
        Assert.Single(subject.Affects);
        Assert.DoesNotContain("You feel less armored.", sink.TextFor(subject));

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Empty(subject.Affects);
        Assert.Contains("You feel less armored.", sink.TextFor(subject));
    }

    [Fact]
    public void ExpireAffects_NeverExpiresAPermanentAffect()
    {
        (MudWorld world, Character subject) = Setup();
        RecordingSink sink = new();

        AffectEngine.Add(subject, Armor(duration: -1));

        for (int tick = 0; tick < 5; tick++)
        {
            CharUpdate.Tick(world, sink, new ScriptedRandom(1));
        }

        Affect affect = Assert.Single(subject.Affects);
        Assert.Equal(-1, affect.Duration);
    }

    [Fact]
    public void ExpireAffects_AnnouncesOnceForASpellWithTwoAffects()
    {
        (MudWorld world, Character subject) = Setup();
        RecordingSink sink = new();

        int bless = SkillTable.Lookup("bless");

        AffectEngine.Add(subject, new Affect
        {
            Where = AffectWhere.Affects,
            Type = bless,
            Level = 10,
            Duration = 0,
            Location = ApplyLocations.HitRoll,
            Modifier = 1,
        });

        AffectEngine.Add(subject, new Affect
        {
            Where = AffectWhere.Affects,
            Type = bless,
            Level = 10,
            Duration = 0,
            Location = ApplyLocations.SavingSpell,
            Modifier = -1,
        });

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Empty(subject.Affects);
        Assert.Equal(1, CountOccurrences(sink.TextFor(subject), "You feel less righteous."));
    }

    [Fact]
    public void ExpireAffects_WeakensTheLevelOneTimeInFive()
    {
        (MudWorld world, Character subject) = Setup();
        RecordingSink sink = new();

        // A scripted zero makes the one-in-five fade roll succeed.
        AffectEngine.Add(subject, Armor(duration: 3, level: 12));

        CharUpdate.Tick(world, sink, new ScriptedRandom(0));

        Affect affect = Assert.Single(subject.Affects);
        Assert.Equal(11, affect.Level);
        Assert.Equal(2, affect.Duration);
    }

    [Fact]
    public void ApplyPoison_DamagesAPoisonedCharacterEveryTick()
    {
        (MudWorld world, Character subject) = Setup();
        RecordingSink sink = new();

        subject.AffectedBy |= AffectedBy.Poison;
        subject.Vitals.MaxHit = 100;
        subject.Vitals.Hit = 100;

        AffectEngine.Add(subject, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = 20,
            Duration = 5,
            Location = ApplyLocations.Strength,
            Modifier = -1,
            BitVector = (ulong)AffectedBy.Poison,
        });

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(97, subject.Vitals.Hit);
        Assert.Contains("You shiver and suffer.", sink.TextFor(subject));
    }

    [Fact]
    public void ApplyPoison_SkipsASlowedCharacter()
    {
        (MudWorld world, Character subject) = Setup();
        RecordingSink sink = new();

        subject.AffectedBy |= AffectedBy.Poison | AffectedBy.Slow;
        subject.Vitals.Hit = 100;
        subject.Vitals.MaxHit = 100;

        AffectEngine.Add(subject, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = 20,
            Duration = 5,
        });

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(100, subject.Vitals.Hit);
    }

    [Fact]
    public void ApplyWounds_AMortalCharacterKeepsDying()
    {
        (MudWorld world, Character subject) = Setup();
        RecordingSink sink = new();

        subject.Vitals.MaxHit = 100;
        subject.Vitals.Hit = -7;
        subject.Position = Positions.Mortal;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(-8, subject.Vitals.Hit);
    }

    [Fact]
    public void TickHandler_IsRegisteredOnTheTickPhase()
    {
        (MudWorld world, Character subject) = Setup();

        TickHandler handler = new(world, new RecordingSink(), new ScriptedRandom(1));

        Assert.Equal(PulsePhase.Tick, handler.Phase);
        _ = subject;
    }

    private static int CountOccurrences(string text, string needle)
    {
        int count = 0;
        int index = text.IndexOf(needle, StringComparison.Ordinal);

        while (index >= 0)
        {
            count++;
            index = text.IndexOf(needle, index + needle.Length, StringComparison.Ordinal);
        }

        return count;
    }

    private static Affect Armor(int duration, int level = 10) => new()
    {
        Where = AffectWhere.Affects,
        Type = SkillTable.Lookup("armor"),
        Level = level,
        Duration = duration,
        Location = ApplyLocations.ArmorClass,
        Modifier = -20,
    };

    private static (MudWorld World, Character Subject) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character subject = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!, level: 20);

        return (world, subject);
    }
}
