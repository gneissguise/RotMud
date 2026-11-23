using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The affect tail: calm, sleep, slow, weaken, stone skin, charm person, faerie fire, frenzy,
/// change sex, and heat metal.
/// </summary>
/// <remarks>
/// <para>
/// The scripted generator answers every draw the same way: a roll of zero always saves and a
/// roll of nine hundred and ninety-nine never does, which is enough to reach both sides of each
/// saving throw.
/// </para>
/// <para>
/// Most of these spells are an affect and a line, so the assertions read the affect list and the
/// live numbers rather than the message text. Calm is the exception: it works on the room, so
/// its cases build a room with more than one occupant.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class UtilitySpellTests
{
    /// <summary>A roll that never saves: the scripted percentage reads one hundred.</summary>
    private const int Lands = 999;

    /// <summary>A roll that always saves: the scripted percentage reads one.</summary>
    private const int Saves = 0;

    [Fact]
    public void Find_ResolvesEveryUtilitySpell()
    {
        int[] slots =
        [
            SpellSlots.Calm,
            SpellSlots.Sleep,
            SpellSlots.Slow,
            SpellSlots.Weaken,
            SpellSlots.StoneSkin,
            SpellSlots.CharmPerson,
            SpellSlots.FaerieFire,
            SpellSlots.Frenzy,
            SpellSlots.ChangeSex,
            SpellSlots.HeatMetal,
        ];

        Assert.All(slots, slot =>
        {
            Assert.True(slot > 0);
            Assert.NotNull(Spells.Find(slot));
        });
    }

    [Fact]
    public void Calm_StopsTheFightAndSaddlesTheRoom()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        context.Fight.SetFighting(victim, caster);

        Spells.Find(SpellSlots.Calm)!(context, SpellSlots.Calm, 20, caster, null, null);

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Calm));
        Assert.Null(victim.Fighting);
        Assert.Contains("A wave of calm passes over you.", sink.TextFor(victim));
    }

    [Fact]
    public void Calm_GivesUpWhenTheRoomOutweighsTheCaster()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        caster.Level = 5;
        victim.Level = 60;
        context.Fight.SetFighting(victim, caster);

        Spells.Find(SpellSlots.Calm)!(context, SpellSlots.Calm, 5, caster, null, null);

        Assert.Equal(0UL, (ulong)(victim.AffectedBy & AffectedBy.Calm));
        Assert.Same(caster, victim.Fighting);
    }

    [Fact]
    public void Calm_StopsAtAnOccupantItCannotTouch()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        victim.Act |= ActFlags.Undead;

        Spells.Find(SpellSlots.Calm)!(context, SpellSlots.Calm, 20, caster, null, null);

        Assert.Equal(0UL, (ulong)(victim.AffectedBy & AffectedBy.Calm));
    }

    [Fact]
    public void Sleep_LaysTheVictimDown()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        Spells.Find(SpellSlots.Sleep)!(context, SpellSlots.Sleep, 20, caster, victim, null);

        Assert.Equal(Positions.Sleeping, victim.Position);
        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Sleep));
        Assert.Contains("You feel very sleepy", sink.TextFor(victim));
    }

    [Fact]
    public void Sleep_RefusesAVictimThreeLevelsAboveTheCaster()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        victim.Level = 30;

        Spells.Find(SpellSlots.Sleep)!(context, SpellSlots.Sleep, 20, caster, victim, null);

        Assert.Equal(Positions.Standing, victim.Position);
        Assert.Equal(0UL, (ulong)(victim.AffectedBy & AffectedBy.Sleep));
    }

    [Fact]
    public void Sleep_RefusesTheUndead()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        victim.Act |= ActFlags.Undead;

        Spells.Find(SpellSlots.Sleep)!(context, SpellSlots.Sleep, 20, caster, victim, null);

        Assert.Equal(0UL, (ulong)(victim.AffectedBy & AffectedBy.Sleep));
    }

    [Fact]
    public void Slow_DrainsDexterity()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);
        int before = victim.GetCurrentStat(Stats.Dexterity);

        Spells.Find(SpellSlots.Slow)!(context, SpellSlots.Slow, 20, caster, victim, null);

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Slow));
        Assert.Equal(before - 2, victim.GetCurrentStat(Stats.Dexterity));
    }

    [Fact]
    public void Slow_ReportsASaveToBothSides()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Saves);

        Spells.Find(SpellSlots.Slow)!(context, SpellSlots.Slow, 20, caster, victim, null);

        Assert.Equal(0UL, (ulong)(victim.AffectedBy & AffectedBy.Slow));
        Assert.Contains("Nothing seemed to happen.", sink.TextFor(caster));
        Assert.Contains("You feel momentarily lethargic.", sink.TextFor(victim));
    }

    [Fact]
    public void Slow_DispelsHasteInsteadOfSlowing()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Haste,
            Level = 5,
            Duration = 24,
            Location = ApplyLocations.Dexterity,
            Modifier = 1,
            BitVector = (ulong)AffectedBy.Haste,
        });

        Spells.Find(SpellSlots.Slow)!(context, SpellSlots.Slow, 20, caster, victim, null);

        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.Haste));
        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.Slow));
        Assert.Equal(0UL, (ulong)(victim.AffectedBy & AffectedBy.Slow));
    }

    [Fact]
    public void Weaken_DrainsStrength()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);
        int before = victim.GetCurrentStat(Stats.Strength);

        Spells.Find(SpellSlots.Weaken)!(context, SpellSlots.Weaken, 20, caster, victim, null);

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Weaken));
        Assert.Equal(before - 4, victim.GetCurrentStat(Stats.Strength));
    }

    [Fact]
    public void StoneSkin_HardensTheSkinAndRefusesASecondCasting()
    {
        (_, Character caster, Character _, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        caster.ArmorClass = [100, 100, 100, 100];

        Spells.Find(SpellSlots.StoneSkin)!(context, SpellSlots.StoneSkin, 20, caster, caster, null);

        Assert.All(caster.ArmorClass, value => Assert.Equal(60, value));
        Assert.Contains("Your skin turns to stone.", sink.TextFor(caster));

        Spells.Find(SpellSlots.StoneSkin)!(context, SpellSlots.StoneSkin, 20, caster, caster, null);

        Assert.Contains("Your skin is already as hard as a rock.", sink.TextFor(caster));
    }

    [Fact]
    public void CharmPerson_MakesADevotedFollower()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        Spells.Find(SpellSlots.CharmPerson)!(context, SpellSlots.CharmPerson, 20, caster, victim, null);

        Assert.Same(caster, victim.Master);
        Assert.Same(caster, victim.Leader);
        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Charm));
    }

    [Fact]
    public void CharmPerson_RefusesCivilisation()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001, flags: RoomFlags.Law));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character victim = Mobile(world, "citizen", room);
        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random));

        Spells.Find(SpellSlots.CharmPerson)!(context, SpellSlots.CharmPerson, 20, caster, victim, null);

        Assert.Null(victim.Master);
        Assert.Contains("The mayor does not allow charming in the city limits.", sink.TextFor(caster));
    }

    [Fact]
    public void CharmPerson_LikesTheCasterWellEnough()
    {
        (_, Character caster, Character _, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        Spells.Find(SpellSlots.CharmPerson)!(context, SpellSlots.CharmPerson, 20, caster, caster, null);

        Assert.Contains("You like yourself even better!", sink.TextFor(caster));
    }

    [Fact]
    public void FaerieFire_OutlinesTheTarget()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        victim.ArmorClass = [100, 100, 100, 100];

        Spells.Find(SpellSlots.FaerieFire)!(context, SpellSlots.FaerieFire, 20, caster, victim, null);

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.FaerieFire));
        Assert.All(victim.ArmorClass, value => Assert.Equal(140, value));
    }

    [Fact]
    public void Frenzy_WrapsAnAllyOfTheSameFaithInThreeAffects()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        Spells.Find(SpellSlots.Frenzy)!(context, SpellSlots.Frenzy, 24, caster, victim, null);

        Assert.True(AffectEngine.IsAffected(victim, SpellSlots.Frenzy));
        Assert.Equal(3, victim.Affects.Count(affect => affect.Type == SpellSlots.Frenzy));
    }

    [Fact]
    public void Frenzy_RefusesAnotherFaith()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        caster.Alignment = 1000;
        victim.Alignment = -1000;

        Spells.Find(SpellSlots.Frenzy)!(context, SpellSlots.Frenzy, 24, caster, victim, null);

        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.Frenzy));
        Assert.Contains("Your god doesn't seem to like", sink.TextFor(caster));
    }

    [Fact]
    public void Frenzy_WillNotRouseACalmMind()
    {
        (_, Character caster, Character _, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        AffectEngine.Add(caster, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Calm,
            Level = 20,
            Duration = 5,
            Location = ApplyLocations.HitRoll,
            Modifier = -5,
            BitVector = (ulong)AffectedBy.Calm,
        });

        Spells.Find(SpellSlots.Frenzy)!(context, SpellSlots.Frenzy, 24, caster, caster, null);

        Assert.Contains("Why don't you just relax for a while?", sink.TextFor(caster));
    }

    [Fact]
    public void ChangeSex_MovesTheVictimToTheOtherSex()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        victim.Sex = 0;

        Spells.Find(SpellSlots.ChangeSex)!(context, SpellSlots.ChangeSex, 20, caster, victim, null);

        Assert.Equal(1, victim.Sex);
        Assert.True(AffectEngine.IsAffected(victim, SpellSlots.ChangeSex));
        Assert.Contains("You feel different.", sink.TextFor(victim));
    }

    [Fact]
    public void ChangeSex_RefusesASecondCasting()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        Spells.Find(SpellSlots.ChangeSex)!(context, SpellSlots.ChangeSex, 20, caster, victim, null);
        int changed = victim.Sex;

        Spells.Find(SpellSlots.ChangeSex)!(context, SpellSlots.ChangeSex, 20, caster, victim, null);

        Assert.Equal(changed, victim.Sex);
        Assert.Contains("has already had", sink.TextFor(caster));
    }

    [Fact]
    public void Frenzy_ACalmVictimIsDescribedWithTheVictimsPronoun()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        caster.Sex = 1;
        victim.Sex = 2;

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Calm,
            Level = 20,
            Duration = 5,
            Location = ApplyLocations.HitRoll,
            Modifier = -5,
            BitVector = (ulong)AffectedBy.Calm,
        });

        Spells.Find(SpellSlots.Frenzy)!(context, SpellSlots.Frenzy, 24, caster, victim, null);

        // The source writes "$e" here, which is the caster's pronoun; the port uses the
        // victim's. A male caster and a female victim make the difference visible.
        Assert.Contains(
            "the victim doesn't look like she wants to fight anymore.",
            sink.TextFor(caster));
    }

    [Fact]
    public void ChangeSex_ASecondCastingDescribesTheVictimWithTheVictimsPronoun()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        caster.Sex = 1;
        victim.Sex = 2;

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.ChangeSex,
            Level = 20,
            Duration = 5,
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = 0,
        });

        Spells.Find(SpellSlots.ChangeSex)!(context, SpellSlots.ChangeSex, 20, caster, victim, null);

        // The source writes "$s(?)"; the port uses the victim's possessive and no placeholder.
        Assert.Contains("the victim has already had her sex changed.", sink.TextFor(caster));
    }

    [Fact]
    public void ChangeSex_IsSavedAgainst()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Saves);

        victim.Sex = 0;

        Spells.Find(SpellSlots.ChangeSex)!(context, SpellSlots.ChangeSex, 20, caster, victim, null);

        Assert.Equal(0, victim.Sex);
        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.ChangeSex));
    }

    [Fact]
    public void HeatMetal_SaysSoWhenTheVictimSaves()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Saves);

        GameObject armour = Metal(world, 6001, ItemTypes.Armor, level: 20, victim);

        Spells.Find(SpellSlots.HeatMetal)!(context, SpellSlots.HeatMetal, 20, caster, victim, null);

        Assert.Same(victim, armour.CarriedBy);
        Assert.Contains("Your spell had no effect.", sink.TextFor(caster));
        Assert.Contains("You feel momentarily warmer.", sink.TextFor(victim));
    }

    [Fact]
    public void HeatMetal_MakesTheVictimDropAPiece()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        GameObject armour = Metal(world, 6001, ItemTypes.Armor, level: 20, victim);
        Room room = caster.InRoom!;

        Spells.Find(SpellSlots.HeatMetal)!(context, SpellSlots.HeatMetal, 20, caster, victim, null);

        Assert.Null(armour.CarriedBy);
        Assert.Same(room, armour.InRoom);
        Assert.Contains("before it burns you", sink.TextFor(victim));
        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
    }

    [Fact]
    public void HeatMetal_SparesTheFireproof()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        GameObject armour = Metal(world, 6001, ItemTypes.Armor, level: 20, victim, ExtraFlags.BurnProof);

        Spells.Find(SpellSlots.HeatMetal)!(context, SpellSlots.HeatMetal, 20, caster, victim, null);

        Assert.Same(victim, armour.CarriedBy);
        Assert.Contains("Your spell had no effect.", sink.TextFor(caster));
    }

    private static GameObject Metal(
        MudWorld world,
        int vnum,
        int itemType,
        int level,
        Character owner,
        ExtraFlags extraFlags = ExtraFlags.None)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = vnum,
            Name = "armour metal",
            ShortDescription = "a suit of plate",
            Description = "",
            ItemType = itemType,
            ExtraFlags = extraFlags,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            Level = level,
            Value = [1, 1, 1, 1, 0],
        })
        {
            Level = level,
        };

        world.AddGameObject(item);
        item.MoveToCharacter(owner);
        return item;
    }

    private static Character Mobile(MudWorld world, string name, Room room)
    {
        Character character = CommandFixtures.CreateMobile(world, name, "the " + name, room);
        character.Level = 10;
        character.Vitals.Hit = 500;
        character.Vitals.MaxHit = 500;
        return character;
    }

    private static (MudWorld World, Character Caster, Character Victim, SpellContext Context) Setup(int roll)
    {
        (MudWorld world, Character caster, Character victim, RecordingSink _, SpellContext context) =
            SetupWithSink(roll);

        return (world, caster, victim, context);
    }

    private static (
        MudWorld World,
        Character Caster,
        Character Victim,
        RecordingSink Sink,
        SpellContext Context) SetupWithSink(int roll)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character victim = Mobile(world, "victim", room);
        RecordingSink sink = new();
        ScriptedRandom random = new(roll);

        return (world, caster, victim, sink, new SpellContext(world, sink, random, new Fight(world, sink, random)));
    }
}
