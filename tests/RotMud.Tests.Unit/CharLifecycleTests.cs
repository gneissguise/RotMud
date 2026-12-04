using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Commands.World;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// The character lifecycle: the decay of an abandoned pet, the idle timer that opens the void,
/// the forced quit behind it, and the ways a session ends without being asked.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CharLifecycleTests
{
    private sealed class FakeDirectory : IConnectionDirectory
    {
        public HashSet<Character> Sessions { get; } = [];

        public bool HasSession(Character character) => Sessions.Contains(character);

        public IReadOnlyList<SessionInfo> Snapshot() => [];

        public SnoopResult Snoop(Character watcher, Character target) => SnoopResult.Started;

        public void ClearSnoops(Character watcher)
        {
        }

        public bool SwitchInto(Character staff, Character mobile) => false;

        public bool ReturnToBody(Character body) => false;

        public bool Disconnect(long sessionId) => true;
    }

    [Fact]
    public void Decay_AnAbandonedPetTurnsToDustAfterSixHours()
    {
        (MudWorld world, Room room, _) = OneRoom();
        Character pet = CommandFixtures.CreateMobile(world, "dog", "a dog", room);

        pet.Hastimer = true;

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour < CharUpdate.DustAfter; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.Contains(pet, world.Characters);

        CharUpdate.Tick(world, sink, random);

        Assert.DoesNotContain(pet, world.Characters);
        Assert.Null(pet.InRoom);
        Assert.Contains("decays into dust", sink.Text);
    }

    [Fact]
    public void Decay_TakesTheCarriedObjectsWithIt()
    {
        (MudWorld world, Room room, _) = OneRoom();
        Character pet = CommandFixtures.CreateMobile(world, "dog", "a dog", room);
        GameObject loot = Item(world, room);
        GameObject nested = Item(world, room);

        pet.Hastimer = true;
        pet.AddCarried(loot);
        loot.AddContent(nested);

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour <= CharUpdate.DustAfter; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.DoesNotContain(loot, world.GameObjects);
        Assert.DoesNotContain(nested, world.GameObjects);
    }

    [Fact]
    public void Decay_LeavesAnOrdinaryMobileAlone()
    {
        (MudWorld world, Room room, _) = OneRoom();
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour < 20; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.Contains(guard, world.Characters);
    }

    [Fact]
    public void Void_AnIdlePlayerIsParkedInLimbo()
    {
        (MudWorld world, Room home, Character player) = OneRoom();

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour < CharUpdate.VoidAfter; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.Equal(world.GetRoom(RoomVnums.Limbo), player.InRoom);
        Assert.Same(home, player.WasInRoom);
        Assert.Equal(CharUpdate.VoidAfter, player.Timer);
        Assert.Contains("You disappear into the void.", sink.TextFor(player));
        Assert.Contains("disappears into the void", sink.TextFor(Witness(world)));
        Assert.Contains(player, sink.SavedCharacters);
    }

    [Fact]
    public void Void_DoesNotSaveALevelOnePlayer()
    {
        (MudWorld world, _, Character player) = OneRoom();

        player.Level = 1;

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour <= CharUpdate.VoidAfter; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.Equal(world.GetRoom(RoomVnums.Limbo), player.InRoom);
        Assert.DoesNotContain(player, sink.SavedCharacters);
    }

    [Fact]
    public void Void_ReleasesAFightThePlayerHadStarted()
    {
        (MudWorld world, Room room, Character player) = OneRoom();
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        player.StartFighting(guard);
        guard.StartFighting(player);

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour <= CharUpdate.VoidAfter; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.Null(player.Fighting);
        Assert.Null(guard.Fighting);
    }

    [Fact]
    public void Void_NeverReopensWhileThePlayerIsAlreadyAway()
    {
        (MudWorld world, Room home, Character player) = OneRoom();

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour < CharUpdate.VoidAfter + 6; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.Equal(world.GetRoom(RoomVnums.Limbo), player.InRoom);
        Assert.Same(home, player.WasInRoom);
    }

    [Fact]
    public void StopIdling_ReturnsThePlayerToTheRoomTheyLeft()
    {
        (MudWorld world, Room home, Character player) = OneRoom();

        player.WasInRoom = home;
        player.MoveToRoom(world.GetRoom(RoomVnums.Limbo)!);
        player.Timer = 14;

        RecordingSink sink = new();
        CommandContext context = new(player, world, sink);

        Assert.True(CharUpdate.StopIdling(context, player));

        Assert.Same(home, player.InRoom);
        Assert.Null(player.WasInRoom);
        Assert.Equal(0, player.Timer);
        Assert.Contains("has returned from the void", sink.TextFor(Witness(world)));
    }

    [Fact]
    public void StopIdling_IgnoresAPlayerWhoIsNotInTheVoid()
    {
        (MudWorld world, Room home, Character player) = OneRoom();

        player.Timer = 9;

        RecordingSink sink = new();
        CommandContext context = new(player, world, sink);

        Assert.False(CharUpdate.StopIdling(context, player));

        Assert.Same(home, player.InRoom);
        Assert.Equal(9, player.Timer);
        Assert.Empty(sink.Writes);
    }

    [Fact]
    public void AutoQuit_DismissesAPlayerPastThirtyIdleHours()
    {
        (MudWorld world, _, Character player) = OneRoom();

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour <= CharUpdate.AutoQuitAfter; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.Empty(sink.ClosedSessions);

        CharUpdate.Tick(world, sink, random);

        Assert.Single(sink.ClosedSessions);
        Assert.Same(player, sink.ClosedSessions[0]);
        Assert.Contains(player, sink.SavedCharacters);
        Assert.Contains("Reality is attacking you!", sink.TextFor(player));
    }

    [Fact]
    public void Quit_RefusesAFightingCharacter()
    {
        (MudWorld world, Room room, Character player) = OneRoom();
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        player.StartFighting(guard);

        RecordingSink sink = new();
        QuitCommand.Execute(new CommandContext(player, world, sink), default);

        Assert.Contains("No way! You are fighting.", sink.TextFor(player));
        Assert.Empty(sink.ClosedSessions);
    }

    [Fact]
    public void Immortal_IsNeverCollectedByTheIdleSweep()
    {
        (MudWorld world, Room home, Character player) = OneRoom();

        player.Level = Levels.Immortal;

        RecordingSink sink = new();
        Random random = new(1);

        for (int hour = 0; hour < 40; hour++)
        {
            CharUpdate.Tick(world, sink, random);
        }

        Assert.Same(home, player.InRoom);
        Assert.Equal(0, player.Timer);
        Assert.Empty(sink.ClosedSessions);
    }

    [Fact]
    public void Force_AFightingPlayerPaysTheFightingPenalty()
    {
        (MudWorld world, Room room, Character player) = OneRoom();
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        Fund(player, 500);
        player.StartFighting(guard);
        guard.StartFighting(player);

        long before = player.Experience;

        RecordingSink sink = new();
        QuitCommand.Force(new CommandContext(player, world, sink));

        Assert.Equal(before - QuitCommand.FightingPenalty, player.Experience);
        Assert.Null(player.Fighting);
        Assert.Single(sink.ClosedSessions);
        Assert.Same(player, sink.ClosedSessions[0]);
        Assert.Contains(player, sink.SavedCharacters);
    }

    [Fact]
    public void Force_AnIncapacitatedPlayerPaysTheBiggerPenalty()
    {
        (MudWorld world, _, Character player) = OneRoom();

        Fund(player, 500);
        player.Position = Positions.Incap;

        long before = player.Experience;

        RecordingSink sink = new();
        QuitCommand.Force(new CommandContext(player, world, sink));

        Assert.Equal(before - QuitCommand.StunnedPenalty, player.Experience);
        Assert.Single(sink.ClosedSessions);
    }

    [Fact]
    public void Force_RefusesAnImmortalAndAMobile()
    {
        (MudWorld world, Room room, Character player) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Staffer", room);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        staff.Level = Levels.Immortal;

        RecordingSink sink = new();
        QuitCommand.Force(new CommandContext(staff, world, sink));
        QuitCommand.Force(new CommandContext(guard, world, sink));
        QuitCommand.Force(new CommandContext(player, world, sink));

        Assert.Single(sink.ClosedSessions);
        Assert.Same(player, sink.ClosedSessions[0]);
    }

    [Fact]
    public void DismissDuplicates_QuitsTheAlternateThatIsAlreadyPlaying()
    {
        (MudWorld world, Room room, Character player) = OneRoom();
        Character alternate = CommandFixtures.CreatePlayer(world, "Alt", room);
        Character staff = CommandFixtures.CreatePlayer(world, "Staffer", room);

        staff.Level = Levels.Immortal;
        player.Dupes.Add("Alt");
        player.Dupes.Add("Staffer");
        player.Dupes.Add("Nobody");

        RecordingSink sink = new();
        QuitCommand.DismissDuplicates(new CommandContext(player, world, sink));

        Assert.Single(sink.ClosedSessions);
        Assert.Same(alternate, sink.ClosedSessions[0]);
    }

    [Fact]
    public void Tell_ALinkDeadRecipientHasTheLineHeld()
    {
        (MudWorld world, _, Character speaker) = OneRoom();
        Character listener = CommandFixtures.CreatePlayer(world, "Listener", speaker.InRoom!);

        FakeDirectory directory = new();
        directory.Sessions.Add(speaker);

        RecordingSink sink = new();
        CommandContext context = new(speaker, world, sink, connections: directory);

        TellCommand.Execute(context, "listener meet me at the temple");

        Assert.Contains("misplaced", sink.TextFor(speaker));
        Assert.Single(listener.BufferedTells);
        Assert.Contains("tells you", listener.BufferedTells[0]);
    }

    [Fact]
    public void Tell_AVisibleRecipientIsToldDirectly()
    {
        (MudWorld world, _, Character speaker) = OneRoom();
        Character listener = CommandFixtures.CreatePlayer(world, "Listener", speaker.InRoom!);

        FakeDirectory directory = new();
        directory.Sessions.Add(speaker);
        directory.Sessions.Add(listener);

        RecordingSink sink = new();
        CommandContext context = new(speaker, world, sink, connections: directory);

        TellCommand.Execute(context, "listener meet me at the temple");

        Assert.Empty(listener.BufferedTells);
        Assert.Contains("tells you", sink.TextFor(listener));
    }

    [Fact]
    public void LiveObjectList_StaysInAppendOrderThroughRandomAddAndRemove()
    {
        MudWorld world = new();
        List<GameObject> pool = [];
        List<GameObject> expected = [];

        for (int index = 0; index < 32; index++)
        {
            pool.Add(LiveItem(4000 + index));
        }

        Random random = new(20261203);

        for (int step = 0; step < 300; step++)
        {
            GameObject item = pool[random.Next(pool.Count)];

            if (random.Next(2) == 0)
            {
                if (!expected.Contains(item))
                {
                    world.AddGameObject(item);
                    expected.Add(item);
                }
            }
            else if (expected.Remove(item))
            {
                Assert.True(world.RemoveGameObject(item));
            }

            Assert.Equal(expected.Count, world.GameObjects.Count);

            List<GameObject> forward = [.. world.GameObjects];
            Assert.Equal(expected, forward);

            List<GameObject> reverse = [];

            for (GameObject? current = world.GameObjects.Tail; current is not null; current = current.PrevLive)
            {
                reverse.Add(current);
            }

            reverse.Reverse();
            Assert.Equal(expected, reverse);

            for (int index = 0; index < expected.Count; index++)
            {
                Assert.Same(expected[index], world.GameObjects[index]);
            }
        }
    }

    private static void Fund(Character character, long amount) =>
        character.Experience = (Experience.Cost(character) * character.Level) + amount;

    private static Character Witness(MudWorld world)
    {
        foreach (Character character in world.Characters)
        {
            if (character.Name == "Watcher")
            {
                return character;
            }
        }

        throw new InvalidOperationException("The witness is missing from the world.");
    }

    private static GameObject LiveItem(int vnum) => GameObject.FromPrototype(new ObjectData
    {
        Vnum = vnum,
        Name = "live item",
        ShortDescription = "a live item",
        Description = "",
    });

    private static GameObject Item(MudWorld world, Room room)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 3120,
            Name = "rock",
            ShortDescription = "a rock",
            Description = "",
        });

        world.AddGameObject(item);
        room.AddObject(item);
        return item;
    }

    private static (MudWorld World, Room Room, Character Player) OneRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(RoomVnums.Limbo));

        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);

        // A mobile witness, because a second player would idle out during a long sweep.
        CommandFixtures.CreateMobile(world, "Watcher", "the watcher", room);

        player.Vitals.MaxHit = 100;
        player.Vitals.Hit = 100;

        return (world, room, player);
    }
}
