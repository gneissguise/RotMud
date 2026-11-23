using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers <c>follow</c>, <c>order</c>, <c>group</c>, <c>nofollow</c>, and <c>report</c>, which
/// share <see cref="Followers"/> as their plumbing.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class GroupTests
{
    private const string RoomName = "The Test Room";

    [Fact]
    public void Follow_SetsTheMasterAndClearsTheLeader()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        CommandFixtures.Run(world, player, "follow guard");

        Assert.Same(guard, player.Master);
        Assert.Null(player.Leader);
        Assert.Contains("You now follow the guard.", CommandFixtures.Run(world, player, "follow guard"));
    }

    [Fact]
    public void Follow_TellsTheMasterWhenItCanSeeTheFollower()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(player, world, sink), "follow guard");

        Assert.Contains("now follows you.", sink.TextFor(guard));
    }

    [Fact]
    public void Follow_WithoutAnArgument_Asks()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);

        Assert.Contains("Follow whom?", CommandFixtures.Run(world, player, "follow"));
    }

    [Fact]
    public void Follow_AbsentTarget_ReportsTheyAreNotHere()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);

        Assert.Contains("They aren't here.", CommandFixtures.Run(world, player, "follow nobody"));
    }

    [Fact]
    public void Follow_OnYourselfWithNoMaster_SaysNothingToStop()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);

        Assert.Contains("You already follow yourself.", CommandFixtures.Run(world, player, "follow tester"));
    }

    [Fact]
    public void Follow_OnYourself_StopsFollowing()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        CommandFixtures.Run(world, player, "follow guard");
        Assert.Same(guard, player.Master);

        CommandFixtures.Run(world, player, "follow tester");

        Assert.Null(player.Master);
    }

    [Fact]
    public void Follow_CharmedCharacterPrefersItsMaster()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character master = CommandFixtures.CreatePlayer(world, "Master", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        player.Master = master;
        player.AffectedBy |= AffectedBy.Charm;

        Assert.Contains("But you'd rather follow Master!", CommandFixtures.Run(world, player, "follow guard"));
        Assert.Same(master, player.Master);
    }

    [Fact]
    public void Follow_RefusedWhenTheTargetDoesNotAcceptFollowers()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character other = CommandFixtures.CreatePlayer(world, "Other", room);

        other.Act |= (ActFlags)PlayerFlags.NoFollow;

        Assert.Contains("doesn't seem to want any followers.", CommandFixtures.Run(world, player, "follow other"));
        Assert.Null(player.Master);
    }

    [Fact]
    public void Follow_PlayerMayNotFollowAnotherPlayer()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character other = CommandFixtures.CreatePlayer(world, "Other", room);

        Assert.Contains("You can't seem to follow Other.", CommandFixtures.Run(world, player, "follow other"));
        Assert.Null(player.Master);
    }

    [Fact]
    public void Follow_ImmortalMayFollowAnybody()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character immortal = CommandFixtures.CreatePlayer(world, "Wizard", room, level: 102);
        Character other = CommandFixtures.CreatePlayer(world, "Other", room);

        CommandFixtures.Run(world, immortal, "follow other");

        Assert.Same(other, immortal.Master);
    }

    [Fact]
    public void Follow_ClearsTheFollowersOwnNoFollowFlag()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        player.Act |= (ActFlags)PlayerFlags.NoFollow;
        CommandFixtures.Run(world, player, "follow guard");

        Assert.Equal(0UL, (ulong)(player.Act & (ActFlags)PlayerFlags.NoFollow));
    }

    [Fact]
    public void Stop_FollowingRemovesTheCharmAndTheAffect()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        RecordingSink sink = new();
        CommandContext context = new(player, world, sink);

        guard.Master = player;
        guard.AffectedBy |= AffectedBy.Charm;

        Followers.Stop(context, guard);

        Assert.Null(guard.Master);
        Assert.Equal(0UL, (ulong)(guard.AffectedBy & AffectedBy.Charm));
        Assert.Contains("stops following you.", sink.TextFor(player));
        Assert.Contains("You stop following Tester.", sink.TextFor(guard));
    }

    [Fact]
    public void NoFollow_TogglesTheFlagBothWays()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);

        Assert.Contains("You no longer accept followers.", CommandFixtures.Run(world, player, "nofollow"));
        Assert.NotEqual(0UL, (ulong)(player.Act & (ActFlags)PlayerFlags.NoFollow));

        Assert.Contains("You now accept followers.", CommandFixtures.Run(world, player, "nofollow"));
        Assert.Equal(0UL, (ulong)(player.Act & (ActFlags)PlayerFlags.NoFollow));
    }

    [Fact]
    public void NoFollow_ReleasesEveryoneFollowing()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        guard.Master = player;

        CommandFixtures.Run(world, player, "nofollow");

        Assert.Null(guard.Master);
    }

    [Fact]
    public void NoFollow_FromAMobile_DoesNothing()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        Assert.Equal(string.Empty, CommandFixtures.Run(world, guard, "nofollow"));
        Assert.Equal(0UL, (ulong)(guard.Act & (ActFlags)PlayerFlags.NoFollow));
    }

    [Fact]
    public void Order_PassesTheCommandToACharmedFollower()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);
        RecordingSink sink = new();
        CommandContext context = new(player, world, sink);

        pet.Master = player;
        pet.AffectedBy |= AffectedBy.Charm;

        new Interpreter().Execute(context, "order pet report");

        Assert.Contains("orders you to 'report'.", sink.TextFor(pet));
        Assert.Contains("You say '{SI have ", sink.TextFor(pet));
        Assert.Contains("Ok.", sink.TextFor(player));
        Assert.Equal(PulseConstants.PulseViolence, player.Wait);
    }

    [Fact]
    public void Order_RefusesAnUncharmedFollower()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        pet.Master = player;

        Assert.Contains("Do it yourself!", CommandFixtures.Run(world, player, "order pet report"));
    }

    [Fact]
    public void Order_RefusesDestructiveCommands()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        pet.Master = player;
        pet.AffectedBy |= AffectedBy.Charm;

        Assert.Contains("That will NOT be done.", CommandFixtures.Run(world, player, "order pet delete"));
        Assert.Contains("That will NOT be done.", CommandFixtures.Run(world, player, "order pet reroll"));
        Assert.Contains("That will NOT be done.", CommandFixtures.Run(world, player, "order pet mob"));
    }

    [Fact]
    public void Order_AllAddressesEveryCharmedFollower()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);
        Character dog = CommandFixtures.CreateMobile(world, "dog", "a dog", room);
        RecordingSink sink = new();
        CommandContext context = new(player, world, sink);

        foreach (Character follower in new[] { pet, dog })
        {
            follower.Master = player;
            follower.AffectedBy |= AffectedBy.Charm;
        }

        new Interpreter().Execute(context, "order all report");

        Assert.Contains("You say '{SI have ", sink.TextFor(pet));
        Assert.Contains("You say '{SI have ", sink.TextFor(dog));
        Assert.Contains("Ok.", sink.TextFor(player));
    }

    [Fact]
    public void Order_WithoutFollowers_SaysSo()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        pet.Master = player;

        Assert.Contains("You have no followers here.", CommandFixtures.Run(world, player, "order all report"));
    }

    [Fact]
    public void Order_FromACharmedCharacter_IsRefused()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        pet.Master = player;
        pet.AffectedBy |= AffectedBy.Charm;
        player.AffectedBy |= AffectedBy.Charm;

        Assert.Contains(
            "You feel like taking, not giving, orders.",
            CommandFixtures.Run(world, player, "order pet report"));
    }

    [Fact]
    public void Order_WithoutAnArgument_Asks()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);

        Assert.Contains("Order whom to do what?", CommandFixtures.Run(world, player, "order"));
    }

    [Fact]
    public void Group_JoiningSetsTheLeader()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        pet.Master = player;
        CommandFixtures.Run(world, player, "group pet");

        Assert.Same(player, pet.Leader);
        Assert.True(CombatMath.IsSameGroup(player, pet));
    }

    [Fact]
    public void Group_JoiningAnnouncesAllThreeLines()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);
        Character watcher = CommandFixtures.CreateMobile(world, "watcher", "a watcher", room);
        RecordingSink sink = new();
        CommandContext context = new(player, world, sink);

        pet.Master = player;
        new Interpreter().Execute(context, "group pet");

        Assert.Contains("You join Tester's group.", sink.TextFor(pet));
        Assert.Contains("joins your group.", sink.TextFor(player));
        Assert.Contains("joins Tester's group.", sink.TextFor(watcher));
    }

    [Fact]
    public void Group_AgainRemovesTheMember()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        pet.Master = player;
        CommandFixtures.Run(world, player, "group pet");
        string text = CommandFixtures.Run(world, player, "group pet");

        Assert.Null(pet.Leader);
        Assert.Contains("You remove ", text);
    }

    [Fact]
    public void Group_RefusesACharacterThatIsNotFollowing()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        Assert.Contains("isn't following you.", CommandFixtures.Run(world, player, "group guard"));
    }

    [Fact]
    public void Group_RefusesWhileFollowingSomebodyElse()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character master = CommandFixtures.CreatePlayer(world, "Master", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        player.Master = master;
        pet.Master = player;

        Assert.Contains("But you are following someone else!", CommandFixtures.Run(world, player, "group pet"));
    }

    [Fact]
    public void Group_RefusesCharmedMembers()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        pet.Master = player;
        pet.AffectedBy |= AffectedBy.Charm;

        Assert.Contains(
            "You can't remove charmed mobs from your group.",
            CommandFixtures.Run(world, player, "group pet"));
    }

    [Fact]
    public void Group_RefusesMembersOutsideTheLevelSpread()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 20);
        Character high = CommandFixtures.CreateMobile(world, "high", "a hero", room);
        Character low = CommandFixtures.CreateMobile(world, "low", "a novice", room);

        high.Master = player;
        high.Level = player.Level + GroupCommands.LevelSpread + 1;
        low.Master = player;
        low.Level = player.Level - GroupCommands.LevelSpread - 1;

        Assert.Contains("to high of a level", CommandFixtures.Run(world, player, "group high"));
        Assert.Contains("to low of a level", CommandFixtures.Run(world, player, "group low"));
    }

    [Fact]
    public void Group_RefusesAnotherPlayerAsAMember()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character other = CommandFixtures.CreatePlayer(world, "Other", room);

        other.Master = player;

        Assert.Contains("They are unable to join your group.", CommandFixtures.Run(world, player, "group other"));
    }

    [Fact]
    public void Group_ListingShowsTheHeaderAndEveryMember()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);

        pet.Master = player;
        pet.Leader = player;
        pet.Level = 3;
        pet.Vitals.Hit = 12;
        pet.Vitals.MaxHit = 40;
        pet.Vitals.Mana = 5;
        pet.Vitals.MaxMana = 20;
        pet.Vitals.Move = 60;
        pet.Vitals.MaxMove = 90;
        pet.Experience = 1234;

        string text = CommandFixtures.Run(world, player, "group");

        Assert.Contains("Tester's group:", text);
        Assert.Contains("[ 3 Mob] A pet", text);
        Assert.Contains("  12/  40 hp", text);
        Assert.Contains("   5/  20 mana", text);
        Assert.Contains("  60/  90 mv", text);
        Assert.Contains(" 1234 xp", text);
    }

    [Fact]
    public void Report_StatesTheVitalsToTheCharacterAndTheRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        RecordingSink sink = new();
        CommandContext context = new(player, world, sink);

        player.Vitals.Hit = 30;
        player.Vitals.MaxHit = 50;
        player.Vitals.Mana = 10;
        player.Vitals.MaxMana = 20;
        player.Vitals.Move = 40;
        player.Vitals.MaxMove = 80;
        player.Experience = 700;

        new Interpreter().Execute(context, "report");

        Assert.Contains("You say '{SI have 30/50 hp 10/20 mana 40/80 mv 700 xp.{x'", sink.TextFor(player));
        Assert.Contains("Tester says '{SI have 30/50 hp 10/20 mana 40/80 mv 700 xp.{x'", sink.TextFor(guard));
    }

    [Fact]
    public void Die_ReleasesFollowersAndUnheadsTheGroup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character master = CommandFixtures.CreatePlayer(world, "Master", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);
        Character member = CommandFixtures.CreateMobile(world, "member", "a member", room);
        RecordingSink sink = new();
        CommandContext context = new(player, world, sink);

        player.Master = master;
        pet.Master = player;
        member.Leader = player;

        Followers.Die(context, player);

        Assert.Null(player.Master);
        Assert.Null(player.Leader);
        Assert.Null(pet.Master);
        Assert.Same(member, member.Leader);
    }

    [Fact]
    public void RawKill_ReleasesTheFollowersOfTheDead()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3000));
        Room room = world.GetRoom(3000)!;
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        Character pet = CommandFixtures.CreateMobile(world, "pet", "a pet", room);
        Character killer = CommandFixtures.CreatePlayer(world, "Tester", room);
        RecordingSink sink = new();

        pet.Master = guard;

        new Fight(world, sink, new ScriptedRandom(4)).RawKill(guard, killer);

        Assert.Null(pet.Master);
    }
}
