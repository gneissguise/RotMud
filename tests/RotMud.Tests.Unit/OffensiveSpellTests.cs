using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The offensive tail: the eight blasts, the two spells that reach past one target, and the
/// four that strip what another caster put there.
/// </summary>
/// <remarks>
/// <para>
/// The scripted generator answers every draw the same way, so a saving throw is decided by the
/// value handed to the fixture: a roll of zero always saves, and a roll of nine hundred and
/// ninety-nine never does. That is enough to pin each branch of a blast without depending on
/// thac0, armour, or the damage tables.
/// </para>
/// <para>
/// A victim in these tests is a mobile with a large pool of hit points. Damage between two
/// players runs through the clan and player-killing gate in <see cref="Fight.IsSafe"/>, so a
/// player victim would take nothing and every assertion would pass for the wrong reason.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class OffensiveSpellTests
{
    private const short Tough = 500;

    /// <summary>A roll that never saves: the scripted percentage reads one hundred.</summary>
    private const int Lands = 999;

    /// <summary>A roll that always saves: the scripted percentage reads one.</summary>
    private const int Saves = 0;

    [Fact]
    public void Find_ResolvesEveryOffensiveSpell()
    {
        int[] slots =
        [
            SpellSlots.AcidBlast,
            SpellSlots.LightningBolt,
            SpellSlots.ColourSpray,
            SpellSlots.Flamestrike,
            SpellSlots.CauseLight,
            SpellSlots.CauseSerious,
            SpellSlots.CauseCritical,
            SpellSlots.Harm,
            SpellSlots.DispelEvil,
            SpellSlots.DispelGood,
            SpellSlots.Earthquake,
            SpellSlots.ChainLightning,
            SpellSlots.DispelMagic,
            SpellSlots.Cancellation,
        ];

        Assert.All(slots, slot =>
        {
            Assert.True(slot > 0);
            Assert.NotNull(Spells.Find(slot));
        });
    }

    [Fact]
    public void AcidBlast_HurtsAVictimAndStartsTheFight()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        Spells.Find(SpellSlots.AcidBlast)!(context, SpellSlots.AcidBlast, 20, caster, victim, null);

        Assert.True(victim.Vitals.Hit < Tough);
        Assert.Same(caster, victim.Fighting);
    }

    [Fact]
    public void AcidBlast_HalvesTheDamageWhenTheVictimSaves()
    {
        int unsaved = Lost(SpellSlots.AcidBlast, roll: Lands);
        int saved = Lost(SpellSlots.AcidBlast, roll: Saves);

        Assert.True(unsaved > saved);
    }

    [Fact]
    public void LightningBolt_DoesNothingBelowItsOpeningRung()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        Spells.Find(SpellSlots.LightningBolt)!(context, SpellSlots.LightningBolt, 10, caster, victim, null);

        Assert.Equal(Tough, victim.Vitals.Hit);
    }

    [Fact]
    public void LightningBolt_ClimbsTheLadderWithTheCastLevel()
    {
        int low = Lost(SpellSlots.LightningBolt, roll: Lands, level: 17);
        int high = Lost(SpellSlots.LightningBolt, roll: Lands, level: 40);

        Assert.True(low > 0);
        Assert.True(high > low);
    }

    [Fact]
    public void ColourSpray_BlindsAVictimWhoFailsTheSave()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: 60);

        Spells.Find(SpellSlots.ColourSpray)!(context, SpellSlots.ColourSpray, 25, caster, victim, null);

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Blind));
    }

    [Fact]
    public void ColourSpray_LeavesAVictimWhoSavesSighted()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Saves);

        Spells.Find(SpellSlots.ColourSpray)!(context, SpellSlots.ColourSpray, 25, caster, victim, null);

        Assert.Equal(0UL, (ulong)(victim.AffectedBy & AffectedBy.Blind));
        Assert.True(victim.Vitals.Hit < Tough);
    }

    [Fact]
    public void Flamestrike_HurtsAVictim()
    {
        int damage = Lost(SpellSlots.Flamestrike, roll: Lands, level: 30);

        Assert.True(damage > 0);
    }

    [Fact]
    public void TheWoundSpells_RankFromLightToCritical()
    {
        int light = Lost(SpellSlots.CauseLight, roll: Lands, level: 30);
        int serious = Lost(SpellSlots.CauseSerious, roll: Lands, level: 30);
        int critical = Lost(SpellSlots.CauseCritical, roll: Lands, level: 30);

        Assert.True(light < serious);
        Assert.True(serious < critical);
    }

    [Fact]
    public void Harm_IsCappedAtAHundredPoints()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        victim.Vitals.Hit = 200;
        victim.Vitals.MaxHit = 500;

        Spells.Find(SpellSlots.Harm)!(context, SpellSlots.Harm, 20, caster, victim, null);

        Assert.InRange(200 - victim.Vitals.Hit, 1, 100);
    }

    [Fact]
    public void Harm_HalvesAndCapsAtFiftyWhenTheVictimSaves()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Saves);

        victim.Vitals.Hit = 200;
        victim.Vitals.MaxHit = 500;

        Spells.Find(SpellSlots.Harm)!(context, SpellSlots.Harm, 20, caster, victim, null);

        Assert.InRange(200 - victim.Vitals.Hit, 1, 50);
    }

    [Fact]
    public void DispelEvil_TurnsOnAnEvilCasterInsteadOfTheTarget()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        caster.Alignment = -1000;
        victim.Alignment = -1000;

        Spells.Find(SpellSlots.DispelEvil)!(context, SpellSlots.DispelEvil, 20, caster, victim, null);

        Assert.True(caster.Vitals.Hit < caster.Vitals.MaxHit);
        Assert.Equal(Tough, victim.Vitals.Hit);
    }

    [Fact]
    public void DispelEvil_BurnsAnEvilVictim()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        caster.Alignment = 0;
        victim.Alignment = -1000;

        Spells.Find(SpellSlots.DispelEvil)!(context, SpellSlots.DispelEvil, 20, caster, victim, null);

        Assert.True(victim.Vitals.Hit < Tough);
    }

    [Fact]
    public void DispelEvil_ProtectsAGoodVictim()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        caster.Alignment = 0;
        victim.Alignment = 1000;

        Spells.Find(SpellSlots.DispelEvil)!(context, SpellSlots.DispelEvil, 20, caster, victim, null);

        Assert.Equal(Tough, victim.Vitals.Hit);
        Assert.Contains("Thoth protects", sink.Text);
    }

    [Fact]
    public void DispelEvil_IgnoresANeutralVictim()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        caster.Alignment = 0;
        victim.Alignment = 0;

        Spells.Find(SpellSlots.DispelEvil)!(context, SpellSlots.DispelEvil, 20, caster, victim, null);

        Assert.Equal(Tough, victim.Vitals.Hit);
        Assert.Contains("does not seem to be affected", sink.Text);
    }

    [Fact]
    public void DispelGood_TurnsOnAGoodCasterInsteadOfTheTarget()
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll: Lands);

        caster.Alignment = 1000;
        victim.Alignment = 1000;

        Spells.Find(SpellSlots.DispelGood)!(context, SpellSlots.DispelGood, 20, caster, victim, null);

        Assert.True(caster.Vitals.Hit < caster.Vitals.MaxHit);
        Assert.Equal(Tough, victim.Vitals.Hit);
    }

    [Fact]
    public void DispelGood_BurnsAGoodVictimAndProtectsAnEvilOne()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        Character evil = ToughMobile(world, "evil", caster.InRoom!);

        caster.Alignment = 0;
        victim.Alignment = 1000;
        evil.Alignment = -1000;

        Spells.Find(SpellSlots.DispelGood)!(context, SpellSlots.DispelGood, 20, caster, evil, null);

        Assert.Equal(Tough, evil.Vitals.Hit);
        Assert.Contains("Belan protects", sink.Text);

        Spells.Find(SpellSlots.DispelGood)!(context, SpellSlots.DispelGood, 20, caster, victim, null);

        Assert.True(victim.Vitals.Hit < Tough);
    }

    [Fact]
    public void Earthquake_HitsTheRoomAndSparesTheFlying()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 30);
        Character standing = ToughMobile(world, "standing", room);
        Character flying = ToughMobile(world, "flying", room);
        Character elsewhere = CommandFixtures.CreatePlayer(world, "Elsewhere", world.GetRoom(3002)!, level: 10);

        flying.AffectedBy |= AffectedBy.Flying;

        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random));

        Spells.Find(SpellSlots.Earthquake)!(context, SpellSlots.Earthquake, 30, caster, null, null);

        Assert.True(standing.Vitals.Hit < Tough);
        Assert.Equal(Tough, flying.Vitals.Hit);
        Assert.Equal(elsewhere.Vitals.MaxHit, elsewhere.Vitals.Hit);
        Assert.Contains("The earth trembles and shivers.", sink.TextFor(elsewhere));
        Assert.Contains("The earth trembles beneath your feet!", sink.TextFor(caster));
    }

    [Fact]
    public void ChainLightning_ArcsToASecondVictim()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character first = ToughMobile(world, "first", room);
        Character second = ToughMobile(world, "second", room);

        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random));

        Spells.Find(SpellSlots.ChainLightning)!(
            context,
            SpellSlots.ChainLightning,
            20,
            caster,
            first,
            null);

        Assert.True(first.Vitals.Hit < Tough);
        Assert.True(second.Vitals.Hit < Tough);
        Assert.Contains("The bolt arcs to", sink.Text);
    }

    [Fact]
    public void ChainLightning_GroundsOutThroughTheCasterWhenNobodyIsLeft()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 24);
        Character only = ToughMobile(world, "only", room);

        RecordingSink sink = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, sink, random, new Fight(world, sink, random));

        Spells.Find(SpellSlots.ChainLightning)!(
            context,
            SpellSlots.ChainLightning,
            24,
            caster,
            only,
            null);

        Assert.True(only.Vitals.Hit < Tough);
        Assert.True(caster.Vitals.Hit < caster.Vitals.MaxHit);
        Assert.Contains("You are struck by your own lightning!", sink.TextFor(caster));
    }

    [Fact]
    public void DispelMagic_StripsAnAffectItBeats()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        AffectEngine.Add(victim, Armor(level: 5));

        Spells.Find(SpellSlots.DispelMagic)!(context, SpellSlots.DispelMagic, 20, caster, victim, null);

        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.Armor));
        Assert.Contains("Ok.", sink.TextFor(caster));
    }

    [Fact]
    public void DispelMagic_ReportsAFailureWhenTheVictimSaves()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Saves);

        AffectEngine.Add(victim, Armor(level: 5));

        Spells.Find(SpellSlots.DispelMagic)!(context, SpellSlots.DispelMagic, 20, caster, victim, null);

        Assert.True(AffectEngine.IsAffected(victim, SpellSlots.Armor));
        Assert.Contains("You failed.", sink.TextFor(caster));
        Assert.Contains("You feel a brief tingling sensation.", sink.TextFor(victim));
    }

    [Fact]
    public void DispelMagic_StripsTheSanctuaryShield()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        victim.ShieldedBy |= ShieldFlags.Sanctuary;

        Spells.Find(SpellSlots.DispelMagic)!(context, SpellSlots.DispelMagic, 20, caster, victim, null);

        Assert.Equal(0UL, (ulong)(victim.ShieldedBy & ShieldFlags.Sanctuary));
        Assert.Contains("Ok.", sink.TextFor(caster));
    }

    [Fact]
    public void Cancellation_RefusesToStripAMonsterTheCasterDoesNotOwn()
    {
        (MudWorld world, Character caster, Character _, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", caster.InRoom!);
        AffectEngine.Add(guard, Armor(level: 5));

        Spells.Find(SpellSlots.Cancellation)!(context, SpellSlots.Cancellation, 20, caster, guard, null);

        Assert.True(AffectEngine.IsAffected(guard, SpellSlots.Armor));
        Assert.Contains("You failed, try dispel magic.", sink.TextFor(caster));
    }

    [Fact]
    public void Cancellation_WalksTheLadderWithoutASpellLevelSave()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Saves);

        // Cancellation refuses most monsters, so its ladder is walked on a person. A roll of
        // zero always makes the spell-level saving throw, so dispel magic would stop here;
        // cancellation has no such throw, only the per-affect one, which wears the affect down
        // a level and reports a failure.
        _ = victim;

        Character person = CommandFixtures.CreatePlayer(context.World, "Person", caster.InRoom!, level: 10);
        Affect armor = AffectEngine.Add(person, Armor(level: 5));

        Spells.Find(SpellSlots.Cancellation)!(context, SpellSlots.Cancellation, 20, caster, person, null);

        Assert.True(AffectEngine.IsAffected(person, SpellSlots.Armor));
        Assert.Equal(4, armor.Level);
        Assert.Contains("Spell failed.", sink.TextFor(caster));
        Assert.DoesNotContain("You failed,", sink.TextFor(caster));
    }

    [Fact]
    public void Cancellation_StripsAnAffect()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        _ = victim;

        Character person = CommandFixtures.CreatePlayer(context.World, "Person", caster.InRoom!, level: 10);
        AffectEngine.Add(person, Armor(level: 5));

        Spells.Find(SpellSlots.Cancellation)!(context, SpellSlots.Cancellation, 20, caster, person, null);

        Assert.False(AffectEngine.IsAffected(person, SpellSlots.Armor));
        Assert.Contains("Ok.", sink.TextFor(caster));
    }

    [Fact]
    public void Cancellation_SaysSoWhenThereIsNothingToStrip()
    {
        (_, Character caster, Character _, RecordingSink sink, SpellContext context) =
            SetupWithSink(roll: Lands);

        Character bare = CommandFixtures.CreatePlayer(context.World, "Bare", caster.InRoom!, level: 10);

        Spells.Find(SpellSlots.Cancellation)!(context, SpellSlots.Cancellation, 20, caster, bare, null);

        Assert.Contains("Spell failed.", sink.TextFor(caster));
    }

    [Fact]
    public void IsSafeSpell_SparesTheCasterAndAnybodyInASafeRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, flags: RoomFlags.Safe));

        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character bystander = ToughMobile(world, "bystander", room);
        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(Lands));

        Assert.True(fight.IsSafeSpell(caster, caster, area: true));
        Assert.True(fight.IsSafeSpell(caster, bystander, area: true));
    }

    [Fact]
    public void IsSafeSpell_SparesAPetAndACharmedMonster()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character pet = ToughMobile(world, "pet", room);
        Character charmed = ToughMobile(world, "charmed", room);
        Character plain = ToughMobile(world, "plain", room);
        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(Lands));

        pet.Act |= ActFlags.Pet;
        charmed.AffectedBy |= AffectedBy.Charm;
        charmed.Master = caster;

        Assert.True(fight.IsSafeSpell(caster, pet, area: false));
        Assert.True(fight.IsSafeSpell(caster, charmed, area: true));
        Assert.False(fight.IsSafeSpell(caster, plain, area: true));
    }

    /// <summary>One cast of a spell at a fresh victim, returning the hit points it took.</summary>
    /// <param name="slot">Spell slot.</param>
    /// <param name="roll">Generator value, which decides the saving throw.</param>
    /// <param name="level">Cast level.</param>
    /// <returns>Hit points removed.</returns>
    private static int Lost(int slot, int roll, int level = 20)
    {
        (_, Character caster, Character victim, SpellContext context) = Setup(roll);
        int before = victim.Vitals.Hit;

        Spells.Find(slot)!(context, slot, level, caster, victim, null);

        return before - victim.Vitals.Hit;
    }

    private static Character ToughMobile(MudWorld world, string name, Room room)
    {
        Character character = CommandFixtures.CreateMobile(world, name, "the " + name, room);
        character.Level = 10;
        character.Vitals.Hit = Tough;
        character.Vitals.MaxHit = Tough;
        return character;
    }

    private static Affect Armor(int level) => new()
    {
        Where = AffectWhere.Affects,
        Type = SpellSlots.Armor,
        Level = level,
        Duration = 24,
        Location = ApplyLocations.ArmorClass,
        Modifier = -20,
    };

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
        Character victim = ToughMobile(world, "victim", room);
        RecordingSink sink = new();
        ScriptedRandom random = new(roll);

        return (world, caster, victim, sink, new SpellContext(world, sink, random, new Fight(world, sink, random)));
    }
}
