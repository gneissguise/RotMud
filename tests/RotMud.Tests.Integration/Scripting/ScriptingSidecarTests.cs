using RotMud.Headless;
using RotMud.Scripting.Client;
using RotMud.Scripting.Sidecar;

namespace RotMud.Tests.Integration;

/// <summary>
/// The JIT sidecar boundary: the AOT client can reach a separate process, and a submission runs
/// through the real Roslyn host rather than a mock.
/// </summary>
[Trait("Suite", "Integration")]
[Trait("Speed", "Slow")]
public sealed class ScriptingSidecarTests
{
    [Fact]
    public async Task TheSidecarEvaluatesASubmissionAndReturnsItsLines()
    {
        string root = HeadlessRunner.FindRepositoryRoot(AppContext.BaseDirectory);
        string corpus = Path.Combine(root, "rot14-src", "area");
        SidecarWorld world = SidecarWorld.Load(corpus);

        await using SidecarServer server = new(world, new ScriptingSidecarOptions
        {
            Port = 0,
            Token = "test",
            Timeout = TimeSpan.FromSeconds(15),
        });

        server.Start();

        await using ScriptingSidecarClient client = new(new ScriptingSidecarOptions
        {
            Port = server.Port,
            Token = "test",
            Timeout = TimeSpan.FromSeconds(15),
        });

        Assert.True(await client.PingAsync(TestContext.Current.CancellationToken));

        IReadOnlyList<string> lines = await client.EvaluateAsync(
            "1 + 1",
            "Sidecar",
            TestContext.Current.CancellationToken);
        Assert.Single(lines);
        Assert.Equal("2", lines[0]);
    }

    [Fact]
    public async Task TheSidecarRefusesAConnectionWithTheWrongToken()
    {
        string root = HeadlessRunner.FindRepositoryRoot(AppContext.BaseDirectory);
        string corpus = Path.Combine(root, "rot14-src", "area");
        SidecarWorld world = SidecarWorld.Load(corpus);

        await using SidecarServer server = new(world, new ScriptingSidecarOptions
        {
            Port = 0,
            Token = "test",
            Timeout = TimeSpan.FromSeconds(5),
        });

        server.Start();

        await using ScriptingSidecarClient client = new(new ScriptingSidecarOptions
        {
            Port = server.Port,
            Token = "wrong",
            Timeout = TimeSpan.FromSeconds(5),
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.PingAsync(TestContext.Current.CancellationToken).AsTask());
    }

    [Fact]
    public async Task TheRemoteEvaluatorQueuesTheSidecarResultOnThePulseLoop()
    {
        string root = HeadlessRunner.FindRepositoryRoot(AppContext.BaseDirectory);
        string corpus = Path.Combine(root, "rot14-src", "area");
        SidecarWorld world = SidecarWorld.Load(corpus);

        await using SidecarServer server = new(world, new ScriptingSidecarOptions
        {
            Port = 0,
            Token = "test",
            Timeout = TimeSpan.FromSeconds(15),
        });

        server.Start();

        await using RemoteScriptEvaluator evaluator = new(world.World, new ScriptingSidecarOptions
        {
            Port = server.Port,
            Token = "test",
            Timeout = TimeSpan.FromSeconds(15),
        });

        TaskCompletionSource<IReadOnlyList<string>> reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        evaluator.Submit(world.DefaultCharacter, "2 + 3", lines => reply.TrySetResult(lines));

        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(15));

        while (!reply.Task.IsCompleted)
        {
            world.World.DrainActions();
            await Task.Delay(10, timeout.Token);
        }

        IReadOnlyList<string> lines = await reply.Task;
        Assert.Single(lines);
        Assert.Equal("5", lines[0]);
    }
}
