using System.Diagnostics;
using RotMud.Commands.Combat;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using Xunit.Abstractions;

namespace RotMud.Tests.Performance;

/// <summary>
/// The combat soak: a thousand rounds of four against four, and a thousand kills, measured rather
/// than asserted about in the fast loop.
/// </summary>
/// <remarks>
/// <para>
/// This runs on demand with the rest of the performance suite. The numbers worth watching are
/// whether a round's cost stays flat as the round number grows, and whether the world's collections
/// come back to their starting size after every body that dies. A fight is the one place the engine
/// rewrites a cyclic graph: two <c>Fighting</c> pointers, two room lists, an experience award, and a
/// corpse all move in the same call.
/// </para>
/// <para>
/// The ceilings are deliberately loose, because a shared machine is not a benchmark harness;
/// <c>tools/test-perf.sh</c> is where the tight numbers live. What a failure here means is that
/// something became quadratic or started leaking, not that a microsecond was lost.
/// </para>
/// </remarks>
[Trait("Suite", "Performance")]
[Trait("Speed", "Slow")]
public class CombatSoakTests
{
    private const int Arena = 3001;

    private readonly ITestOutputHelper _output;

    public CombatSoakTests(ITestOutputHelper output) => _output = output;

    /// <summary>
    /// A thousand rounds with nobody dying: the cost per round and the allocations per round are
    /// reported, and the world holds exactly the eight fighters it started with.
    /// </summary>
    [Fact]
    public void AThousandRoundsOverEightCombatantsStayWithinTheCeiling()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(Arena));
        Room room = world.GetRoom(Arena)!;

        for (int index = 0; index < 4; index++)
        {
            Character player = CommandFixtures.CreatePlayer(world, "Player" + index, room, level: 30);
            Character mob = CommandFixtures.CreateMobile(world, "mob" + index, "the mob", room);

            player.Class = 3;
            player.ArmorClass = [100, 100, 100, 100];
            player.Vitals.MaxHit = 30_000;
            player.Vitals.Hit = 30_000;

            mob.Level = 30;
            mob.ArmorClass = [100, 100, 100, 100];
            mob.Vitals.MaxHit = 30_000;
            mob.Vitals.Hit = 30_000;

            player.StartFighting(mob);
            mob.StartFighting(player);
        }

        Fight fight = new(world, new NullSink(), new Random(20261130));
        long before = GC.GetAllocatedBytesForCurrentThread();

        Stopwatch elapsed = Stopwatch.StartNew();

        for (int round = 0; round < 1_000; round++)
        {
            fight.ViolenceUpdate();
        }

        elapsed.Stop();

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        _output.WriteLine(
            $"soak: 1,000 rounds in {elapsed.ElapsedMilliseconds} ms, "
            + $"{allocated / 1_000} bytes/round over 8 fighters");

        Assert.Equal(8, world.Characters.Count);
        Assert.Equal(8, Roommates(room));
        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(30), $"A thousand rounds took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// A thousand kills leave nothing behind: after every body is made into a corpse the world is
    /// back to its four players, and the floor is the only thing that grew.
    /// </summary>
    [Fact]
    public void AThousandKillsDoNotGrowTheWorld()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(Arena));
        Room room = world.GetRoom(Arena)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 50);

        player.Class = 3;
        player.ArmorClass = [100, 100, 100, 100];
        player.Vitals.MaxHit = 30_000;
        player.Vitals.Hit = 30_000;

        Fight fight = new(world, new NullSink(), new Random(11));

        Stopwatch elapsed = Stopwatch.StartNew();

        for (int kill = 0; kill < 1_000; kill++)
        {
            Character victim = CommandFixtures.CreateMobile(world, "goblin" + kill, "the goblin", room);

            victim.Level = 1;
            victim.ArmorClass = [100, 100, 100, 100];
            victim.Vitals.MaxHit = 10;
            victim.Vitals.Hit = 1;

            fight.Damage(player, victim, 20, AttackTable.TypeHit, DamageClass.Slash, false);

            Assert.DoesNotContain(victim, world.Characters);
            Assert.Single(world.Characters);
        }

        elapsed.Stop();

        _output.WriteLine($"soak: 1,000 kills in {elapsed.ElapsedMilliseconds} ms");

        Assert.Single(world.Characters);
        Assert.Equal(1, Roommates(room));
        Assert.Empty(world.GameObjects);
        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(30), $"A thousand kills took {elapsed.Elapsed}.");
    }

    private static int Roommates(Room room)
    {
        int count = 0;

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            count++;
        }

        return count;
    }
}
