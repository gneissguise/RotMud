using RotMud.Commands.Combat;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit;

/// <summary>
/// The <c>violence_update</c> pulse: one round per fight, the stun counter, the wimp-out, and
/// what a death does to the world.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CombatHandlerTests
{
    [Fact]
    public void Violence_WithoutFights_DoesNothing()
    {
        (MudWorld world, Character player, _) = Setup();
        RecordingSink sink = new();
        CombatHandler handler = new(world, sink, new ScriptedRandom(19));

        handler.Execute();

        Assert.Empty(sink.Writes);
        _ = player;
    }

    [Fact]
    public void Violence_LandsOneRoundPerPulse()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        RecordingSink sink = new();
        CombatHandler handler = new(world, sink, new ScriptedRandom(19));

        player.StartFighting(mobile);
        mobile.StartFighting(player);

        handler.Execute();
        int afterOne = mobile.Vitals.Hit;

        handler.Execute();

        Assert.True(afterOne < mobile.Vitals.MaxHit);
        Assert.True(mobile.Vitals.Hit < afterOne);
    }

    [Fact]
    public void Violence_EndsAFightWhoseOpponentLeftTheRoom()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        RecordingSink sink = new();
        CombatHandler handler = new(world, sink, new ScriptedRandom(19));

        player.StartFighting(mobile);
        mobile.StartFighting(player);

        mobile.LeaveRoom();
        world.GetRoom(3002)!.AddCharacter(mobile);

        handler.Execute();

        Assert.Null(player.Fighting);
    }

    [Fact]
    public void Violence_SpendsAStunnedRoundAndAnnouncesRecovery()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        RecordingSink sink = new();
        CombatHandler handler = new(world, sink, new ScriptedRandom(19));

        player.StartFighting(mobile);
        mobile.StartFighting(player);
        player.Vitals.Stun = 1;

        handler.Execute();

        Assert.Equal(mobile.Vitals.MaxHit, mobile.Vitals.Hit);
        Assert.Contains("You regain your equilibrium.", sink.TextFor(player));

        handler.Execute();

        Assert.True(mobile.Vitals.Hit < mobile.Vitals.MaxHit);
    }

    [Fact]
    public void Violence_KillsAMobileAndLeavesItOutOfTheWorld()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        RecordingSink sink = new();
        CombatHandler handler = new(world, sink, new ScriptedRandom(19));

        player.StartFighting(mobile);
        mobile.StartFighting(player);
        mobile.Vitals.Hit = 1;

        GameObject loot = Loot(world);
        mobile.AddCarried(loot);

        handler.Execute();

        Assert.DoesNotContain(mobile, world.Characters);
        Assert.Null(player.Fighting);
        Assert.Contains("You have been", sink.TextFor(mobile));
        Assert.Contains("DEAD", sink.TextFor(player));
        Assert.Contains("experience points", sink.TextFor(player));

        // The body leaves its belongings behind until corpses exist.
        Assert.Same(world.GetRoom(3001), loot.InRoom);
        Assert.Null(loot.CarriedBy);
    }

    [Fact]
    public void GroupGain_ZapsAMisalignedPieceToTheFloorAndOutOfItsSlot()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        Room room = world.GetRoom(3001)!;
        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        GameObject relic = new(new RotMud.Core.Domain.ObjectData
        {
            Vnum = 3121,
            Name = "relic clan",
            ShortDescription = "a clan relic",
            Description = "",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            ExtraFlags = ExtraFlags.AntiGood,
        });

        world.AddGameObject(relic);
        player.AddCarried(relic);
        Assert.True(player.Wear(relic, WearSlots.Body));

        // The piece goes on while the wearer is neutral; the kill is what reveals the
        // misalignment, which is the zap group_gain runs after the experience line.
        player.Alignment = 1000;
        mobile.Vitals.Hit = 1;

        fight.Damage(player, mobile, 20, AttackTable.TypeHit, DamageClass.Slash, true);

        Assert.Equal(Positions.Dead, mobile.Position);
        Assert.Contains("zapped", sink.TextFor(player));
        Assert.Equal(WearSlots.None, relic.WearLoc);
        Assert.Same(room, relic.InRoom);
        Assert.Null(relic.CarriedBy);
        Assert.Null(player.GetEquipment(WearSlots.Body));
    }

    [Fact]
    public void Violence_APlayerDeath_MovesThemToTheAltarWithTheirVitalsRestored()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(ClanTable.AltarVnum));

        Room arena = world.GetRoom(3001)!;
        Character killer = CommandFixtures.CreateMobile(world, "guard", "the guard", arena);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", arena, level: 10);

        // A level 20 mobile with a scripted generator lands a blow far past the -11 floor a
        // player has to cross before the position resolves to dead.
        killer.Level = 20;
        killer.Vitals.MaxHit = 500;
        killer.Vitals.Hit = 500;

        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        victim.Vitals.Hit = 1;
        fight.MultiHit(killer, victim, AttackTable.TypeUndefined);

        Assert.Contains(victim, world.Characters);
        Assert.Equal(world.GetRoom(ClanTable.AltarVnum), victim.InRoom);
        Assert.Equal(Positions.Resting, victim.Position);
        Assert.True(victim.Vitals.Hit >= 1);
        Assert.All(victim.ArmorClass, value => Assert.Equal(CombatMath.StartingArmor, value));
        Assert.Contains("You have been {RKILLED!!{x", sink.TextFor(victim));
    }

    [Fact]
    public void Damage_ASoftenedPlayerIsIncapacitatedRatherThanDead()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", world.GetRoom(3002)!);

        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        victim.Vitals.Hit = 5;
        victim.Vitals.MaxHit = 100;

        // A mobile attacker, because two clanless players are refused by the player rules
        // before any damage is dealt.
        fight.Damage(mobile, victim, 8, AttackTable.TypeHit, DamageClass.Bash, true);
        _ = player;

        // A player crosses -3 into incapacity, where a mobile would already be dead.
        Assert.Equal(Positions.Incap, victim.Position);
        Assert.Equal(-3, victim.Vitals.Hit);
        Assert.Contains("You are incapacitated and will slowly", sink.TextFor(victim));
    }

    [Fact]
    public void Damage_AMobileDiesAtZero()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        mobile.Vitals.Hit = 5;
        mobile.Vitals.MaxHit = 100;

        fight.Damage(player, mobile, 5, AttackTable.TypeHit, DamageClass.Bash, true);

        Assert.Equal(Positions.Dead, mobile.Position);
    }

    [Fact]
    public void Damage_AboveTheOldCheatCap_IsNotCappedAndKeepsTheWeapon()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        GameObject weapon = new(new RotMud.Core.Domain.ObjectData
        {
            Vnum = 3110,
            Name = "sword",
            ShortDescription = "a practice sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            Value = [1, 2, 6, 3, 0],
            NewFormat = true,
        });

        world.AddGameObject(weapon);
        player.AddCarried(weapon);
        player.Wear(weapon, WearSlots.Wield);

        mobile.Vitals.Hit = 5000;
        mobile.Vitals.MaxHit = 5000;

        bool landed = fight.Damage(player, mobile, 5000, AttackTable.TypeHit, DamageClass.Slash, true);

        Assert.True(landed);
        Assert.DoesNotContain("shouldn't cheat", sink.TextFor(player));
        Assert.Same(weapon, player.GetEquipment(WearSlots.Wield));
        Assert.Contains(weapon, world.GameObjects);
        Assert.True(5000 - mobile.Vitals.Hit > 1200);
    }

    [Fact]
    public void Flee_WhenEveryDoorIsBlocked_ReportsPanic()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        player.StartFighting(mobile);
        mobile.StartFighting(player);

        fight.Flee(player);

        Assert.Same(room, player.InRoom);
        Assert.Contains("PANIC!{x{B You couldn't escape!{x", sink.TextFor(player));
    }

    private static (MudWorld World, Character Player, Character Mobile) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 1);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        mobile.Vitals.MaxHit = 100;
        mobile.Vitals.Hit = 100;
        mobile.ArmorClass = [100, 100, 100, 100];

        return (world, player, mobile);
    }

    private static GameObject Loot(MudWorld world)
    {
        GameObject item = new(new RotMud.Core.Domain.ObjectData
        {
            Vnum = 3120,
            Name = "rock",
            ShortDescription = "a rock",
            Description = "",
        });

        world.AddGameObject(item);
        return item;
    }
}
