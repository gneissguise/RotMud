using RotMud.Commands.Combat;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The assist tail of a combat round, <c>check_assist</c> (<c>fight.c:137</c>): who joins a
/// fight that is already running, and on whose side.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AssistTests
{
    /// <summary>Passes every one-in-two roll, so an assist gate never depends on chance.</summary>
    private sealed class WillingRandom : Random
    {
        public override int Next(int maxValue) => maxValue <= 1 ? 0 : 1;

        public override int Next(int minValue, int maxValue) => minValue;
    }

    /// <summary>Fails every roll, so nothing joins unless the branch has no roll.</summary>
    private sealed class QuietRandom : Random
    {
        public override int Next(int maxValue) => 0;

        public override int Next(int minValue, int maxValue) => minValue;
    }

    [Fact]
    public void Assist_AMobileGuardJoinsAFightAgainstAPlayer()
    {
        MudWorld world = NewWorld();
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character victim = Victim(world, room, level: 5);
        Character guard = Guard(world, room);

        guard.Offense |= OffenseFlags.AssistPlayers;
        player.StartFighting(victim);

        RecordingSink sink = new();
        new Fight(world, sink, new QuietRandom()).ViolenceUpdate();

        Assert.Same(victim, guard.Fighting);
        Assert.Contains("screams and attacks", sink.TextFor(player));
    }

    [Fact]
    public void Assist_AssistPlayersNeedsTheSixLevelMargin()
    {
        MudWorld world = NewWorld();
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character victim = Victim(world, room, level: 9);
        Character guard = Guard(world, room, level: 1);

        guard.Offense |= OffenseFlags.AssistPlayers;
        player.StartFighting(victim);

        new Fight(world, new RecordingSink(), new QuietRandom()).ViolenceUpdate();

        Assert.Null(guard.Fighting);
    }

    [Fact]
    public void Assist_APlayerWithAutoassistJoinsItsGroupMate()
    {
        MudWorld world = NewWorld();
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character victim = Victim(world, room, level: 5);
        Character friend = CommandFixtures.CreatePlayer(world, "Friend", room, level: 5);

        friend.Act |= (ActFlags)PlayerFlags.AutoAssist;
        friend.Leader = player;
        player.StartFighting(victim);

        new Fight(world, new RecordingSink(), new QuietRandom()).ViolenceUpdate();

        Assert.Same(victim, friend.Fighting);
    }

    [Fact]
    public void Assist_ACharmedFollowerJoinsItsMaster()
    {
        MudWorld world = NewWorld();
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character victim = Victim(world, room, level: 5);
        Character pet = Guard(world, room);

        pet.AffectedBy |= AffectedBy.Charm;
        pet.Leader = player;
        player.StartFighting(victim);

        new Fight(world, new RecordingSink(), new QuietRandom()).ViolenceUpdate();

        Assert.Same(victim, pet.Fighting);
    }

    [Fact]
    public void Assist_ASafeRoomRefusesTheAutoassist()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, flags: RoomFlags.Safe));

        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character victim = Victim(world, room, level: 5);
        Character friend = CommandFixtures.CreatePlayer(world, "Friend", room, level: 5);

        friend.Act |= (ActFlags)PlayerFlags.AutoAssist;
        friend.Leader = player;
        player.StartFighting(victim);

        RecordingSink sink = new();
        new Fight(world, sink, new QuietRandom()).ViolenceUpdate();

        Assert.Null(friend.Fighting);
        Assert.Contains("Not in this room.", sink.TextFor(friend));
    }

    [Fact]
    public void Assist_AssistAllBringsAMobileIntoAMobileFight()
    {
        (MudWorld world, Character attacker, Character victim, Character ally) = MobFight();

        ally.Offense |= OffenseFlags.AssistAll;

        new Fight(world, new RecordingSink(), new WillingRandom()).ViolenceUpdate();

        Assert.Same(victim, ally.Fighting);
    }

    [Fact]
    public void Assist_AssistRaceNeedsTheSameRace()
    {
        (MudWorld world, Character attacker, Character victim, Character ally) = MobFight();

        ally.Race = 2;
        ally.Offense |= OffenseFlags.AssistRace;

        new Fight(world, new RecordingSink(), new WillingRandom()).ViolenceUpdate();

        Assert.Null(ally.Fighting);

        ally.Race = attacker.Race;

        new Fight(world, new RecordingSink(), new WillingRandom()).ViolenceUpdate();

        Assert.Same(victim, ally.Fighting);
    }

    [Fact]
    public void Assist_AssistAlignNeedsTheSameAlignment()
    {
        (MudWorld world, Character attacker, Character victim, Character ally) = MobFight();

        attacker.Alignment = -500;
        ally.Alignment = 500;
        ally.Offense |= OffenseFlags.AssistAlign;

        new Fight(world, new RecordingSink(), new WillingRandom()).ViolenceUpdate();

        Assert.Null(ally.Fighting);

        ally.Alignment = attacker.Alignment;

        new Fight(world, new RecordingSink(), new WillingRandom()).ViolenceUpdate();

        Assert.Same(victim, ally.Fighting);
    }

    [Fact]
    public void Assist_AssistVnumNeedsTheSamePrototype()
    {
        MudWorld world = NewWorld();
        Room room = world.GetRoom(3001)!;
        Character attacker = Instanced(world, room, "wolf", Prototype(4100, "wolf"));
        Character victim = Victim(world, room, level: 5);
        Character ally = Instanced(world, room, "bear", Prototype(4101, "bear"));

        ally.Offense |= OffenseFlags.AssistVnum;
        attacker.StartFighting(victim);

        new Fight(world, new RecordingSink(), new WillingRandom()).ViolenceUpdate();

        Assert.Null(ally.Fighting);
    }

    [Fact]
    public void Assist_AssistVnumAcceptsTheSamePrototype()
    {
        MobileData wolf = Prototype(4100, "wolf");
        MudWorld world = NewWorld();
        Room room = world.GetRoom(3001)!;
        Character attacker = Instanced(world, room, "wolf", wolf);
        Character victim = Victim(world, room, level: 5);
        Character ally = Instanced(world, room, "wolf", wolf);

        ally.Offense |= OffenseFlags.AssistVnum;
        attacker.StartFighting(victim);

        new Fight(world, new RecordingSink(), new WillingRandom()).ViolenceUpdate();

        Assert.Same(victim, ally.Fighting);
    }

    [Fact]
    public void Assist_ABystanderWithNoAssistBitStaysOut()
    {
        (MudWorld world, _, _, Character ally) = MobFight();

        new Fight(world, new RecordingSink(), new WillingRandom()).ViolenceUpdate();

        Assert.Null(ally.Fighting);
    }

    [Fact]
    public void Assist_TheOneInTwoRollIsWhatKeepsAnAllyOut()
    {
        (MudWorld world, _, _, Character ally) = MobFight();

        ally.Offense |= OffenseFlags.AssistAll;

        new Fight(world, new RecordingSink(), new QuietRandom()).ViolenceUpdate();

        Assert.Null(ally.Fighting);
    }

    private static MudWorld NewWorld() =>
        CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

    private static Character Victim(MudWorld world, Room room, int level)
    {
        Character victim = CommandFixtures.CreateMobile(world, "goblin", "the goblin", room);

        victim.Level = level;
        victim.Vitals.MaxHit = 5000;
        victim.Vitals.Hit = 5000;
        victim.ArmorClass = [100, 100, 100, 100];
        return victim;
    }

    private static Character Guard(MudWorld world, Room room, int level = 5)
    {
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        guard.Level = level;
        guard.Vitals.MaxHit = 200;
        guard.Vitals.Hit = 200;
        guard.ArmorClass = [100, 100, 100, 100];
        return guard;
    }

    private static Character Instanced(MudWorld world, Room room, string name, MobileData prototype)
    {
        Character character = new(world.NewCharacterId(), name)
        {
            Prototype = prototype,
            Act = ActFlags.IsNpc,
            ShortDescription = prototype.ShortDescription,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
            Level = prototype.Level,
            ArmorClass = [100, 100, 100, 100],
        };

        character.Vitals.MaxHit = 200;
        character.Vitals.Hit = 200;

        world.AddCharacter(character);
        room.AddCharacter(character);
        return character;
    }

    private static MobileData Prototype(int vnum, string name) => new()
    {
        Vnum = vnum,
        PlayerName = name,
        ShortDescription = "the " + name,
        LongDescription = "A " + name + " is here.",
        Description = "",
        Level = 5,
    };

    private static (MudWorld World, Character Attacker, Character Victim, Character Ally) MobFight()
    {
        MudWorld world = NewWorld();
        Room room = world.GetRoom(3001)!;
        Character attacker = Guard(world, room);
        Character victim = Victim(world, room, level: 5);
        Character ally = Guard(world, room);

        attacker.StartFighting(victim);

        return (world, attacker, victim, ally);
    }
}
