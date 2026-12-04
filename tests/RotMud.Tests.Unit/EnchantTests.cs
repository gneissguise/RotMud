using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The two enchantments, <c>spell_enchant_armor</c> and <c>spell_enchant_weapon</c>, through
/// both the routine and the <c>cast</c> verb.
/// </summary>
/// <remarks>
/// Both verbs are the same four-way roll, so the fixtures pin the failure percentage first and
/// then pick the roll that lands in the branch under test. Every branch is reachable only once
/// the piece carries something the enchantment cannot build on, which is why the destroy and
/// disenchant cases give the object a foreign affect.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class EnchantTests
{
    [Fact]
    public void EnchantArmor_RefusesSomethingThatIsNotArmour()
    {
        MudWorld world = World(out Character ch);
        GameObject sword = Item(world, 3302, ItemTypes.Weapon, "sword", "a sword");

        ch.AddCarried(sword);

        Assert.Contains("That isn't an armor.", Run(world, ch, sword, SpellSlots.EnchantArmor, 20, 49));
    }

    [Fact]
    public void EnchantArmor_RefusesAWornPiece()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");

        ch.AddCarried(vest);
        ch.SetWearLoc(vest, WearSlots.Body);

        Assert.Contains(
            "The item must be carried to be enchanted.",
            Run(world, ch, vest, SpellSlots.EnchantArmor, 20, 49));
    }

    [Fact]
    public void EnchantArmor_ImprovesTheArmourByOne()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");

        ch.AddCarried(vest);
        Run(world, ch, vest, SpellSlots.EnchantArmor, 20, 49);

        Affect enchantment = Assert.Single(
            vest.Affects,
            affect => affect.Location == ApplyLocations.ArmorClass);

        Assert.Equal(SpellSlots.EnchantArmor, enchantment.Type);
        Assert.Equal(-1, enchantment.Modifier);
        Assert.Equal(-1, enchantment.Duration);
        Assert.Equal(AffectWhere.Object, enchantment.Where);
        Assert.NotEqual(0UL, (ulong)(vest.ExtraFlags & ExtraFlags.Magic));
        Assert.Equal(0UL, (ulong)(vest.ExtraFlags & ExtraFlags.Glow));
        Assert.True(vest.Enchanted);
    }

    [Fact]
    public void EnchantArmor_ExceptionalRollImprovesByTwoAndGlows()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");

        ch.AddCarried(vest);
        Run(world, ch, vest, SpellSlots.EnchantArmor, 20, 98);

        Affect enchantment = Assert.Single(
            vest.Affects,
            affect => affect.Location == ApplyLocations.ArmorClass);

        Assert.Equal(-2, enchantment.Modifier);
        Assert.NotEqual(0UL, (ulong)(vest.ExtraFlags & ExtraFlags.Glow));
    }

    [Fact]
    public void EnchantArmor_ASoftRollDoesNothing()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");

        ForeignAffect(vest);
        ch.AddCarried(vest);

        // A foreign affect puts the failure at 25, so 11 to 25 is the "nothing happened" band.
        Assert.Contains("Nothing seemed to happen.", Run(world, ch, vest, SpellSlots.EnchantArmor, 20, 10));
        Assert.False(vest.Enchanted);
        Assert.Equal(0UL, (ulong)(vest.ExtraFlags & ExtraFlags.Magic));
    }

    [Fact]
    public void EnchantArmor_ABadRollStripsThePiece()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");

        ForeignAffect(vest);
        ch.AddCarried(vest);

        Run(world, ch, vest, SpellSlots.EnchantArmor, 20, 5);

        Assert.Empty(vest.Affects);
        Assert.Equal(ExtraFlags.None, vest.ExtraFlags);
        Assert.True(vest.Enchanted);
    }

    [Fact]
    public void EnchantArmor_AWorseRollDestroysThePiece()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");

        ForeignAffect(vest);
        ch.AddCarried(vest);

        Run(world, ch, vest, SpellSlots.EnchantArmor, 20, 0);

        Assert.DoesNotContain(vest, world.GameObjects);
        Assert.Null(ch.Carrying);
    }

    [Fact]
    public void EnchantArmor_RaisesTheObjectsLevelAndItsRealArmour()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");
        int before = ch.ArmorClass[0];

        vest.Level = 5;
        ch.AddCarried(vest);
        Run(world, ch, vest, SpellSlots.EnchantArmor, 20, 49);

        Assert.Equal(6, vest.Level);

        ch.Wear(vest, WearSlots.Body);

        // Three points from the piece's own value on the body slot, and one from the
        // enchantment's armour class affect.
        Assert.Equal(before - 4, ch.ArmorClass[0]);
    }

    [Fact]
    public void EnchantArmor_LiftsThePrototypesAffectsOntoTheObject()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest", prototypeBless: true);

        ch.AddCarried(vest);
        Run(world, ch, vest, SpellSlots.EnchantArmor, 20, 49);

        Assert.True(vest.Enchanted);
        Assert.Contains(vest.Affects, affect => affect.Type == SpellSlots.Bless);
        Assert.Contains(vest.Affects, affect => affect.Location == ApplyLocations.ArmorClass);
    }

    [Fact]
    public void EnchantWeapon_RefusesSomethingThatIsNotAWeapon()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");

        ch.AddCarried(vest);

        Assert.Contains("That isn't a weapon.", Run(world, ch, vest, SpellSlots.EnchantWeapon, 20, 49));
    }

    [Fact]
    public void EnchantWeapon_RaisesBothRolls()
    {
        MudWorld world = World(out Character ch);
        GameObject sword = Item(world, 3302, ItemTypes.Weapon, "sword", "a long sword");

        ch.AddCarried(sword);
        Run(world, ch, sword, SpellSlots.EnchantWeapon, 20, 49);

        Affect hit = Assert.Single(sword.Affects, affect => affect.Location == ApplyLocations.HitRoll);
        Affect dam = Assert.Single(sword.Affects, affect => affect.Location == ApplyLocations.DamRoll);

        Assert.Equal(1, hit.Modifier);
        Assert.Equal(1, dam.Modifier);
        Assert.Equal(SpellSlots.EnchantWeapon, hit.Type);
        Assert.Equal(-1, hit.Duration);
        Assert.NotEqual(0UL, (ulong)(sword.ExtraFlags & ExtraFlags.Magic));
        Assert.True(sword.Enchanted);
    }

    [Fact]
    public void EnchantWeapon_ExceptionalRollAddsTwoAndGlows()
    {
        MudWorld world = World(out Character ch);
        GameObject sword = Item(world, 3302, ItemTypes.Weapon, "sword", "a long sword");

        ch.AddCarried(sword);
        Run(world, ch, sword, SpellSlots.EnchantWeapon, 20, 98);

        Assert.Contains(sword.Affects, affect => affect.Location == ApplyLocations.HitRoll && affect.Modifier == 2);
        Assert.Contains(sword.Affects, affect => affect.Location == ApplyLocations.DamRoll && affect.Modifier == 2);
        Assert.NotEqual(0UL, (ulong)(sword.ExtraFlags & ExtraFlags.Glow));
    }

    [Fact]
    public void EnchantWeapon_ARollPastFourMakesItHum()
    {
        MudWorld world = World(out Character ch);
        GameObject sword = Item(world, 3302, ItemTypes.Weapon, "sword", "a long sword");

        AffectEngine.AddToObject(sword, new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.EnchantWeapon,
            Level = 10,
            Duration = -1,
            Location = ApplyLocations.DamRoll,
            Modifier = 4,
        });

        ch.AddCarried(sword);
        Run(world, ch, sword, SpellSlots.EnchantWeapon, 20, 49);

        Assert.Contains(sword.Affects, affect => affect.Location == ApplyLocations.DamRoll && affect.Modifier == 5);
        Assert.NotEqual(0UL, (ulong)(sword.ExtraFlags & ExtraFlags.Hum));
    }

    [Fact]
    public void EnchantWeapon_ABadRollStripsThePiece()
    {
        MudWorld world = World(out Character ch);
        GameObject sword = Item(world, 3302, ItemTypes.Weapon, "sword", "a long sword");

        ForeignAffect(sword);
        ch.AddCarried(sword);

        Run(world, ch, sword, SpellSlots.EnchantWeapon, 20, 5);

        Assert.Empty(sword.Affects);
        Assert.Equal(ExtraFlags.None, sword.ExtraFlags);
    }

    [Fact]
    public void EnchantWeapon_AWorseRollDestroysThePiece()
    {
        MudWorld world = World(out Character ch);
        GameObject sword = Item(world, 3302, ItemTypes.Weapon, "sword", "a long sword");

        ForeignAffect(sword);
        ch.AddCarried(sword);

        Run(world, ch, sword, SpellSlots.EnchantWeapon, 20, 0);

        Assert.DoesNotContain(sword, world.GameObjects);
        Assert.Null(ch.Carrying);
    }

    [Fact]
    public void Cast_EnchantsACarriedPieceEndToEnd()
    {
        MudWorld world = World(out Character ch, level: 40);
        GameObject vest = Armor(world, 3310, "vest", "a leather vest");

        ch.AddCarried(vest);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink, new ScriptedRandom(49)), "cast 'enchant armor' vest");

        Assert.Contains("shimmers with a gold aura", sink.TextFor(ch));
        Assert.True(vest.Enchanted);
    }

    [Fact]
    public void Cast_AsksWhatToEnchantWhenNothingIsNamed()
    {
        MudWorld world = World(out Character ch, level: 40);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink, new ScriptedRandom(49)), "cast 'enchant weapon'");

        Assert.Contains("What should the spell be cast upon?", sink.TextFor(ch));
    }

    [Fact]
    public void Cast_RefusesAnObjectTheCasterDoesNotCarry()
    {
        MudWorld world = World(out Character ch, level: 40);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink, new ScriptedRandom(49)), "cast 'enchant armor' vest");

        Assert.Contains("You are not carrying that.", sink.TextFor(ch));
    }

    private static MudWorld World(out Character ch, int level = 20)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        ch = CommandFixtures.CreatePlayer(world, "Caster", room, level);
        ch.Class = 0;
        ch.Vitals.MaxMana = 500;
        ch.Vitals.Mana = 500;
        ch.SetLearned(SpellSlots.EnchantArmor, 100);
        ch.SetLearned(SpellSlots.EnchantWeapon, 100);

        return world;
    }

    private static GameObject Item(
        MudWorld world,
        int vnum,
        int itemType,
        string name,
        string shortDescription,
        int[]? value = null)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "",
            ItemType = itemType,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            Level = 1,
            Value = value ?? [0, 0, 0, 0, 0],
        })
        {
            Level = 1,
        };

        world.AddGameObject(item);
        return item;
    }

    private static GameObject Armor(
        MudWorld world,
        int vnum,
        string name,
        string shortDescription,
        bool prototypeBless = false)
    {
        GameObject armour = new(new ObjectData
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            Level = 1,
            Value = [1, 1, 1, 1, 0],
            Affects = prototypeBless
                ?
                [
                    new AffectData
                    {
                        Where = AffectWhere.Object,
                        Type = SpellSlots.Bless,
                        Level = 10,
                        Duration = -1,
                        Location = ApplyLocations.Saves,
                        Modifier = -1,
                    },
                ]
                : [],
        })
        {
            Level = 1,
        };

        world.AddGameObject(armour);
        return armour;
    }

    /// <summary>Gives an object an affect the enchantment cannot build on.</summary>
    /// <param name="item">Object to change.</param>
    private static void ForeignAffect(GameObject item) =>
        AffectEngine.AddToObject(item, new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.Bless,
            Level = 10,
            Duration = -1,
            Location = ApplyLocations.Strength,
            Modifier = 1,
        });

    private static string Run(
        MudWorld world,
        Character ch,
        GameObject item,
        int skill,
        int level,
        int roll)
    {
        ArgumentNullException.ThrowIfNull(ch);
        ArgumentNullException.ThrowIfNull(item);

        SpellRoutine routine = Spells.Find(skill)
            ?? throw new InvalidOperationException($"No routine for skill {skill}.");

        RecordingSink sink = new();
        ScriptedRandom random = new(roll);

        routine(
            new SpellContext(world, sink, random, new Fight(world, sink, random)),
            skill,
            level,
            ch,
            null,
            item);

        return sink.Text;
    }
}
