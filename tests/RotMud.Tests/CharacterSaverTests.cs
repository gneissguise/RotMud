using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;

namespace RotMud.Tests;

public class CharacterSaverTests
{
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 25, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Save_QueuesASnapshotOfAPlayer()
    {
        CharacterSaver saver = new(new FixedClock(Now));
        Character player = new(1, "Ameroth") { Level = 9 };

        saver.Save(player);

        Assert.Equal(1, saver.PendingCount);
    }

    [Fact]
    public void Save_IgnoresAMobile()
    {
        CharacterSaver saver = new(new FixedClock(Now));
        Character mobile = new(1, "guard city") { Act = Core.Flags.ActFlags.IsNpc };

        saver.Save(mobile);

        Assert.Equal(0, saver.PendingCount);
    }

    [Fact]
    public async Task SnapshotsCarryTheInjectedTimestampAndAreReadInOrder()
    {
        CharacterSaver saver = new(new FixedClock(Now));
        Character player = new(1, "Ameroth") { Level = 5 };

        saver.Save(player);

        player.Level = 6;
        saver.Save(player);

        List<CharacterSaveData> read = [];
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(5));

        await foreach (CharacterSaveData save in saver.ReadAllAsync(cts.Token))
        {
            read.Add(save);

            if (read.Count == 2)
            {
                break;
            }
        }

        Assert.Equal(5, read[0].Level);
        Assert.Equal(6, read[1].Level);
        Assert.All(read, save => Assert.Equal(Now, save.SavedAt));
    }
}
