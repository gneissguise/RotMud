using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The combat verbs: <c>kill</c>, <c>murder</c>, <c>flee</c>, <c>wimpy</c>, and
/// <c>consider</c>, with the refusals the source spells out.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CombatCommandTests
{
    [Fact]
    public void Kill_WithoutAnArgument_AsksForATarget()
    {
        (MudWorld world, Character player, _) = Setup();

        Assert.Contains("Kill whom?", CommandFixtures.Run(world, player, "kill"));
    }

    [Fact]
    public void Kill_WithAnAbsentTarget_SaysTheyAreNotHere()
    {
        (MudWorld world, Character player, _) = Setup();

        Assert.Contains("They aren't here.", CommandFixtures.Run(world, player, "kill goblin"));
    }

    [Fact]
    public void Kill_InASafeRoom_Refuses()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, flags: RoomFlags.Safe));

        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        Assert.Contains("Not in this room.", CommandFixtures.Run(world, player, "kill guard"));
    }

    [Fact]
    public void Kill_ATrainer_RefusesWithTheDeityOfTheAlignment()
    {
        (MudWorld world, Character player, Character mobile) = Setup();

        mobile.Act = ActFlags.IsNpc | ActFlags.Train;
        player.Alignment = 0;

        Assert.Contains("I don't think Thoth would approve.", CommandFixtures.Run(world, player, "kill guard"));

        player.Alignment = -200;

        Assert.Contains("I don't think Belan would approve.", CommandFixtures.Run(world, player, "kill guard"));
    }

    [Fact]
    public void Kill_APet_RefusesOnCuteness()
    {
        (MudWorld world, Character player, Character mobile) = Setup();

        mobile.Act = ActFlags.IsNpc | ActFlags.Pet;

        Assert.Contains("But the guard looks so cute and cuddly...", CommandFixtures.Run(world, player, "kill guard"));
    }

    [Fact]
    public void Kill_Yourself_WarnsAndSwings()
    {
        (MudWorld world, Character player, _) = Setup();

        Assert.Contains("You hit yourself.", CommandFixtures.Run(world, player, "kill self"));
    }

    [Fact]
    public void Kill_APlayerWithoutTwit_DemandsMurder()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 10);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);

        // Both must be in player fighting clans that are not the same clan, otherwise the
        // clan rules refuse before the murder gate is reached.
        player.Clan = 1;
        victim.Clan = 2;

        Assert.Contains("You must MURDER a player.", CommandFixtures.Run(world, player, "kill victim"));
    }

    [Fact]
    public void Kill_WithoutAClan_IsRefusedByTheClanRules()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 10);
        CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);

        Assert.Contains(
            "Join a clan if you want to fight players.",
            CommandFixtures.Run(world, player, "kill victim"));
    }

    [Fact]
    public void IsSafe_RefusesAnAttackerWhoIsOnAQuest()
    {
        (MudWorld world, Character player, Character victim) = Duel();

        player.OnQuest = true;

        RecordingSink sink = new();

        Assert.True(new Fight(world, sink, new ScriptedRandom(0)).IsSafe(player, victim));
        Assert.Contains("Not while you are on a quest.", sink.TextFor(player));
    }

    [Fact]
    public void IsSafe_RefusesAVictimWhoIsOnAQuest()
    {
        (MudWorld world, Character player, Character victim) = Duel();

        victim.OnQuest = true;

        RecordingSink sink = new();

        Assert.True(new Fight(world, sink, new ScriptedRandom(0)).IsSafe(player, victim));
        Assert.Contains("They are on a quest, leave them alone.", sink.TextFor(player));
    }

    [Fact]
    public void IsSafeSpell_RefusesBothQuestFlagsSilently()
    {
        (MudWorld world, Character player, Character victim) = Duel();
        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(0));

        Assert.False(fight.IsSafeSpell(player, victim, area: false));

        player.OnQuest = true;

        Assert.True(fight.IsSafeSpell(player, victim, area: false));

        player.OnQuest = false;
        victim.OnQuest = true;

        Assert.True(fight.IsSafeSpell(player, victim, area: false));
    }

    [Fact]
    public void IsSafe_AVoodooDollBeatsTheQuestRules()
    {
        (MudWorld world, Character player, Character victim) = Duel();

        player.OnQuest = true;

        // A doll naming the attacker is the one clause that comes before the quest flags, so the
        // victim stays fair game even with both sides marked.
        GameObject doll = new(new ObjectData
        {
            Vnum = ObjectVnums.Voodoo,
            Name = "Tester doll",
            ShortDescription = "a voodoo doll of Tester",
            Description = "",
        });

        world.AddGameObject(doll);
        victim.AddCarried(doll);

        Assert.False(new Fight(world, new RecordingSink(), new ScriptedRandom(0)).IsSafe(player, victim));
    }

    /// <summary>
    /// Two players who may legally fight each other: different fighting clans, same tier, same
    /// level.
    /// </summary>
    /// <returns>The world and the pair.</returns>
    private static (MudWorld World, Character Player, Character Victim) Duel()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 20);

        player.Clan = 1;
        victim.Clan = 2;

        return (world, player, victim);
    }

    [Fact]
    public void Kill_SomeoneElsesFight_IsKillStealing()
    {
        (MudWorld world, Character player, Character mobile) = Setup();

        Character other = CommandFixtures.CreatePlayer(world, "Other", world.GetRoom(3001)!, level: 5);
        mobile.StartFighting(other);

        Assert.Contains("Kill stealing is not permitted.", CommandFixtures.Run(world, player, "kill guard"));
    }

    [Fact]
    public void Kill_AnOpponent_StartsTheFightBothWays()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        fight.MultiHit(player, mobile, AttackTable.TypeUndefined);

        Assert.Same(mobile, player.Fighting);
        Assert.Same(player, mobile.Fighting);
        Assert.Equal(Positions.Fighting, player.Position);
        Assert.Equal(Positions.Fighting, mobile.Position);
        Assert.True(mobile.Vitals.Hit < mobile.Vitals.MaxHit);
        Assert.Contains("You scratch", sink.Text);
    }

    [Fact]
    public void MultiHit_AScriptedZeroAlwaysMisses()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(0));

        fight.MultiHit(player, mobile, AttackTable.TypeUndefined);

        Assert.Equal(mobile.Vitals.MaxHit, mobile.Vitals.Hit);
        Assert.Contains("You miss", sink.Text);
    }

    [Fact]
    public void Murder_TheShortForm_Refuses()
    {
        (MudWorld world, Character player, _) = Setup();

        Assert.Contains("If you want to {RMURDER{x, spell it out.", CommandFixtures.Run(world, player, "murde"));
    }

    [Fact]
    public void Murder_MakesTheVictimYellForHelpInTheRoomAndTheNeighbour()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        Room room = world.GetRoom(3001)!;
        Room next = world.GetRoom(3002)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", next, level: 5);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(player, world, sink), "murder guard");

        // The victim is the one yelling, and the cry names the attacker.
        Assert.Contains(
            "yells '{THelp!  I am being attacked by Tester!",
            sink.TextFor(player),
            StringComparison.Ordinal);

        Assert.Contains(
            "yells '{THelp!  I am being attacked by Tester!",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Murder_APlayerVictimYellsTheSameWay()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 10);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", room, level: 10);

        // Two different player clans are what let the murder ladder be reached at all.
        player.Clan = 1;
        victim.Clan = 2;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(player, world, sink), "murder victim");

        Assert.Contains(
            "yells '{THelp!  I am being attacked by Tester!",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Wimpy_DefaultsToAFifthOfTheMaximum()
    {
        (MudWorld world, Character player, _) = Setup();
        player.Vitals.MaxHit = 200;

        Assert.Contains("Wimpy set to 40 hit points.", CommandFixtures.Run(world, player, "wimpy"));
        Assert.Equal(40, player.Wimpy);
    }

    [Fact]
    public void Wimpy_RefusesNegativeCourageAndExcessiveCowardice()
    {
        (MudWorld world, Character player, _) = Setup();
        player.Vitals.MaxHit = 200;

        Assert.Contains("Your courage exceeds your wisdom.", CommandFixtures.Run(world, player, "wimpy -5"));
        Assert.Contains("Such cowardice ill becomes you.", CommandFixtures.Run(world, player, "wimpy 150"));
        Assert.Equal(0, player.Wimpy);
    }

    [Fact]
    public void Flee_WithoutAFight_SaysSo()
    {
        (MudWorld world, Character player, _) = Setup();

        Assert.Contains("You aren't fighting anyone.", CommandFixtures.Run(world, player, "flee"));
    }

    [Fact]
    public void Flee_LeavesTheRoomAndEndsTheFight()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        CommandFixtures.Link(world.GetRoom(3001)!, Directions.North, world.GetRoom(3002)!);

        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(0));

        player.StartFighting(mobile);
        mobile.StartFighting(player);
        player.Experience = 5000;

        fight.Flee(player);

        Assert.Equal(world.GetRoom(3002), player.InRoom);
        Assert.Null(player.Fighting);
        Assert.Null(mobile.Fighting);
        Assert.Equal(Positions.Standing, player.Position);
        Assert.Contains("{BYou {Yflee{B from combat!{x", sink.Text);
        Assert.Contains("You lost 10 exp.", sink.Text);
    }

    [Fact]
    public void Consider_AVastlyWeakerTarget_IsNoThreat()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        player.Vitals.Hit = 20000;
        player.Vitals.MaxHit = 20000;
        mobile.Vitals.Hit = 1;
        mobile.Vitals.MaxHit = 1;

        Assert.Contains(
            "You can kill the guard naked and weaponless.",
            CommandFixtures.Run(world, player, "consider guard"));
    }

    [Fact]
    public void Consider_WithoutAnArgument_AsksWho()
    {
        (MudWorld world, Character player, _) = Setup();

        Assert.Contains("Consider killing whom?", CommandFixtures.Run(world, player, "consider"));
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
        mobile.ArmorClass = [CombatMath.StartingArmor, CombatMath.StartingArmor, CombatMath.StartingArmor, CombatMath.StartingArmor];

        return (world, player, mobile);
    }
}
