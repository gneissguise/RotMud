using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Wearing an object: the armour contribution, the affects a prototype or an instance carries,
/// and the light count, all undone exactly on removal.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class EquipmentAffectTests
{
    [Fact]
    public void Wear_SubtractsArmourFromAllFourSlots()
    {
        (MudWorld world, Character ch, Room room) = Room();
        GameObject plate = Armour(world, ch, WearFlags.WearBody, [10, 10, 10, 10]);

        Assert.True(ch.Wear(plate, WearSlots.Body));

        // A body covering counts triple.
        for (int slot = 0; slot < 4; slot++)
        {
            Assert.Equal(-30, ch.ArmorClass[slot]);
        }

        _ = room;
    }

    [Fact]
    public void Wear_HeadDoublesAndLegsCountFaceValue()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject helm = Armour(world, ch, WearFlags.WearHead, [5, 5, 5, 5]);
        GameObject greaves = Armour(world, ch, WearFlags.WearLegs, [5, 5, 5, 5]);

        Assert.True(ch.Wear(helm, WearSlots.Head));
        Assert.True(ch.Wear(greaves, WearSlots.Legs));

        Assert.Equal(-15, ch.ArmorClass[0]);
    }

    [Fact]
    public void Wear_ANonArmourObjectContributesNothing()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject torch = new(new ObjectData
        {
            Vnum = 3500,
            Name = "torch",
            ShortDescription = "a torch",
            Description = "",
            ItemType = ItemTypes.Light,
            WearFlags = WearFlags.Take,
            Value = [0, 0, 50, 0, 0],
        });

        world.AddGameObject(torch);
        ch.AddCarried(torch);

        Assert.True(ch.Wear(torch, WearSlots.Light));
        Assert.Equal(0, ch.ArmorClass[0]);
    }

    [Fact]
    public void Wear_AppliesThePrototypeAffectsAndUnwearUndoesThem()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject ring = new(new ObjectData
        {
            Vnum = 3501,
            Name = "ring",
            ShortDescription = "a silver ring",
            Description = "",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearFinger,
            Value = [2, 2, 2, 2, 0],
            Affects =
            [
                new AffectData
                {
                    Where = AffectWhere.Object,
                    Location = ApplyLocations.HitRoll,
                    Modifier = 3,
                },
                new AffectData
                {
                    Where = AffectWhere.Object,
                    Location = ApplyLocations.Constitution,
                    Modifier = 1,
                },
            ],
        });

        world.AddGameObject(ring);
        ch.AddCarried(ring);

        Assert.True(ch.Wear(ring, WearSlots.FingerLeft));
        Assert.Equal(3, ch.HitRoll);
        Assert.Equal(14, ch.GetCurrentStat(Stats.Constitution));

        Assert.True(ch.Unwear(ring));
        Assert.Equal(0, ch.HitRoll);
        Assert.Equal(13, ch.GetCurrentStat(Stats.Constitution));
        Assert.Equal(0, ch.ArmorClass[0]);
    }

    [Fact]
    public void Wear_AnEnchantedObjectIgnoresItsPrototypeList()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject ring = new(new ObjectData
        {
            Vnum = 3502,
            Name = "ring",
            ShortDescription = "a silver ring",
            Description = "",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearFinger,
            Affects =
            [
                new AffectData
                {
                    Where = AffectWhere.Object,
                    Location = ApplyLocations.HitRoll,
                    Modifier = 3,
                },
            ],
        })
        {
            Enchanted = true,
        };

        world.AddGameObject(ring);
        ch.AddCarried(ring);

        Assert.True(ch.Wear(ring, WearSlots.FingerLeft));
        Assert.Equal(0, ch.HitRoll);
    }

    [Fact]
    public void Wear_AppliesAnInstanceAffectAndUnwearRemovesIt()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject cloak = Armour(world, ch, WearFlags.WearAbout, [0, 0, 0, 0]);

        AffectEngine.AddToObject(cloak, new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.Bless,
            Level = 10,
            Duration = 16,
            Location = ApplyLocations.Saves,
            Modifier = -1,
            BitVector = (ulong)ExtraFlags.Bless,
        });

        Assert.True(ch.Wear(cloak, WearSlots.About));
        Assert.Equal(-1, ch.SavingThrow);

        Assert.True(ch.Unwear(cloak));
        Assert.Equal(0, ch.SavingThrow);
    }

    [Fact]
    public void Wear_ALitLightRaisesTheRoomCountAndUnwearLowersIt()
    {
        (MudWorld world, Character ch, Room room) = Room();
        GameObject torch = new(new ObjectData
        {
            Vnum = 3503,
            Name = "torch",
            ShortDescription = "a torch",
            Description = "",
            ItemType = ItemTypes.Light,
            WearFlags = WearFlags.Take,
            Value = [0, 0, 50, 0, 0],
        });

        world.AddGameObject(torch);
        ch.AddCarried(torch);

        Assert.True(ch.Wear(torch, WearSlots.Light));
        Assert.Equal(1, room.Light);

        Assert.True(ch.Unwear(torch));
        Assert.Equal(0, room.Light);
    }

    [Fact]
    public void Moving_CarriesALitLightIntoTheNextRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Room from = world.GetRoom(3001)!;
        Room to = world.GetRoom(3002)!;
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", from, level: 10);

        GameObject torch = new(new ObjectData
        {
            Vnum = 3504,
            Name = "torch",
            ShortDescription = "a torch",
            Description = "",
            ItemType = ItemTypes.Light,
            WearFlags = WearFlags.Take,
            Value = [0, 0, 50, 0, 0],
        });

        world.AddGameObject(torch);
        ch.AddCarried(torch);

        Assert.True(ch.Wear(torch, WearSlots.Light));
        Assert.Equal(1, from.Light);

        ch.MoveToRoom(to);

        // char_from_room hands the old room's count back, so a torch carried west lights the
        // next room instead of leaving a phantom light behind.
        Assert.Equal(0, from.Light);
        Assert.Equal(1, to.Light);
    }

    [Fact]
    public void Moving_ABurnedOutLightChangesNothing()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Room from = world.GetRoom(3001)!;
        Room to = world.GetRoom(3002)!;
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", from, level: 10);

        GameObject torch = new(new ObjectData
        {
            Vnum = 3505,
            Name = "torch",
            ShortDescription = "a dead torch",
            Description = "",
            ItemType = ItemTypes.Light,
            WearFlags = WearFlags.Take,
            Value = [0, 0, 0, 0, 0],
        });

        world.AddGameObject(torch);
        ch.AddCarried(torch);

        Assert.True(ch.Wear(torch, WearSlots.Light));
        Assert.Equal(0, from.Light);

        ch.MoveToRoom(to);

        Assert.Equal(0, from.Light);
        Assert.Equal(0, to.Light);
    }

    [Fact]
    public void Wear_RefusesASlotThatIsAlreadyFull()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject first = Armour(world, ch, WearFlags.WearBody, [1, 1, 1, 1]);
        GameObject second = Armour(world, ch, WearFlags.WearBody, [2, 2, 2, 2]);

        Assert.True(ch.Wear(first, WearSlots.Body));
        Assert.False(ch.Wear(second, WearSlots.Body));
    }

    [Fact]
    public void Bless_AnObjectSetsTheFlagAndStoresTheAffect()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);

        CastBless(world, ch, sword, scripted: 0);

        Assert.True((sword.ExtraFlags & ExtraFlags.Bless) != 0);
        Affect affect = Assert.Single(sword.Affects);
        Assert.Equal(SpellSlots.Bless, affect.Type);
        Assert.Equal(ApplyLocations.Saves, affect.Location);
        Assert.Equal(-1, affect.Modifier);
    }

    [Fact]
    public void Bless_RefusesAnObjectThatIsAlreadyBlessed()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);
        sword.ExtraFlags |= ExtraFlags.Bless;

        RecordingSink sink = CastBless(world, ch, sword, scripted: 0);

        Assert.Contains("is already blessed.", sink.TextFor(ch));
        Assert.Empty(sword.Affects);
    }

    [Fact]
    public void Bless_DispelsACurseOnTheObject()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);

        sword.ExtraFlags |= ExtraFlags.Evil;
        AffectEngine.AddToObject(sword, Curse(level: 5));

        RecordingSink sink = CastBless(world, ch, sword, scripted: 99);

        Assert.True((sword.ExtraFlags & ExtraFlags.Evil) == 0);
        Assert.Empty(sword.Affects);
        Assert.Contains("glows a pale blue", sink.TextFor(ch));
    }

    [Fact]
    public void Curse_AnObjectSetsEvilAndStoresTheAffect()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);

        CastCurse(world, ch, sword, scripted: 0);

        Assert.True((sword.ExtraFlags & ExtraFlags.Evil) != 0);
        Affect affect = Assert.Single(sword.Affects);
        Assert.Equal(SpellSlots.Curse, affect.Type);
        Assert.Equal(1, affect.Modifier);
    }

    [Fact]
    public void Fireproof_SetsTheFlagAndRefusesASecondCast()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);

        RecordingSink first = CastFireproof(world, ch, sword, scripted: 1);
        Assert.True((sword.ExtraFlags & ExtraFlags.BurnProof) != 0);
        Assert.Contains("You protect", first.TextFor(ch));

        RecordingSink second = CastFireproof(world, ch, sword, scripted: 1);
        Assert.Contains("already protected from burning", second.TextFor(ch));
    }

    [Fact]
    public void RemoveCurse_ClearsANoDropFlag()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);
        sword.ExtraFlags |= ExtraFlags.NoDrop | ExtraFlags.NoRemove;
        ch.AddCarried(sword);

        RecordingSink sink = CastRemoveCurse(world, ch, target: sword, scripted: 99);

        Assert.True((sword.ExtraFlags & (ExtraFlags.NoDrop | ExtraFlags.NoRemove)) == 0);
        Assert.Contains("glows blue", sink.TextFor(ch));
    }

    [Fact]
    public void RemoveCurse_RefusesANoUncurseObject()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);
        sword.ExtraFlags |= ExtraFlags.NoDrop | ExtraFlags.NoUncurse;
        ch.AddCarried(sword);

        RecordingSink sink = CastRemoveCurse(world, ch, target: sword, scripted: 99);

        Assert.True((sword.ExtraFlags & ExtraFlags.NoDrop) != 0);
        Assert.Contains("beyond your power", sink.TextFor(ch));
    }

    [Fact]
    public void RemoveCurse_RefusesAnObjectThatCarriesNoCurse()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);
        ch.AddCarried(sword);

        RecordingSink sink = CastRemoveCurse(world, ch, target: sword, scripted: 99);

        Assert.Contains("There is no curse on", sink.TextFor(ch));
    }

    [Fact]
    public void RemoveCurse_LiftsTheFlagFromACarriedObject()
    {
        (MudWorld world, Character ch, _) = Room();
        GameObject sword = Sword(world, ch);
        sword.ExtraFlags |= ExtraFlags.NoDrop;
        ch.AddCarried(sword);

        RecordingSink sink = CastRemoveCurse(world, ch, target: null, scripted: 99);

        Assert.True((sword.ExtraFlags & ExtraFlags.NoDrop) == 0);
        Assert.Contains("glows blue", sink.TextFor(ch));
    }

    [Fact]
    public void Cast_BlessAnObjectThroughTheInterpreterReachesTheObjectBranch()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character ch = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);

        // A cleric, because bless is not a mage spell at any sane level.
        ch.Class = 1;
        ch.SetLearned(SpellSlots.Bless, 100);
        ch.Vitals.Mana = 200;
        ch.Vitals.MaxMana = 200;

        GameObject sword = Sword(world, ch);
        ch.AddCarried(sword);

        RecordingSink sink = new();
        CommandContext context = new(ch, world, sink, new ScriptedRandom(0));
        new Interpreter().Execute(context, "cast bless sword");

        Assert.True((sword.ExtraFlags & ExtraFlags.Bless) != 0);
        Assert.Contains("glows with a holy aura", sink.TextFor(ch));
    }

    private static Affect Curse(int level) => new()
    {
        Where = AffectWhere.Object,
        Type = SpellSlots.Curse,
        Level = level,
        Duration = 2 * level,
        Location = ApplyLocations.Saves,
        Modifier = 1,
        BitVector = (ulong)ExtraFlags.Evil,
    };

    private static RecordingSink CastBless(MudWorld world, Character ch, GameObject item, int scripted) =>
        Cast(world, ch, scripted, (context, fight) =>
            Spells.Bless(context, SpellSlots.Bless, 10, ch, null, item));

    private static RecordingSink CastCurse(MudWorld world, Character ch, GameObject item, int scripted) =>
        Cast(world, ch, scripted, (context, fight) =>
            Spells.Curse(context, SpellSlots.Curse, 10, ch, null, item));

    private static RecordingSink CastFireproof(MudWorld world, Character ch, GameObject item, int scripted) =>
        Cast(world, ch, scripted, (context, fight) =>
            Spells.Fireproof(context, SpellSlots.Fireproof, 8, ch, null, item));

    private static RecordingSink CastRemoveCurse(
        MudWorld world,
        Character ch,
        GameObject? target,
        int scripted) =>
        Cast(world, ch, scripted, (context, fight) =>
            Spells.RemoveCurse(context, SpellSlots.RemoveCurse, 10, ch, target is null ? ch : null, target));

    private static RecordingSink Cast(
        MudWorld world,
        Character ch,
        int scripted,
        Action<SpellContext, Fight> routine)
    {
        RecordingSink sink = new();
        ScriptedRandom random = new(scripted);
        Fight fight = new(world, sink, random);
        SpellContext context = new(world, sink, random, fight);

        routine(context, fight);

        return sink;
    }

    private static (MudWorld World, Character Character, Room Room) Room()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level: 10);

        return (world, ch, room);
    }

    private static GameObject Armour(MudWorld world, Character owner, WearFlags wear, int[] values)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 3510,
            Name = "plate",
            ShortDescription = "a steel plate",
            Description = "",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | wear,
            Value = [values[0], values[1], values[2], values[3], 0],
        });

        world.AddGameObject(item);
        owner.AddCarried(item);

        return item;
    }

    private static GameObject Sword(MudWorld world, Character owner)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 3511,
            Name = "sword",
            ShortDescription = "a long sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Value = [WeaponTypes.Sword, 2, 6, 3, 0],
            Level = 5,
        });

        world.AddGameObject(item);

        return item;
    }
}
