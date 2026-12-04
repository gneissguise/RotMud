using RotMud.Core.Domain;
using RotMud.Server.Repl;
using RotMud.Server.Security;

namespace RotMud.Tests.Unit;

/// <summary>
/// The transient development Implementor: one session at a time, released when the session ends,
/// including when the wait for the attach is abandoned.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class DevelopmentAdminTests
{
    [Fact]
    public async Task ACancelledOpenReleasesTheSlotForTheNextAttempt()
    {
        using ReplFixtures fixture = new();
        DevelopmentAdmin admin = fixture.DevelopmentAccount("letmein");
        using CancellationTokenSource cancelled = new();

        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await admin.OpenAsync(cancelled.Token));

        // Without the release the next attempt answers "Login refused." until the process restarts.
        Character? opened = await admin.OpenAsync(CancellationToken.None);

        Assert.NotNull(opened);

        admin.Release(opened!);
    }

    [Fact]
    public async Task ASecondOpenWhileOneIsLiveIsRefused()
    {
        using ReplFixtures fixture = new();
        DevelopmentAdmin admin = fixture.DevelopmentAccount("letmein");

        Character? first = await admin.OpenAsync(CancellationToken.None);
        Character? second = await admin.OpenAsync(CancellationToken.None);

        Assert.NotNull(first);
        Assert.Null(second);

        admin.Release(first!);
    }
}
