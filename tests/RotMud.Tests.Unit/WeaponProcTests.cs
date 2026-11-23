using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The five weapon procs and the three elemental effects they hand off to.
/// </summary>
/// <remarks>
/// <para>
/// The procs live at the end of <c>one_hit</c>, so these cases drive a real blow with a weapon
/// equipped. A scripted nine hundred and ninety-nine lands the attack roll for a plain attacker
/// (the five bit draw comes out at seven) and fails every saving throw the procs make, which
/// isolates the effect from the odds.
/// </para>
/// <para>
/// The effects are also called directly for the object form, where a scripted one keeps the
/// one-in-five object save from firing but still rolls low enough to beat a high chance.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class WeaponProcTests
{
    /// <summary>
    /// The one scripted value that both lands the blow and fails every save the procs make:
    /// the five bit attack draw comes out at nineteen, which is an automatic hit, and the
    /// percentage draw comes out at eighty four, which beats the level forty weapon's saves.
    /// </summary>
    private const int ProcRoll = 83;

    [Fact]
    public void Poison_EnvenomsTheVictim()
    {
        (MudWorld world, Character victim, Character attacker, RecordingSink sink) = Setup(WeaponFlags.Poison);

        _ = world;

        Fight fight = new(world, sink, new ScriptedRandom(ProcRoll));

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Poison));
        Assert.Contains("coursing through your veins", sink.TextFor(victim));
    }

    [Fact]
    public void Poison_WearsTheBladeDown()
    {
        (MudWorld world, Character victim, Character attacker, RecordingSink sink) = Setup(WeaponFlags.Poison);

        GameObject weapon = attacker.GetEquipment(WearSlots.Wield)!;
        Affect venom = AffectEngine.AddToObject(weapon, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = 8,
            Duration = 4,
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = 0,
        });

        Fight fight = new(world, sink, new ScriptedRandom(ProcRoll));

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.Equal(6, venom.Level);
        Assert.Equal(3, venom.Duration);
    }

    [Fact]
    public void Poison_ReportsWhenTheVenomRunsOut()
    {
        (MudWorld world, Character victim, Character attacker, RecordingSink sink) = Setup(WeaponFlags.Poison);

        GameObject weapon = attacker.GetEquipment(WearSlots.Wield)!;
        Affect venom = AffectEngine.AddToObject(weapon, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = 2,
            Duration = 1,
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = 0,
        });

        Fight fight = new(world, sink, new ScriptedRandom(ProcRoll));

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.Equal(0, venom.Level);
        Assert.Contains("has worn off", sink.TextFor(attacker));
    }

    [Fact]
    public void Vampiric_DrainsTheAttackerAndPaysThemBack()
    {
        (MudWorld world, Character victim, Character attacker, RecordingSink sink) = Setup(WeaponFlags.Vampiric);

        attacker.Vitals.Hit = 50;

        Fight fight = new(world, sink, new ScriptedRandom(ProcRoll));

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
        Assert.Equal(51, attacker.Vitals.Hit);
        Assert.Equal(-1, attacker.Alignment);
        Assert.Contains("drawing your life away", sink.TextFor(victim));
    }

    [Fact]
    public void Flaming_BlindsTheVictim()
    {
        (MudWorld world, Character victim, Character attacker, RecordingSink sink) = Setup(WeaponFlags.Flaming);

        Fight fight = new(world, sink, new ScriptedRandom(ProcRoll));

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Blind));
        Assert.Contains("{rsears", sink.TextFor(victim));
    }

    [Fact]
    public void Frost_ChillsTheVictim()
    {
        (MudWorld world, Character victim, Character attacker, RecordingSink sink) = Setup(WeaponFlags.Frost);

        Fight fight = new(world, sink, new ScriptedRandom(ProcRoll));

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.True(AffectEngine.IsAffected(victim, SpellSlots.ChillTouch));
        Assert.Contains("{Ccold{i touch", sink.TextFor(victim));
    }

    [Fact]
    public void Shocking_DazesTheVictim()
    {
        (MudWorld world, Character victim, Character attacker, RecordingSink sink) = Setup(WeaponFlags.Shocking);

        Fight fight = new(world, sink, new ScriptedRandom(ProcRoll));

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.Equal(12, victim.Daze);
        Assert.Contains("Your muscles stop responding.", sink.TextFor(victim));
    }

    [Fact]
    public void FireEffect_BlindsAndTopsUpThirst()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);
        RecordingSink sink = new();
        CommandContext context = new(victim, world, sink, new ScriptedRandom(999));

        victim.Conditions[Conditions.Thirst] = 10;

        Effects.FireOnCharacter(context, level: 20, damage: 200);

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Blind));
        Assert.Equal(20, victim.Conditions[Conditions.Thirst]);
        Assert.Contains("you can't see a thing", sink.TextFor(victim));
    }

    [Fact]
    public void ColdEffect_ChillsAndTopsUpHunger()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);
        RecordingSink sink = new();
        CommandContext context = new(victim, world, sink, new ScriptedRandom(999));

        victim.Conditions[Conditions.Hunger] = 10;

        Effects.ColdOnCharacter(context, level: 20, damage: 200);

        Assert.True(AffectEngine.IsAffected(victim, SpellSlots.ChillTouch));
        Assert.Equal(20, victim.Conditions[Conditions.Hunger]);
        Assert.Contains("chill sinks deep into your bones", sink.TextFor(victim));
    }

    [Fact]
    public void ShockEffect_Dazes()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);
        RecordingSink sink = new();
        CommandContext context = new(victim, world, sink, new ScriptedRandom(999));

        Effects.ShockOnCharacter(context, level: 20, damage: 200);

        Assert.Equal(15, victim.Daze);
    }

    [Fact]
    public void FireEffect_BurnsAPotionOnTheFloor()
    {
        (MudWorld world, Room room, RecordingSink sink, GameContext fixture) = RoomSetup(ItemTypes.Potion);
        GameObject potion = fixture.Item;

        Effects.FireOnRoom(fixture.Context, room, level: 400, damage: 400);

        Assert.Null(potion.InRoom);
        Assert.Contains("bubbles and boils", sink.TextFor(room.People!));
    }

    [Fact]
    public void FireEffect_SparesABurnProofPotion()
    {
        (MudWorld world, Room room, RecordingSink _, GameContext fixture) =
            RoomSetup(ItemTypes.Potion, ExtraFlags.BurnProof);
        GameObject potion = fixture.Item;

        Effects.FireOnRoom(fixture.Context, room, level: 400, damage: 400);

        Assert.Same(room, potion.InRoom);
        _ = world;
    }

    [Fact]
    public void ColdEffect_ShattersADrinkContainer()
    {
        (MudWorld world, Room room, RecordingSink sink, GameContext fixture) = RoomSetup(ItemTypes.DrinkContainer);
        GameObject flask = fixture.Item;

        Effects.ColdOnRoom(fixture.Context, room, level: 400, damage: 400);

        Assert.Null(flask.InRoom);
        Assert.Contains("freezes and shatters", sink.TextFor(room.People!));
        _ = world;
    }

    [Fact]
    public void ShockEffect_ExplodesAWand()
    {
        (MudWorld world, Room room, RecordingSink sink, GameContext fixture) = RoomSetup(ItemTypes.Wand);
        GameObject wand = fixture.Item;

        Effects.ShockOnRoom(fixture.Context, room, level: 400, damage: 400);

        Assert.Null(wand.InRoom);
        Assert.Contains("overloads and explodes", sink.TextFor(room.People!));
        _ = world;
    }

    [Fact]
    public void FireEffect_LeavesAnObjectItDoesNotRecogniseAlone()
    {
        (MudWorld world, Room room, RecordingSink _, GameContext fixture) = RoomSetup(ItemTypes.Armor);
        GameObject armour = fixture.Item;

        Effects.FireOnRoom(fixture.Context, room, level: 400, damage: 400);

        Assert.Same(room, armour.InRoom);
        _ = world;
    }

    private sealed record GameContext(CommandContext Context, GameObject Item);

    private static (MudWorld World, Room Room, RecordingSink Sink, GameContext Fixture) RoomSetup(
        int itemType,
        ExtraFlags extraFlags = ExtraFlags.None)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", room, level: 10);
        RecordingSink sink = new();

        GameObject item = new(new ObjectData
        {
            Vnum = 7001,
            Name = "item",
            ShortDescription = "an item",
            Description = "",
            ItemType = itemType,
            ExtraFlags = extraFlags,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = [0, 0, 0, 0, 0],
        })
        {
            Level = 1,
        };

        world.AddGameObject(item);
        item.MoveToRoom(room);

        return (world, room, sink, new GameContext(new CommandContext(watcher, world, sink, new ScriptedRandom(1)), item));
    }

    private static (MudWorld World, Character Victim, Character Attacker, RecordingSink Sink) Setup(
        WeaponFlags weaponFlag)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character attacker = CommandFixtures.CreatePlayer(world, "Attacker", room, level: 20);
        Character victim = CommandFixtures.CreateMobile(world, "victim", "the victim", room);
        RecordingSink sink = new();

        victim.Level = 10;
        victim.Vitals.Hit = 500;
        victim.Vitals.MaxHit = 500;

        GameObject weapon = new(new ObjectData
        {
            Vnum = 7101,
            Name = "sword",
            ShortDescription = "a long sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Level = 40,
            Value = [0, 2, 6, 0, (int)weaponFlag],
        })
        {
            Level = 40,
        };

        world.AddGameObject(weapon);
        weapon.MoveToCharacter(attacker);
        attacker.Wear(weapon, WearSlots.Wield);

        return (world, victim, attacker, sink);
    }
}
