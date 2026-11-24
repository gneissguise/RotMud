using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CharacterSaverTests
{

    private static readonly DateTimeOffset Now = new(2026, 10, 25, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Save_QueuesASnapshotOfAPlayer()
    {
        CharacterSaver saver = new(new FakeTimeProvider(Now));
        Character player = new(1, "Ameroth") { Level = 9 };

        saver.Save(player);

        Assert.Equal(1, saver.PendingCount);
    }

    [Fact]
    public void Save_IgnoresAMobile()
    {
        CharacterSaver saver = new(new FakeTimeProvider(Now));
        Character mobile = new(1, "guard city") { Act = Core.Flags.ActFlags.IsNpc };

        saver.Save(mobile);

        Assert.Equal(0, saver.PendingCount);
    }

    [Fact]
    public async Task SnapshotsCarryTheInjectedTimestampAndAreReadInOrder()
    {
        CharacterSaver saver = new(new FakeTimeProvider(Now));
        Character player = new(1, "Ameroth") { Level = 5 };

        saver.Save(player);

        player.Level = 6;
        saver.Save(player);

        List<CharacterSaveData> read = [];

        await foreach (CharacterSaveData save in saver.ReadAllAsync())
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

    [Fact]
    public async Task WaitForWriteAsync_HonoursCancellation()
    {
        CharacterSaver saver = new(new FakeTimeProvider(Now));
        using CancellationTokenSource stopping = new();

        Task written = saver.WaitForWriteAsync(stopping.Token);
        await stopping.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => written);
    }
}
