using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The two background writers and their shutdown contract: stopping the host must write what a
/// halt has just queued rather than abandon it.
/// </summary>
/// <remarks>
/// Both loops used to read with the stopping token, so <c>ServerControl.Halt</c> could snapshot
/// every attached player and then let the process exit having written none of them. The cases
/// below queue work while no worker is running, start the worker, and stop it, which is the one
/// order where a cancelled read would provably lose every row.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class WorkerDrainTests
{
    private const int Queued = 40;

    private static Character Player(string name, int level) => new(1, name) { Level = level };

    [Fact]
    public async Task SavingStopWritesEveryQueuedSnapshot()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();
        CharacterSaver saver = new(TimeProvider.System);

        for (int index = 0; index < Queued; index++)
        {
            Assert.True(await repository.CreateAsync(
                CharacterSaveData.FromCharacter(Player($"Player{index}", 1), DateTimeOffset.UnixEpoch),
                "argon2-placeholder", TestContext.Current.CancellationToken));
        }

        // Queued with nobody reading, which is the state a halt leaves the queue in.
        for (int index = 0; index < Queued; index++)
        {
            saver.Save(Player($"Player{index}", 42));
        }

        Assert.Equal(Queued, saver.PendingCount);

        CharacterSaveWorker worker = new(
            saver,
            repository,
            NullLogger<CharacterSaveWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);

        // A hang here is the defect this test exists for, so it fails rather than blocking.
        await worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        Assert.Equal(0, saver.PendingCount);

        for (int index = 0; index < Queued; index++)
        {
            CharacterSaveData loaded = Assert.IsType<CharacterSaveData>(
                await repository.LoadAsync($"player{index}", TestContext.Current.CancellationToken));

            Assert.Equal(42, loaded.Level);
        }
    }

    [Fact]
    public async Task DeletingStopPerformsEveryQueuedRemoval()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();
        CharacterDeleter deleter = new();

        for (int index = 0; index < Queued; index++)
        {
            Assert.True(await repository.CreateAsync(
                CharacterSaveData.FromCharacter(Player($"Player{index}", 40), DateTimeOffset.UnixEpoch),
                "argon2-placeholder", TestContext.Current.CancellationToken));

            deleter.Delete($"player{index}");
        }

        Assert.Equal(Queued, deleter.PendingCount);

        CharacterDeleteWorker worker = new(
            deleter,
            repository,
            NullLogger<CharacterDeleteWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        Assert.Equal(0, deleter.PendingCount);
        Assert.Equal(0, await repository.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void AClosedSaveQueueAcceptsNothingAndDropsWhatArrives()
    {
        CharacterSaver saver = new(TimeProvider.System);

        saver.Complete();
        saver.Save(Player("Late", 3));

        Assert.Equal(0, saver.PendingCount);
    }

    [Fact]
    public void AClosedDeleteQueueAcceptsNothingAndDropsWhatArrives()
    {
        CharacterDeleter deleter = new();

        deleter.Complete();
        deleter.Delete("nobody");

        Assert.Equal(0, deleter.PendingCount);
    }

    [Fact]
    public async Task StoppingAWorkerWithNothingQueuedReturnsWithoutHanging()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();
        CharacterSaver saver = new(TimeProvider.System);

        CharacterSaveWorker worker = new(
            saver,
            repository,
            NullLogger<CharacterSaveWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        Assert.Equal(0, saver.PendingCount);
    }

    [Fact]
    public async Task WaitForWriteAsync_CompletesOnceTheWorkerStoresTheCharacter()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();
        CharacterSaver saver = new(TimeProvider.System);

        Assert.True(await repository.CreateAsync(
            CharacterSaveData.FromCharacter(Player("Waiting", 1), DateTimeOffset.UnixEpoch),
            "argon2-placeholder", TestContext.Current.CancellationToken));

        Task written = saver.WaitForWriteAsync(TestContext.Current.CancellationToken);
        saver.Save(Player("Waiting", 42));

        Assert.False(written.IsCompleted);

        CharacterSaveWorker worker = new(
            saver,
            repository,
            NullLogger<CharacterSaveWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await written.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        await worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        CharacterSaveData loaded = Assert.IsType<CharacterSaveData>(
            await repository.LoadAsync("waiting", TestContext.Current.CancellationToken));

        Assert.Equal(42, loaded.Level);
    }

    [Fact]
    public async Task AnExpiredShutdownTokenDoesNotFaultTheStop()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();
        CharacterSaver saver = new(TimeProvider.System);

        for (int index = 0; index < Queued; index++)
        {
            Assert.True(await repository.CreateAsync(
                CharacterSaveData.FromCharacter(Player($"Player{index}", 1), DateTimeOffset.UnixEpoch),
                "argon2-placeholder", TestContext.Current.CancellationToken));

            saver.Save(Player($"Player{index}", 55));
        }

        CharacterSaveWorker worker = new(
            saver,
            repository,
            NullLogger<CharacterSaveWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);

        // The host cancels this token when the shutdown budget runs out. Draining is best effort
        // from that point, so StopAsync must report the loss rather than throw: one round ago the
        // rethrow escaped StopAsync as an unhandled AggregateException after a normal Ctrl+C.
        using CancellationTokenSource expired = new();
        await expired.CancelAsync();

        await worker.StopAsync(expired.Token).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // The queue was closed, not emptied, so a second stop still writes everything.
        await worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        Assert.Equal(0, saver.PendingCount);

        for (int index = 0; index < Queued; index++)
        {
            CharacterSaveData loaded = Assert.IsType<CharacterSaveData>(
                await repository.LoadAsync($"player{index}", TestContext.Current.CancellationToken));

            Assert.Equal(55, loaded.Level);
        }
    }
}
