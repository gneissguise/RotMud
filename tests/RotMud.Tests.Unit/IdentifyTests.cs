using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>spell_identify</c>.
/// </summary>
/// <remarks>
/// The routine makes no roll and changes nothing, so every case is a fixture plus a read of the
/// lines it wrote. The branches are the item-type blocks, the two ownership lines, and the two
/// apply loops, which differ in one place: the instance loop reports <c>TO_WEAPON</c> and the
/// prototype loop drops it into the source's <c>default</c>.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class IdentifyTests
{
    [Fact]
    public void Find_ResolvesIdentify()
    {
        Assert.True(SpellSlots.Identify > 0);
        Assert.NotNull(Spells.Find(SpellSlots.Identify));
    }

    [Fact]
    public void Identify_ReportsTheHeaderAndTheOwnershipLines()
    {
        MudWorld world = World(out Character ch);
        GameObject gem = Item(world, 3401, ItemTypes.Gem, "ruby", [], weight: 34, cost: 250, level: 7);

        IReadOnlyList<string> lines = Run(world, ch, gem);

        Assert.Equal("Object 'ruby' is type gem, extra flags none.", lines[0]);
        Assert.Equal("Weight is 3, value is 250, level is 7.", lines[1]);
        Assert.Equal(2, lines.Count);
    }

    [Fact]
    public void Identify_NamesTheWornExtraFlags()
    {
        MudWorld world = World(out Character ch);
        GameObject gem = Item(world, 3402, ItemTypes.Gem, "ruby");

        gem.ExtraFlags = ExtraFlags.Glow | ExtraFlags.Hum;

        Assert.Contains(
            "Object 'ruby' is type gem, extra flags glow hum.",
            Run(world, ch, gem));
    }

    [Fact]
    public void Identify_ListsTheSpellSlotsOfAScroll()
    {
        MudWorld world = World(out Character ch);
        GameObject scroll = Item(
            world,
            3403,
            ItemTypes.Scroll,
            "scroll",
            [12, SpellSlots.Armor, SpellSlots.Shield, -1, -1]);

        Assert.Contains("Level 12 spells of: 'armor' 'shield'.", Run(world, ch, scroll));
    }

    [Fact]
    public void Identify_ReportsTheChargesOfAWand()
    {
        MudWorld world = World(out Character ch);
        GameObject wand = Item(
            world,
            3404,
            ItemTypes.Wand,
            "wand",
            [15, 0, 4, SpellSlots.Fireball, 0]);

        Assert.Contains("Has 4 charges of level 15 'fireball'.", Run(world, ch, wand));
    }

    [Fact]
    public void Identify_NamesTheLiquidInADrinkContainer()
    {
        MudWorld world = World(out Character ch);
        GameObject flask = Item(world, 3405, ItemTypes.DrinkContainer, "flask", [0, 0, 2, 0, 0]);

        Assert.Contains("It holds burgundy-colored red wine.", Run(world, ch, flask));
    }

    [Fact]
    public void Identify_ReportsCapacityAndTheWeightMultiplierOfAContainer()
    {
        MudWorld world = World(out Character ch);
        GameObject sack = Item(
            world,
            3406,
            ItemTypes.Container,
            "sack",
            [50, ContainerFlags.Closeable | ContainerFlags.Closed, 0, 120, 75]);

        IReadOnlyList<string> lines = Run(world, ch, sack);

        Assert.Contains("Capacity: 50#  Maximum weight: 120#  flags: closable closed", lines);
        Assert.Contains("Weight multiplier: 75%", lines);
    }

    [Fact]
    public void Identify_KeepsTheDefaultMultiplierQuiet()
    {
        MudWorld world = World(out Character ch);
        GameObject sack = Item(world, 3407, ItemTypes.Container, "sack", [50, 0, 0, 120, 100]);

        Assert.DoesNotContain(
            Run(world, ch, sack),
            line => line.StartsWith("Weight multiplier:", StringComparison.Ordinal));
    }

    [Fact]
    public void Identify_TreatsAPitAsAContainer()
    {
        MudWorld world = World(out Character ch);
        GameObject pit = Item(world, 3408, ItemTypes.Pit, "pit", [500, 0, 0, 500, 100]);

        Assert.Contains("Capacity: 500#  Maximum weight: 500#  flags: none", Run(world, ch, pit));
    }

    [Fact]
    public void Identify_ReportsANewFormatWeaponAsDice()
    {
        MudWorld world = World(out Character ch);
        GameObject sword = Item(
            world,
            3409,
            ItemTypes.Weapon,
            "sword",
            [WeaponTypes.Sword, 2, 7, 0, 0]);

        IReadOnlyList<string> lines = Run(world, ch, sword);

        Assert.Contains("Weapon type is sword.", lines);
        Assert.Contains("Damage is 2d7 (average 8).", lines);
    }

    [Fact]
    public void Identify_ReportsAnOldFormatWeaponAsARange()
    {
        MudWorld world = World(out Character ch);
        GameObject spear = Item(
            world,
            3410,
            ItemTypes.Weapon,
            "spear",
            [WeaponTypes.Spear, 4, 9, 0, 0],
            newFormat: false);

        IReadOnlyList<string> lines = Run(world, ch, spear);

        Assert.Contains("Weapon type is spear/staff.", lines);
        Assert.Contains("Damage is 4 to 9 (average 6).", lines);
    }

    [Fact]
    public void Identify_ReportsAWeaponsFlags()
    {
        MudWorld world = World(out Character ch);
        GameObject axe = Item(
            world,
            3411,
            ItemTypes.Weapon,
            "axe",
            [WeaponTypes.Axe, 1, 6, 0, (int)WeaponFlags.Flaming]);

        Assert.Contains("Weapons flags: flaming", Run(world, ch, axe));
    }

    [Fact]
    public void Identify_HidesAClanWeaponsDamage()
    {
        MudWorld world = World(out Character ch);
        GameObject axe = Item(
            world,
            3412,
            ItemTypes.Weapon,
            "axe",
            [WeaponTypes.Axe, 1, 6, 0, 0],
            clan: 1);

        Assert.Contains("Damage is variable.", Run(world, ch, axe));
    }

    [Fact]
    public void Identify_ReportsAnArmoursFourClasses()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Item(world, 3413, ItemTypes.Armor, "vest", [3, 4, 5, 6, 0]);

        Assert.Contains(
            "Armor class is 3 pierce, 4 bash, 5 slash, and 6 vs. magic.",
            Run(world, ch, vest));
    }

    [Fact]
    public void Identify_HidesAClanArmoursClasses()
    {
        MudWorld world = World(out Character ch);
        GameObject vest = Item(world, 3414, ItemTypes.Armor, "vest", [3, 4, 5, 6, 0], clan: 1);

        Assert.Contains("Armor class is variable.", Run(world, ch, vest));
    }

    [Fact]
    public void Identify_NamesTheOwningClanAndTheClassThatMayUseIt()
    {
        MudWorld world = World(out Character ch);
        GameObject relic = Item(world, 3415, ItemTypes.Treasure, "relic", null, clan: 1, classIndex: 3);

        IReadOnlyList<string> lines = Run(world, ch, relic);

        ClanData clan = ClanTable.At(1);
        string bracket = clan.PlayerKill ? "B" : "M";

        Assert.Contains($"This object is owned by the [{{@{bracket}}}{clan.WhoName}] clan.", lines);
        Assert.Contains(
            $"This object may only be used by a {ClassTable.NameOf(3).ToString()}.",
            lines);
    }

    [Fact]
    public void Identify_PrintsAPrototypeApplyWithoutDuration()
    {
        MudWorld world = World(out Character ch);
        GameObject ring = Item(
            world,
            3416,
            ItemTypes.Jewelry,
            "ring",
            null,
            affects:
            [
                new AffectData
                {
                    Where = AffectWhere.Affects,
                    Location = ApplyLocations.HitRoll,
                    Modifier = 4,
                    BitVector = (ulong)AffectedBy.DetectInvis,
                },
            ]);

        IReadOnlyList<string> lines = Run(world, ch, ring);

        Assert.Contains("Affects hit roll by 4.", lines);
        Assert.Contains($"Adds {FlagNames.Affected(AffectedBy.DetectInvis)} affect.", lines);
    }

    [Fact]
    public void Identify_SkipsThePrototypeWhenTheObjectIsEnchanted()
    {
        MudWorld world = World(out Character ch);
        GameObject ring = Item(
            world,
            3417,
            ItemTypes.Jewelry,
            "ring",
            null,
            affects:
            [
                new AffectData
                {
                    Where = AffectWhere.Affects,
                    Location = ApplyLocations.HitRoll,
                    Modifier = 4,
                },
            ]);

        ring.Enchanted = true;

        Assert.DoesNotContain(
            Run(world, ch, ring),
            line => line.StartsWith("Affects hit roll", StringComparison.Ordinal));
    }

    [Fact]
    public void Identify_PrintsAnInstanceApplyWithItsHours()
    {
        MudWorld world = World(out Character ch);
        GameObject ring = Item(world, 3418, ItemTypes.Jewelry, "ring");

        ring.Affects.Add(new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.Bless,
            Level = 10,
            Duration = 6,
            Location = ApplyLocations.HitRoll,
            Modifier = 2,
            BitVector = (ulong)ExtraFlags.Bless,
        });

        IReadOnlyList<string> lines = Run(world, ch, ring);

        Assert.Contains("Affects hit roll by 2, 6 hours.", lines);
        Assert.Contains("Adds bless object flag.", lines);
    }

    [Fact]
    public void Identify_ReportsAPermanentInstanceApplyWithoutHours()
    {
        MudWorld world = World(out Character ch);
        GameObject ring = Item(world, 3419, ItemTypes.Jewelry, "ring");

        ring.Affects.Add(new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Armor,
            Level = 10,
            Duration = -1,
            Location = ApplyLocations.ArmorClass,
            Modifier = -20,
        });

        IReadOnlyList<string> lines = Run(world, ch, ring);

        Assert.Contains("Affects armor class by -20.", lines);
        Assert.DoesNotContain(lines, line => line.Contains(" hours.", StringComparison.Ordinal));
    }

    [Fact]
    public void Identify_RaisesAPrototypeWeaponApplyAsTheSourceDoes()
    {
        MudWorld world = World(out Character ch);
        GameObject axe = Item(
            world,
            3420,
            ItemTypes.Weapon,
            "axe",
            [WeaponTypes.Axe, 1, 6, 0, 0],
            affects:
            [
                new AffectData
                {
                    Where = AffectWhere.Weapon,
                    Location = ApplyLocations.HitRoll,
                    Modifier = 1,
                    BitVector = (ulong)WeaponFlags.Flaming,
                },
            ]);

        Assert.Contains(
            $"Unknown bit {(int)AffectWhere.Weapon}: {(ulong)WeaponFlags.Flaming}",
            Run(world, ch, axe));
    }

    [Fact]
    public void Identify_ReportsAnInstanceWeaponApply()
    {
        MudWorld world = World(out Character ch);
        GameObject axe = Item(world, 3421, ItemTypes.Weapon, "axe", [WeaponTypes.Axe, 1, 6, 0, 0]);

        axe.Affects.Add(new Affect
        {
            Where = AffectWhere.Weapon,
            Type = SpellSlots.EnchantWeapon,
            Level = 20,
            Duration = -1,
            Location = ApplyLocations.HitRoll,
            Modifier = 2,
            BitVector = (ulong)WeaponFlags.Flaming,
        });

        Assert.Contains("Adds flaming weapon flags.", Run(world, ch, axe));
    }

    [Fact]
    public void Identify_IgnoresAnApplyThatChangesNothing()
    {
        MudWorld world = World(out Character ch);
        GameObject ring = Item(
            world,
            3422,
            ItemTypes.Jewelry,
            "ring",
            null,
            affects:
            [
                new AffectData
                {
                    Where = AffectWhere.Affects,
                    Location = ApplyLocations.HitRoll,
                    Modifier = 0,
                },
            ]);

        Assert.DoesNotContain(
            Run(world, ch, ring),
            line => line.StartsWith("Affects ", StringComparison.Ordinal));
    }

    private static MudWorld World(out Character ch)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        ch = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);

        return world;
    }

    private static GameObject Item(
        MudWorld world,
        int vnum,
        int itemType,
        string name,
        int[]? value = null,
        int clan = 0,
        int classIndex = 0,
        bool newFormat = true,
        int weight = 0,
        int cost = 0,
        int level = 1,
        List<AffectData>? affects = null)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = "an item",
            Description = "",
            ItemType = itemType,
            WearFlags = WearFlags.Take,
            Weight = weight,
            Cost = cost,
            Level = level,
            Clan = clan,
            Class = classIndex,
            NewFormat = newFormat,
            Value = value ?? new int[5],
            Affects = affects ?? [],
        });

        world.AddGameObject(item);
        return item;
    }

    private static IReadOnlyList<string> Run(MudWorld world, Character ch, GameObject item)
    {
        SpellRoutine routine = Spells.Find(SpellSlots.Identify)
            ?? throw new InvalidOperationException("No identify routine.");

        RecordingSink sink = new();
        ScriptedRandom random = new(0);

        routine(
            new SpellContext(world, sink, random, new Fight(world, sink, random)),
            SpellSlots.Identify,
            20,
            ch,
            null,
            item);

        return [.. sink.Writes
            .Where(write => ReferenceEquals(write.Target, ch) && write.Line)
            .Select(write => write.Text)];
    }
}
