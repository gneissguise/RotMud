using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The clerical tail: the creation spells, the small boons, and the four that smite.
/// </summary>
/// <remarks>
/// A scripted nine hundred and ninety-nine never makes a saving throw and a scripted zero always
/// does, which is enough to reach both sides of every roll here. The creation spells read the
/// name the player typed, so their cases set <see cref="SpellContext.Argument"/> the way
/// <c>cast</c> does.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ClericSpellTests
{
    private const int Lands = 999;
    private const int Saved = 0;

    [Fact]
    public void Find_ResolvesEveryClericSpell()
    {
        int[] slots =
        [
            SpellSlots.ContinualLight,
            SpellSlots.ControlWeather,
            SpellSlots.CreateFood,
            SpellSlots.CreateRose,
            SpellSlots.CreateSpring,
            SpellSlots.CreateWater,
            SpellSlots.KnowAlignment,
            SpellSlots.MassHealing,
            SpellSlots.RestoreMana,
            SpellSlots.Ventriloquate,
            SpellSlots.QuestPill,
            SpellSlots.FarSight,
            SpellSlots.ProtectionVoodoo,
            SpellSlots.Voodoo,
            SpellSlots.RayOfTruth,
            SpellSlots.HolyWord,
            SpellSlots.Demonfire,
            SpellSlots.EnergyDrain,
            SpellSlots.Recharge,
        ];

        Assert.All(slots, slot =>
        {
            Assert.True(slot > 0);
            Assert.NotNull(Spells.Find(slot));
        });
    }

    [Fact]
    public void ContinualLight_MakesACarriedObjectGlow()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands, argument: "sword");
        GameObject sword = Sword(caster);

        Spells.Find(SpellSlots.ContinualLight)!(context, SpellSlots.ContinualLight, 20, caster, null, null);

        Assert.NotEqual(0UL, (ulong)(sword.ExtraFlags & ExtraFlags.Glow));
        Assert.Contains("glows with a white light", sink.TextFor(caster));
    }

    [Fact]
    public void ContinualLight_DropsALightBallOnTheFloor()
    {
        (MudWorld world, Character caster, RecordingSink _, SpellContext context) = Setup(Lands);
        RegisterCreationPrototypes(world);

        Spells.Find(SpellSlots.ContinualLight)!(context, SpellSlots.ContinualLight, 20, caster, null, null);

        Assert.Contains(world.GameObjects, item => item.Prototype.Vnum == Spells.LightBallVnum);
    }

    [Fact]
    public void ControlWeather_MovesTheBarometerBothWays()
    {
        (MudWorld world, Character caster, RecordingSink sink, SpellContext better) =
            Setup(Lands, argument: "better");

        world.Weather.Change = 0;
        Spells.Find(SpellSlots.ControlWeather)!(better, SpellSlots.ControlWeather, 20, caster, null, null);

        Assert.True(world.Weather.Change > 0);
        Assert.Contains("Ok.", sink.TextFor(caster));

        RecordingSink otherSink = new();
        ScriptedRandom random = new(Lands);
        SpellContext worse = new(world, otherSink, random, new Fight(world, otherSink, random), "worse");
        world.Weather.Change = 0;

        Spells.Find(SpellSlots.ControlWeather)!(worse, SpellSlots.ControlWeather, 20, caster, null, null);

        Assert.True(world.Weather.Change < 0);
    }

    [Fact]
    public void ControlWeather_AsksWhenTheWordIsWrong()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands, argument: "sideways");

        Spells.Find(SpellSlots.ControlWeather)!(context, SpellSlots.ControlWeather, 20, caster, null, null);

        Assert.Contains("Do you want it to get better or worse?", sink.TextFor(caster));
    }

    [Fact]
    public void CreateFood_DropsAMushroomTunedToTheCast()
    {
        (MudWorld world, Character caster, RecordingSink _, SpellContext context) = Setup(Lands);
        RegisterCreationPrototypes(world);

        Spells.Find(SpellSlots.CreateFood)!(context, SpellSlots.CreateFood, 20, caster, null, null);

        GameObject food = Assert.Single(world.GameObjects, item => item.Prototype.Vnum == Spells.MushroomVnum);

        Assert.Equal(10, food.Value[0]);
        Assert.Equal(20, food.Value[1]);
    }

    [Fact]
    public void CreateRose_HandsTheFlowerToTheCaster()
    {
        (MudWorld world, Character caster, RecordingSink _, SpellContext context) = Setup(Lands);
        RegisterCreationPrototypes(world);

        Spells.Find(SpellSlots.CreateRose)!(context, SpellSlots.CreateRose, 20, caster, null, null);

        GameObject rose = Assert.Single(world.GameObjects, item => item.Prototype.Vnum == Spells.RoseVnum);

        Assert.Same(caster, rose.CarriedBy);
    }

    [Fact]
    public void CreateSpring_LastsAsManyTicksAsTheLevel()
    {
        (MudWorld world, Character caster, RecordingSink _, SpellContext context) = Setup(Lands);
        RegisterCreationPrototypes(world);

        Spells.Find(SpellSlots.CreateSpring)!(context, SpellSlots.CreateSpring, 20, caster, null, null);

        GameObject spring = Assert.Single(world.GameObjects, item => item.Prototype.Vnum == Spells.SpringVnum);

        Assert.Equal(20, spring.Timer);
    }

    [Fact]
    public void CreateWater_FillsADrinkContainerToTheBrim()
    {
        (MudWorld world, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);
        GameObject flask = DrinkContainer(caster, capacity: 10);

        world.Weather.Sky = Sky.Cloudless;

        Spells.Find(SpellSlots.CreateWater)!(context, SpellSlots.CreateWater, 20, caster, null, flask);

        Assert.Equal(10, flask.Value[1]);
        Assert.Equal(0, flask.Value[2]);
        Assert.Contains("water", flask.Keywords);
        Assert.Contains("is filled", sink.TextFor(caster));
    }

    [Fact]
    public void CreateWater_RefusesWhatCannotHoldIt()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Spells.Find(SpellSlots.CreateWater)!(context, SpellSlots.CreateWater, 20, caster, null, Sword(caster));

        Assert.Contains("It is unable to hold water.", sink.TextFor(caster));
    }

    [Fact]
    public void KnowAlignment_NamesTheBand()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = SetupWithVictim(Lands);

        victim.Alignment = -1000;

        Spells.Find(SpellSlots.KnowAlignment)!(context, SpellSlots.KnowAlignment, 20, caster, victim, null);

        Assert.Contains("embodiment of pure evil", sink.TextFor(caster));
    }

    [Fact]
    public void MassHealing_HealsTheCastersOwnKindAndNobodyElse()
    {
        (MudWorld world, Character caster, RecordingSink _, SpellContext context) = Setup(Lands);

        Character ally = CommandFixtures.CreatePlayer(world, "Ally", caster.InRoom!, level: 10);
        Character monster = CommandFixtures.CreateMobile(world, "monster", "the monster", caster.InRoom!);

        foreach (Character hurt in new[] { caster, ally, monster })
        {
            hurt.Vitals.Hit = 10;
            hurt.Vitals.Move = 10;
        }

        Spells.Find(SpellSlots.MassHealing)!(context, SpellSlots.MassHealing, 20, caster, null, null);

        Assert.True(caster.Vitals.Hit > 10);
        Assert.True(ally.Vitals.Hit > ally.Vitals.MaxHit / 2);
        Assert.Equal(10, monster.Vitals.Hit);
    }

    [Fact]
    public void RestoreMana_GivesBackFiftyOne()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = SetupWithVictim(Lands);

        victim.Vitals.Mana = 10;
        victim.Vitals.MaxMana = 100;

        Spells.Find(SpellSlots.RestoreMana)!(context, SpellSlots.RestoreMana, 20, caster, victim, null);

        Assert.Equal(61, victim.Vitals.Mana);
        Assert.Contains("You feel more focused.", sink.TextFor(victim));
    }

    [Fact]
    public void Ventriloquate_SpeaksForSomebodyElse()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink sink, SpellContext _) = SetupWithVictim(Lands);

        Character bob = CommandFixtures.CreatePlayer(world, "Bob", caster.InRoom!, level: 10);
        RecordingSink local = new();
        ScriptedRandom random = new(Lands);
        SpellContext context = new(world, local, random, new Fight(world, local, random), "Bob hello there");

        Spells.Find(SpellSlots.Ventriloquate)!(context, SpellSlots.Ventriloquate, 20, caster, null, null);

        Assert.Contains("Bob says '{Shello there{x'.", local.TextFor(victim));

        // The speaker hears nothing, because the spell is aimed at the people who might
        // believe it. The caster is not exempt, which is the source's own reading.
        Assert.Empty(local.TextFor(bob));
        Assert.Contains("Bob says '{Shello there{x'.", local.TextFor(caster));
        _ = sink;
    }

    [Fact]
    public void Ventriloquate_IsSeenThroughByAStrongMind()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink _, SpellContext _) = SetupWithVictim(Lands);

        Character bob = CommandFixtures.CreatePlayer(world, "Bob", caster.InRoom!, level: 10);
        RecordingSink local = new();
        ScriptedRandom random = new(Saved);
        SpellContext context = new(world, local, random, new Fight(world, local, random), "Bob hello there");

        Spells.Find(SpellSlots.Ventriloquate)!(context, SpellSlots.Ventriloquate, 20, caster, null, null);

        Assert.Contains("Someone makes Bob say '{Shello there{x'.", local.TextFor(victim));
        Assert.Empty(local.TextFor(bob));
    }

    [Fact]
    public void QuestPill_GrantsAPoint()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Spells.Find(SpellSlots.QuestPill)!(context, SpellSlots.QuestPill, 20, caster, caster, null);

        Assert.Equal(1, caster.QuestPoints);
        Assert.Contains("Quest Point", sink.TextFor(caster));
    }

    [Fact]
    public void Farsight_SetsTheBitAndRefusesASecondCasting()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Spells.Find(SpellSlots.FarSight)!(context, SpellSlots.FarSight, 20, caster, caster, null);
        Spells.Find(SpellSlots.FarSight)!(context, SpellSlots.FarSight, 20, caster, caster, null);

        Assert.NotEqual(0UL, (ulong)(caster.AffectedBy & AffectedBy.FarSight));
        Assert.Contains("Your eyes are already as good as they get.", sink.TextFor(caster));
    }

    [Fact]
    public void ProtectionVoodoo_ShieldsWithoutAWord()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Spells.Find(SpellSlots.ProtectionVoodoo)!(
            context,
            SpellSlots.ProtectionVoodoo,
            20,
            caster,
            caster,
            null);

        Assert.NotEqual(0UL, (ulong)(caster.ShieldedBy & ShieldFlags.ProtectVoodoo));
        Assert.Empty(sink.TextFor(caster));
    }

    [Fact]
    public void Voodoo_TurnsABodyPartIntoADoll()
    {
        (MudWorld world, Character caster, RecordingSink _, SpellContext context) = Setup(Lands);
        RegisterCreationPrototypes(world);

        GameObject part = BodyPart(world, caster, ObjectVnums.SeveredHead, fromPlayer: true);

        Spells.Find(SpellSlots.Voodoo)!(context, SpellSlots.Voodoo, 20, caster, null, null);

        Assert.Null(part.CarriedBy);
        Assert.DoesNotContain(part, world.GameObjects);

        GameObject doll = Assert.Single(world.GameObjects, item => item.Prototype.Vnum == Spells.VoodooVnum);

        Assert.Equal(WearSlots.Hold, doll.WearLoc);
        Assert.Contains("fred", doll.Keywords);
    }

    [Fact]
    public void Voodoo_RefusesAPartFromAMobile()
    {
        (MudWorld world, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);
        RegisterCreationPrototypes(world);

        BodyPart(world, caster, ObjectVnums.SeveredHead, fromPlayer: false);

        Spells.Find(SpellSlots.Voodoo)!(context, SpellSlots.Voodoo, 20, caster, null, null);

        Assert.Contains("This body part is from a mobile.", sink.TextFor(caster));
    }

    [Fact]
    public void RayOfTruth_BurnsAnEvilVictim()
    {
        (MudWorld world, Character caster, Character _, RecordingSink _, SpellContext context) = SetupWithVictim(Lands);

        Character victim = Monster(world, caster, alignment: -1000);
        caster.Alignment = 0;

        Spells.Find(SpellSlots.RayOfTruth)!(context, SpellSlots.RayOfTruth, 20, caster, victim, null);

        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Blind));
    }

    [Fact]
    public void RayOfTruth_SparesAGoodVictim()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = SetupWithVictim(Lands);

        caster.Alignment = 0;
        victim.Alignment = 1000;

        Spells.Find(SpellSlots.RayOfTruth)!(context, SpellSlots.RayOfTruth, 20, caster, victim, null);

        Assert.Equal(victim.Vitals.MaxHit, victim.Vitals.Hit);
        Assert.Contains("The light seems powerless to affect you.", sink.TextFor(victim));
    }

    [Fact]
    public void RayOfTruth_TurnsOnAnEvilCaster()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = SetupWithVictim(Lands);

        caster.Alignment = -1000;
        victim.Alignment = 0;

        Spells.Find(SpellSlots.RayOfTruth)!(context, SpellSlots.RayOfTruth, 20, caster, victim, null);

        Assert.Contains("The energy explodes inside you!", sink.TextFor(caster));
        Assert.True(caster.Vitals.Hit < caster.Vitals.MaxHit);
        Assert.Equal(victim.Vitals.MaxHit, victim.Vitals.Hit);
    }

    [Fact]
    public void Demonfire_BurnsAndCursesTheVictim()
    {
        (MudWorld world, Character caster, Character _, RecordingSink sink, SpellContext context) = SetupWithVictim(Lands);

        Character victim = Monster(world, caster, alignment: 0);
        caster.Alignment = -1000;

        Spells.Find(SpellSlots.Demonfire)!(context, SpellSlots.Demonfire, 20, caster, victim, null);

        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
        Assert.True(AffectEngine.IsAffected(victim, SpellSlots.Curse));
        Assert.Contains("demons of hell", sink.TextFor(caster));
    }

    [Fact]
    public void Demonfire_TurnsOnANonEvilCaster()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = SetupWithVictim(Lands);

        caster.Alignment = 0;

        Spells.Find(SpellSlots.Demonfire)!(context, SpellSlots.Demonfire, 20, caster, victim, null);

        Assert.Contains("The demons turn upon you!", sink.TextFor(caster));
        Assert.Equal(victim.Vitals.MaxHit, victim.Vitals.Hit);
        Assert.True(caster.Vitals.Hit < caster.Vitals.MaxHit);
    }

    [Fact]
    public void HolyWord_FillsTheFaithfulAndStrikesTheRest()
    {
        (MudWorld world, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Character ally = CommandFixtures.CreatePlayer(world, "Ally", caster.InRoom!, level: 10);
        Character enemy = CommandFixtures.CreateMobile(world, "enemy", "the enemy", caster.InRoom!);

        ally.Alignment = 0;
        enemy.Alignment = -1000;
        enemy.Vitals.Hit = 500;
        enemy.Vitals.MaxHit = 500;

        Spells.Find(SpellSlots.HolyWord)!(context, SpellSlots.HolyWord, 20, caster, null, null);

        Assert.True(AffectEngine.IsAffected(ally, SpellSlots.Frenzy));
        Assert.True(AffectEngine.IsAffected(ally, SpellSlots.Bless));
        Assert.True(enemy.Vitals.Hit < 500);
        Assert.True(AffectEngine.IsAffected(enemy, SpellSlots.Curse));
        Assert.Contains("You feel drained.", sink.TextFor(caster));
        Assert.Equal(0, caster.Vitals.Move);
    }

    [Fact]
    public void EnergyDrain_TakesExperienceManaAndMovement()
    {
        (MudWorld world, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Character victim = CommandFixtures.CreateMobile(world, "victim", "the victim", caster.InRoom!);

        victim.Level = 10;
        victim.Vitals.Hit = 500;
        victim.Vitals.MaxHit = 500;
        victim.Vitals.Mana = 100;
        victim.Vitals.Move = 100;
        caster.Vitals.Hit = 50;

        Spells.Find(SpellSlots.EnergyDrain)!(context, SpellSlots.EnergyDrain, 20, caster, victim, null);

        Assert.Equal(50, victim.Vitals.Mana);
        Assert.Equal(50, victim.Vitals.Move);
        Assert.True(caster.Vitals.Hit > 50);
        Assert.Contains("Wow....what a rush!", sink.TextFor(caster));
    }

    [Fact]
    public void Recharge_RefillsAWand()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Saved);
        GameObject wand = Wand(caster);

        Spells.Find(SpellSlots.Recharge)!(context, SpellSlots.Recharge, 20, caster, null, wand);

        Assert.Equal(10, wand.Value[2]);
        Assert.Equal(0, wand.Value[1]);
        Assert.Contains("glows softly", sink.TextFor(caster));
    }

    [Fact]
    public void Recharge_RefusesWhatCarriesNoCharges()
    {
        (_, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);

        Spells.Find(SpellSlots.Recharge)!(context, SpellSlots.Recharge, 20, caster, null, Sword(caster));

        Assert.Contains("That item does not carry charges.", sink.TextFor(caster));
    }

    [Fact]
    public void Recharge_ExplodesOnTheWorstRoll()
    {
        (MudWorld world, Character caster, RecordingSink sink, SpellContext context) = Setup(Lands);
        GameObject wand = Wand(caster);

        Spells.Find(SpellSlots.Recharge)!(context, SpellSlots.Recharge, 20, caster, null, wand);

        Assert.DoesNotContain(wand, world.GameObjects);
        Assert.Contains("glows brightly and explodes!", sink.TextFor(caster));
    }

    private static Character Monster(MudWorld world, Character caster, int alignment)
    {
        Character monster = CommandFixtures.CreateMobile(world, "monster", "the monster", caster.InRoom!);

        monster.Level = 10;
        monster.Alignment = alignment;
        monster.Vitals.Hit = 500;
        monster.Vitals.MaxHit = 500;
        return monster;
    }

    private static GameObject Sword(Character owner)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 9001,
            Name = "sword long",
            ShortDescription = "a long sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Level = 1,
            Value = [0, 2, 6, 0, 0],
        })
        {
            Level = 1,
        };

        item.MoveToCharacter(owner);
        return item;
    }

    private static GameObject DrinkContainer(Character owner, int capacity)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 9002,
            Name = "flask",
            ShortDescription = "a flask",
            Description = "",
            ItemType = ItemTypes.DrinkContainer,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = [capacity, 0, 0, 0, 0],
        })
        {
            Level = 1,
        };

        item.MoveToCharacter(owner);
        return item;
    }

    private static GameObject Wand(Character owner)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 9003,
            Name = "wand",
            ShortDescription = "a wand",
            Description = "",
            ItemType = ItemTypes.Wand,
            WearFlags = WearFlags.Take | WearFlags.Hold,
            Level = 20,
            Value = [10, 10, 5, 5, 0],
        })
        {
            Level = 20,
        };

        item.MoveToCharacter(owner);
        return item;
    }

    private static GameObject BodyPart(MudWorld world, Character owner, int vnum, bool fromPlayer)
    {
        GameObject part = new(new ObjectData
        {
            Vnum = vnum,
            Name = "fred head",
            ShortDescription = "fred's head",
            Description = "",
            ItemType = ItemTypes.Trash,
            WearFlags = WearFlags.Take | WearFlags.Hold,
            Level = 1,
            Value = [0, 0, 0, 0, 0],
        })
        {
            Level = 1,
        };

        part.Value[4] = fromPlayer ? 1 : 0;
        world.AddGameObject(part);
        part.MoveToCharacter(owner);
        owner.Wear(part, WearSlots.Hold);
        return part;
    }

    private static void RegisterCreationPrototypes(MudWorld world)
    {
        int[] vnums =
        [
            Spells.MushroomVnum,
            Spells.LightBallVnum,
            Spells.SpringVnum,
            Spells.VoodooVnum,
            Spells.RoseVnum,
        ];

        foreach (int vnum in vnums)
        {
            world.AddObjectPrototype(new ObjectData
            {
                Vnum = vnum,
                Name = vnum == Spells.VoodooVnum ? "%s doll" : "item",
                ShortDescription = vnum == Spells.VoodooVnum ? "a %s doll" : "an item",
                Description = "Something lies here.\n\r",
                ItemType = ItemTypes.Trash,
                WearFlags = WearFlags.Take | WearFlags.Hold,
                Level = 1,
                Value = new int[ObjectData.ValueCount],
            });
        }
    }

    private static (MudWorld World, Character Caster, RecordingSink Sink, SpellContext Context) Setup(
        int roll,
        string argument = "")
    {
        (MudWorld world, Character caster, Character _, RecordingSink sink, SpellContext context) =
            SetupWithVictim(roll, argument);

        return (world, caster, sink, context);
    }

    private static (
        MudWorld World,
        Character Caster,
        Character Victim,
        RecordingSink Sink,
        SpellContext Context) SetupWithVictim(int roll, string argument = "")
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(roll);

        return (world, caster, victim, sink, new SpellContext(world, sink, random, new Fight(world, sink, random), argument));
    }
}
