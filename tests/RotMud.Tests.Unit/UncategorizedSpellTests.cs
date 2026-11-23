using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The spell rows that fit no other family: <c>call lightning</c>, <c>faerie fog</c>, <c>gate</c>,
/// <c>floating disc</c>, <c>empower</c>, <c>resurrect</c>, <c>conjure</c>, <c>animate</c>, the
/// two gun spells, and the empty <c>transport</c>. The five breath weapons have their own class.
/// </summary>
/// <remarks>
/// The saving throw decides most of these cases, so the two useful scripted rolls are zero and
/// nine hundred and ninety-nine: a percentage roll answers <c>1 + value % 100</c> and a save
/// succeeds when the roll is below the chance, so zero always saves and nine hundred and
/// ninety-nine never does.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class UncategorizedSpellTests
{
    private const int Saves = 0;
    private const int Fails = 999;

    private const int StartRoom = 3000;
    private const int FarRoom = 3100;

    private const int StuckVnum = 2400;
    private const int LootVnum = 3200;
    private const int StoneVnum = 3300;
    private const int CorpseVnum = 3400;

    private const int ZombieVnum = 3174;
    private const int AnimateVnum = 3175;
    private const int DemonVnum = 3181;

    [Fact]
    public void Find_ResolvesEverySpellThatWaitedUntilLast()
    {
        int[] slots =
        [
            SpellSlots.CallLightning,
            SpellSlots.FaerieFog,
            SpellSlots.Gate,
            SpellSlots.AcidBreath,
            SpellSlots.FireBreath,
            SpellSlots.FrostBreath,
            SpellSlots.GasBreath,
            SpellSlots.LightningBreath,
            SpellSlots.GeneralPurpose,
            SpellSlots.HighExplosive,
            SpellSlots.Animate,
            SpellSlots.Conjure,
            SpellSlots.FloatingDisc,
            SpellSlots.Resurrect,
            SpellSlots.Empower,
            SpellSlots.Transport,
        ];

        Assert.All(slots, slot =>
        {
            Assert.True(slot > 0);
            Assert.NotNull(Spells.Find(slot));
        });
    }

    [Fact]
    public void CallLightning_RefusesARoofOverTheCastersHead()
    {
        Harness harness = Setup(Sky.Lightning, flags: RoomFlags.Indoors);
        Character caster = harness.Caster;

        Cast(harness, SpellSlots.CallLightning, level: 20);

        Assert.Contains("You must be out of doors.", harness.Sink.TextFor(caster));
    }

    [Fact]
    public void CallLightning_RefusesClearWeather()
    {
        Harness harness = Setup(Sky.Cloudy);

        Cast(harness, SpellSlots.CallLightning, level: 20);

        Assert.Contains("You need bad weather.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void CallLightning_StrikesTheOtherSideOfTheLineOnly()
    {
        Harness harness = Setup(Sky.Lightning);
        Room room = harness.Caster.InRoom!;

        Character monster = CommandFixtures.CreateMobile(harness.World, "goblin", "a goblin", room);
        Character ally = CommandFixtures.CreatePlayer(harness.World, "Ally", room, level: 20);
        monster.Vitals.MaxHit = 500;
        monster.Vitals.Hit = 500;
        ally.Vitals.MaxHit = 500;
        ally.Vitals.Hit = 500;

        Cast(harness, SpellSlots.CallLightning, level: 20);

        Assert.True(monster.Vitals.Hit < 500);
        Assert.Equal(500, ally.Vitals.Hit);
        Assert.Contains("strikes your foes!", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void FaerieFog_RevealsEveryoneWhoFailsToSaveExceptTheCaster()
    {
        Harness harness = Setup(Sky.Cloudy);
        Character caster = harness.Caster;

        Character hidden = CommandFixtures.CreatePlayer(harness.World, "Hidden", caster.InRoom!, level: 10);
        hidden.AffectedBy |= AffectedBy.Hide | AffectedBy.Sneak;
        hidden.ShieldedBy |= ShieldFlags.Invisible;
        caster.AffectedBy |= AffectedBy.Hide;

        Cast(harness, SpellSlots.FaerieFog, level: 20);

        Assert.Equal(AffectedBy.None, hidden.AffectedBy & (AffectedBy.Hide | AffectedBy.Sneak));
        Assert.Equal(ShieldFlags.None, hidden.ShieldedBy & ShieldFlags.Invisible);
        Assert.Contains("You are revealed!", harness.Sink.TextFor(hidden));

        // The caster conjures the fog over their own head and is not revealed by it.
        Assert.NotEqual(0UL, (ulong)(caster.AffectedBy & AffectedBy.Hide));
    }

    [Fact]
    public void FaerieFog_LeavesWhoeverSavesAlone()
    {
        Harness harness = Setup(Sky.Cloudy, roll: Saves);

        Character hidden = CommandFixtures.CreatePlayer(harness.World, "Hidden", harness.Caster.InRoom!, level: 10);
        hidden.AffectedBy |= AffectedBy.Hide;

        Cast(harness, SpellSlots.FaerieFog, level: 20);

        Assert.NotEqual(0UL, (ulong)(hidden.AffectedBy & AffectedBy.Hide));
        Assert.DoesNotContain("You are revealed!", harness.Sink.TextFor(hidden));
    }

    [Fact]
    public void FaerieFog_SkipsStaffByTheirInvisibilityLevel()
    {
        Harness harness = Setup(Sky.Cloudy);

        Character wizened = CommandFixtures.CreatePlayer(harness.World, "Wizened", harness.Caster.InRoom!, level: 102);
        wizened.InvisLevel = 1;
        wizened.AffectedBy |= AffectedBy.Hide;

        Cast(harness, SpellSlots.FaerieFog, level: 20);

        Assert.NotEqual(0UL, (ulong)(wizened.AffectedBy & AffectedBy.Hide));
    }

    [Fact]
    public void Gate_TakesTheCasterToTheTarget()
    {
        Harness harness = Setup(Sky.Cloudy, argument: "target");
        Room destination = harness.World.GetRoom(FarRoom)!;

        CommandFixtures.CreatePlayer(harness.World, "Target", destination, level: 10);

        Cast(harness, SpellSlots.Gate, level: 20);

        Assert.Same(destination, harness.Caster.InRoom);
        Assert.Contains("You step through a gate and vanish.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void Gate_RefusesANoRecallRoom()
    {
        Harness harness = Setup(Sky.Cloudy, flags: RoomFlags.NoRecall, argument: "target");

        CommandFixtures.CreatePlayer(harness.World, "Target", harness.World.GetRoom(FarRoom)!, level: 10);

        Cast(harness, SpellSlots.Gate, level: 20);

        Assert.Same(harness.World.GetRoom(StartRoom), harness.Caster.InRoom);
        Assert.Contains("You failed.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void Gate_RefusesATargetThreeLevelsAboveTheCast()
    {
        Harness harness = Setup(Sky.Cloudy, argument: "target");

        CommandFixtures.CreatePlayer(harness.World, "Target", harness.World.GetRoom(FarRoom)!, level: 23);

        Cast(harness, SpellSlots.Gate, level: 20);

        Assert.Same(harness.World.GetRoom(StartRoom), harness.Caster.InRoom);
        Assert.Contains("You failed.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void Gate_RefusesANameItCannotFind()
    {
        Harness harness = Setup(Sky.Cloudy, argument: "nobody");

        Cast(harness, SpellSlots.Gate, level: 20);

        Assert.Same(harness.World.GetRoom(StartRoom), harness.Caster.InRoom);
        Assert.Contains("You failed.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void FloatingDisc_RaisesADiscAndWearsItInTheFloatSlot()
    {
        Harness harness = Setup(Sky.Cloudy);
        Character caster = harness.Caster;

        caster.Level = 20;

        Cast(harness, SpellSlots.FloatingDisc, level: 20);

        GameObject disc = Assert.Single(
            harness.World.GameObjects,
            item => item.Prototype.Vnum == ObjectVnums.Disc);

        Assert.Equal(200, disc.Value[0]);
        Assert.Equal(100, disc.Value[3]);
        Assert.Same(caster, disc.CarriedBy);
        Assert.Equal(WearSlots.Float, disc.WearLoc);
        Assert.InRange(disc.Timer, 30, 40);
        Assert.Contains("You create a floating disc.", harness.Sink.TextFor(caster));
    }

    [Fact]
    public void FloatingDisc_RefusesWhenTheFloatSlotCannotBeRemoved()
    {
        Harness harness = Setup(Sky.Cloudy);
        Character caster = harness.Caster;

        GameObject stuck = Carry(harness.World, caster, StuckVnum);
        stuck.ExtraFlags |= ExtraFlags.NoRemove;
        Assert.True(caster.Wear(stuck, WearSlots.Float));

        Cast(harness, SpellSlots.FloatingDisc, level: 20);

        Assert.DoesNotContain(
            harness.World.GameObjects,
            item => item.Prototype.Vnum == ObjectVnums.Disc);

        Assert.Contains("You can't remove ", harness.Sink.TextFor(caster));
    }

    [Fact]
    public void Empower_RefusesANameItCannotFind()
    {
        Harness harness = Setup(Sky.Cloudy, argument: "nonsense");

        Cast(harness, SpellSlots.Empower, level: 20);

        Assert.Contains("What spell do you wish to bind?", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void Empower_RefusesToBindItself()
    {
        Harness harness = Setup(Sky.Cloudy, argument: "empower");

        Teach(harness.Caster, SpellSlots.Empower);

        Cast(harness, SpellSlots.Empower, level: 20);

        Assert.Contains("You failed.", harness.Sink.TextFor(harness.Caster));
        Assert.DoesNotContain(
            harness.World.GameObjects,
            item => item.Prototype.Vnum is ObjectVnums.Potion or ObjectVnums.Scroll);
    }

    [Fact]
    public void Empower_BindsADefensiveSpellIntoAPotion()
    {
        Harness harness = Setup(Sky.Cloudy, argument: "armor");
        Character caster = harness.Caster;

        Teach(caster, SpellSlots.Empower);
        Teach(caster, SpellSlots.Armor);

        short before = caster.Vitals.Mana;

        Cast(harness, SpellSlots.Empower, level: 20);

        GameObject potion = Assert.Single(
            harness.World.GameObjects,
            item => item.Prototype.Vnum == ObjectVnums.Potion);

        Assert.Same(caster, potion.CarriedBy);
        Assert.Equal(caster.Level, potion.Value[0]);
        Assert.Equal(SpellSlots.Armor, potion.Value[1]);
        Assert.Equal(caster.Level - 5, potion.Level);
        Assert.EndsWith("armor", potion.ShortDescription, StringComparison.Ordinal);
        Assert.True(caster.Vitals.Mana < before);
        Assert.Contains("You create a potion of armor!", harness.Sink.TextFor(caster));
    }

    [Fact]
    public void Empower_BindsAnOffensiveSpellIntoAScroll()
    {
        Harness harness = Setup(Sky.Cloudy, argument: "blindness");

        Teach(harness.Caster, SpellSlots.Empower);
        Teach(harness.Caster, SpellSlots.Blindness);

        Cast(harness, SpellSlots.Empower, level: 20);

        GameObject scroll = Assert.Single(
            harness.World.GameObjects,
            item => item.Prototype.Vnum == ObjectVnums.Scroll);

        Assert.Equal(SpellSlots.Blindness, scroll.Value[1]);
        Assert.Contains("You create a scroll of blindness!", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void Empower_RefusesWhenTheManaIsNotThere()
    {
        Harness harness = Setup(Sky.Cloudy, argument: "armor");

        Teach(harness.Caster, SpellSlots.Empower);
        Teach(harness.Caster, SpellSlots.Armor);
        harness.Caster.Vitals.Mana = 0;

        Cast(harness, SpellSlots.Empower, level: 20);

        Assert.Contains("You do not have enough mana.", harness.Sink.TextFor(harness.Caster));
        Assert.DoesNotContain(
            harness.World.GameObjects,
            item => item.Prototype.Vnum == ObjectVnums.Potion);
    }

    [Fact]
    public void Resurrect_RefusesWithoutACorpse()
    {
        Harness harness = Setup(Sky.Cloudy);

        Cast(harness, SpellSlots.Resurrect, level: 20);

        Assert.Contains("There's no corpse here.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void Resurrect_RefusesWhenTheCasterAlreadyHasAPet()
    {
        Harness harness = Setup(Sky.Cloudy);

        PlaceCorpse(harness);
        harness.Caster.Pet = CommandFixtures.CreateMobile(harness.World, "dog", "a dog", harness.Caster.InRoom!);

        Cast(harness, SpellSlots.Resurrect, level: 20);

        Assert.Contains("You failed.", harness.Sink.TextFor(harness.Caster));
        Assert.DoesNotContain(harness.World.Characters, pet => pet.ShortDescription == "a zombie");
    }

    [Fact]
    public void Resurrect_TurnsTheCorpseIntoAZombie()
    {
        Harness harness = Setup(Sky.Cloudy);
        Character caster = harness.Caster;

        caster.Name = "necromancer";
        GameObject corpse = PlaceCorpse(harness);
        GameObject loot = Make(harness.World, LootVnum);
        loot.MoveInto(corpse);

        Cast(harness, SpellSlots.Resurrect, level: 20);

        Character pet = Assert.IsType<Character>(caster.Pet);

        Assert.Equal(15, pet.Level);
        Assert.Equal(15 * 15, pet.Vitals.MaxHit);
        Assert.Same(caster, pet.Leader);
        Assert.Same(caster.InRoom, pet.InRoom);
        Assert.NotEqual(0UL, (ulong)(pet.AffectedBy & AffectedBy.Charm));
        Assert.NotEqual(0UL, (ulong)(pet.Act & ActFlags.Pet));
        Assert.Equal("the zombie of a goblin", pet.ShortDescription);

        // The source strips the last twelve characters and appends a new tail, so what is left
        // of "lies here.\n\r" is the space in front of it.
        Assert.StartsWith("The zombie of a goblin", pet.LongDescription, StringComparison.Ordinal);
        Assert.EndsWith("standing here.\n\r", pet.LongDescription, StringComparison.Ordinal);
        Assert.Contains("The mark of necromancer is on it's forehead.", pet.Description);

        // The body is gone and what it held is on the floor rather than on the pet.
        Assert.DoesNotContain(corpse, harness.World.GameObjects);
        Assert.Same(caster.InRoom, loot.InRoom);
        Assert.Same(harness.World.GetRoom(StartRoom), loot.InRoom);
        Assert.Contains("stands up and starts following you.", harness.Sink.TextFor(caster));
    }

    [Fact]
    public void Conjure_RefusesWithoutTheComponent()
    {
        Harness harness = Setup(Sky.Cloudy);

        Cast(harness, SpellSlots.Conjure, level: 20);

        Assert.Null(harness.Caster.Pet);
        Assert.Contains("You lack the proper component for this spell.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void Conjure_SpendsOneChargeAndCallsUpADemon()
    {
        Harness harness = Setup(Sky.Cloudy);
        Character caster = harness.Caster;

        caster.Level = 20;
        GameObject stone = Hold(harness.World, caster, StoneVnum, charges: 2);

        Cast(harness, SpellSlots.Conjure, level: 20);

        Character pet = Assert.IsType<Character>(caster.Pet);

        Assert.Equal(1, stone.Value[0]);
        Assert.Equal(20, pet.Level);
        Assert.Equal(20 * 30, pet.Vitals.MaxHit);
        Assert.Equal(10, pet.ArmorClass[0]);
        Assert.Equal(6, pet.ArmorClass[3]);
        Assert.Same(caster, pet.Leader);
        Assert.Contains("It flares brightly and", harness.Sink.TextFor(caster));
    }

    [Fact]
    public void Conjure_DestroysAnExhaustedStoneInsteadOfCallingNothing()
    {
        Harness harness = Setup(Sky.Cloudy);
        Character caster = harness.Caster;

        GameObject stone = Hold(harness.World, caster, StoneVnum, charges: 0);

        Cast(harness, SpellSlots.Conjure, level: 20);

        Assert.Null(caster.Pet);
        Assert.DoesNotContain(stone, harness.World.GameObjects);
        Assert.Contains("It flares brightly and explodes into dust.", harness.Sink.TextFor(caster));
    }

    [Fact]
    public void Animate_RefusesAnythingThatIsNotABodyPart()
    {
        Harness harness = Setup(Sky.Cloudy);

        GameObject rock = Carry(harness.World, harness.Caster, LootVnum);

        Cast(harness, SpellSlots.Animate, level: 20, target: rock);

        Assert.Contains("That's not a body part!", harness.Sink.TextFor(harness.Caster));
        Assert.Null(harness.Caster.Pet);
    }

    [Fact]
    public void Animate_NamesThePetAfterThePart()
    {
        Harness harness = Setup(Sky.Cloudy);
        Character caster = harness.Caster;

        GameObject arm = Carry(harness.World, caster, ObjectVnums.SlicedArm);
        arm.Keywords = "arm severed";
        arm.ShortDescription = "a severed arm";
        arm.Description = "A severed arm lies here.\n\r";

        Cast(harness, SpellSlots.Animate, level: 20, target: arm);

        Character pet = Assert.IsType<Character>(caster.Pet);

        Assert.Equal("arm severed", pet.Name);
        Assert.Equal("a severed arm", pet.ShortDescription);
        Assert.StartsWith("A severed arm", pet.LongDescription, StringComparison.Ordinal);
        Assert.EndsWith("floating here.\n\r", pet.LongDescription, StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(pet.AffectedBy & AffectedBy.Charm));
        Assert.DoesNotContain(arm, harness.World.GameObjects);
        Assert.Contains("floats up and starts following you.", harness.Sink.TextFor(caster));
    }

    [Fact]
    public void GeneralPurpose_StaysInsideItsRange()
    {
        Harness harness = Setup(Sky.Cloudy, roll: Saves);
        Character victim = FreshVictim(harness);

        Cast(harness, SpellSlots.GeneralPurpose, level: 20, victim: victim);

        // Twenty-five to one hundred, halved on a save.
        Assert.InRange(500 - victim.Vitals.Hit, 12, 50);
    }

    [Fact]
    public void HighExplosive_HitsHarderThanTheOtherGun()
    {
        Harness harness = Setup(Sky.Cloudy, roll: Saves);
        Character victim = FreshVictim(harness);

        Cast(harness, SpellSlots.HighExplosive, level: 20, victim: victim);

        // Thirty to one hundred and twenty, halved on a save.
        Assert.InRange(500 - victim.Vitals.Hit, 15, 60);
    }

    [Fact]
    public void Transport_DoesNothingAtAll()
    {
        Harness harness = Setup(Sky.Cloudy);
        Room start = harness.Caster.InRoom!;
        GameObject carried = Carry(harness.World, harness.Caster, LootVnum);

        Cast(harness, SpellSlots.Transport, level: 20, target: carried);

        Assert.Same(start, harness.Caster.InRoom);
        Assert.Same(harness.Caster, carried.CarriedBy);
        Assert.Equal("", harness.Sink.Text);
    }

    private static void Cast(
        Harness harness,
        int slot,
        int level,
        Character? victim = null,
        GameObject? target = null) =>
        Spells.Find(slot)!(harness.Context, slot, level, harness.Caster, victim, target);

    private static Character FreshVictim(Harness harness)
    {
        // A mobile rather than a player: the port refuses player-against-player damage unless
        // both sides are in warring clans.
        Character victim = CommandFixtures.CreateMobile(
            harness.World,
            "goblin",
            "a goblin",
            harness.Caster.InRoom!);

        victim.Vitals.MaxHit = 500;
        victim.Vitals.Hit = 500;
        return victim;
    }

    /// <summary>
    /// Grants a spell to the caster the way a mage learns one: the class that knows it at the
    /// lowest level, plus a full learned percentage.
    /// </summary>
    /// <param name="caster">Character casting.</param>
    /// <param name="slot">Skill slot to learn.</param>
    private static void Teach(Character caster, int slot)
    {
        caster.Class = 0;
        caster.Level = 40;
        caster.SetLearned(slot, 100);
        caster.Vitals.MaxMana = 500;
        caster.Vitals.Mana = 500;
    }

    private static Harness Setup(
        Sky sky,
        RoomFlags flags = RoomFlags.None,
        int roll = Fails,
        string argument = "")
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(StartRoom, flags: flags),
            CommandFixtures.CreateRoomData(FarRoom));

        RegisterPrototypes(world);

        world.Weather.Sky = sky;

        Character caster = CommandFixtures.CreatePlayer(world, "Caster", world.GetRoom(StartRoom)!, level: 20);
        RecordingSink sink = new();
        ScriptedRandom random = new(roll);

        return new Harness(
            world,
            caster,
            sink,
            new SpellContext(world, sink, random, new Fight(world, sink, random), argument));
    }

    private static void RegisterPrototypes(MudWorld world)
    {
        Register(world, ObjectVnums.Disc);
        Register(world, ObjectVnums.Potion);
        Register(world, ObjectVnums.Scroll);
        Register(world, ObjectVnums.SlicedArm);
        Register(world, LootVnum);
        Register(world, StuckVnum, keywords: "bag", itemType: ItemTypes.Container);
        Register(world, StoneVnum, itemType: ItemTypes.DemonStone);

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = CorpseVnum,
            Name = "corpse",
            ShortDescription = "the corpse of a goblin",
            Description = "The corpse of a goblin lies here.\n\r",
            ItemType = ItemTypes.CorpseNpc,
            Level = 10,
            Value = new int[ObjectData.ValueCount],
        });

        world.AddArea(new Area(new AreaHeader
        {
            FileName = "pets.are",
            Name = "Pets",
            MinVnum = 3000,
            MaxVnum = 3999,
        })
        {
            Mobiles =
            [
                Pet(ZombieVnum, "zombie"),
                Pet(AnimateVnum, "animated arm"),
                Pet(DemonVnum, "demon"),
            ],
        });
    }

    private static void Register(MudWorld world, int vnum, string keywords = "item", int itemType = ItemTypes.Trash) =>
        world.AddObjectPrototype(new ObjectData
        {
            Vnum = vnum,
            Name = keywords,
            ShortDescription = "an item",
            Description = "Something lies here.\n\r",
            ItemType = itemType,
            WearFlags = WearFlags.Take | WearFlags.WearFloat | WearFlags.Hold,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

    private static MobileData Pet(int vnum, string name) => new()
    {
        Vnum = vnum,
        PlayerName = name,
        ShortDescription = $"a {name}",
        LongDescription = $"A {name} stands here.\n\r",
        Description = $"A {name}.\n\r",
        Act = ActFlags.IsNpc,
        Level = 5,
        Hit = new DiceRoll(1, 10, 10),
        Mana = new DiceRoll(1, 10, 10),
        Damage = new DiceRoll(1, 4, 0),
        ArmorClass = [0, 0, 0, 0],
    };

    private static GameObject Make(MudWorld world, int vnum)
    {
        GameObject item = GameObject.FromPrototype(world.GetObjectPrototype(vnum)!);
        world.AddGameObject(item);
        return item;
    }

    private static GameObject Carry(MudWorld world, Character owner, int vnum)
    {
        GameObject item = Make(world, vnum);
        owner.AddCarried(item);
        return item;
    }

    private static GameObject Hold(MudWorld world, Character owner, int vnum, int charges)
    {
        GameObject item = Carry(world, owner, vnum);
        item.Value[0] = charges;

        if (!owner.Wear(item, WearSlots.Hold))
        {
            throw new InvalidOperationException("The component could not be held.");
        }

        return item;
    }

    private static GameObject PlaceCorpse(Harness harness)
    {
        GameObject corpse = Make(harness.World, CorpseVnum);
        corpse.MoveToRoom(harness.Caster.InRoom!);
        return corpse;
    }

    private sealed record Harness(MudWorld World, Character Caster, RecordingSink Sink, SpellContext Context);
}
