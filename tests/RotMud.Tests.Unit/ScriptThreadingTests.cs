using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Scripting.Repl;
using RotMud.Server.Repl;

namespace RotMud.Tests.Unit;

/// <summary>
/// The threading contract of the C# session, which milestone 7.4 exists to pin: which thread a
/// submission runs on for each entry point, what crosses back to the pulse, and what stops two
/// submissions from interleaving.
/// </summary>
/// <remarks>
/// Every case here names a thread rather than assuming one. A dedicated <see cref="Thread"/> is
/// never a pool thread, so "the pulse drained this" and "the pool compiled this" can be told
/// apart by id without depending on how a test runner schedules its own work.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Slow")]
public class ScriptThreadingTests
{
    [Fact]
    public void EvalRunsItsSubmissionOnTheThreadThatDrainsThePulse()
    {
        Fixture f = Setup();
        IReadOnlyList<string> reply = [];
        int submittedOn = Environment.CurrentManagedThreadId;

        f.Console.Submit(f.Actor, "Environment.CurrentManagedThreadId", lines => reply = lines);

        Assert.Empty(reply);

        int drainedOn = RunOnItsOwnThread(f.World, action: null);

        Assert.Equal(drainedOn.ToString(), Assert.Single(reply));
        Assert.NotEqual(submittedOn.ToString(), Assert.Single(reply));
    }

    [Fact]
    public void EvalQueuesTheWholeSubmissionRatherThanRunningItAtTheCommand()
    {
        Fixture f = Setup();

        f.Console.Submit(f.Actor, "1 + 1", _ => { });

        Assert.Equal(1, f.World.PendingActionCount);
    }

    [Fact]
    public async Task TheSocketPathQueuesItsSubmissionOntoThePulse()
    {
        Fixture f = Setup();
        int callerThread = Environment.CurrentManagedThreadId;

        ValueTask<ScriptResult> pending = f.Socket.SubmitOnPulseAsync("Environment.CurrentManagedThreadId", TestContext.Current.CancellationToken);

        Assert.False(pending.IsCompleted);
        Assert.Equal(1, f.World.PendingActionCount);

        int drainedOn = RunOnItsOwnThread(f.World, action: null);

        ScriptResult result = await pending;

        Assert.True(result.Success);
        Assert.Equal(drainedOn.ToString(), result.Value);
        Assert.NotEqual(callerThread.ToString(), result.Value);
    }

    [Fact]
    public async Task AnnounceFromTheSocketPathReachesTheStaffOnlyThroughThePulse()
    {
        Fixture f = Setup();
        Character reader = f.Immortal("watcher");

        ValueTask<ScriptResult> pending = f.Socket.SubmitOnPulseAsync("Announce(\"a probe line\");", TestContext.Current.CancellationToken);

        Assert.Equal("", f.Sink.TextFor(reader));
        Assert.Equal(1, f.World.PendingActionCount);

        f.World.DrainActions();

        Assert.True((await pending).Success);
        Assert.Contains("a probe line", f.Sink.TextFor(reader), StringComparison.Ordinal);
    }

    [Fact]
    public void AnnounceFromEvalReachesTheStaffThroughTheQueueAndNotAtTheCommand()
    {
        Fixture f = Setup();
        Character reader = f.Immortal("watcher");

        f.Console.Submit(f.Actor, "Announce(\"from eval\");", _ => { });

        Assert.Equal("", f.Sink.TextFor(reader));
        Assert.Equal(1, f.World.PendingActionCount);

        f.World.DrainActions();

        Assert.Contains("from eval", f.Sink.TextFor(reader), StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondSubmissionIsRefusedWhileOneIsRunning()
    {
        Fixture f = Setup();
        f.Actor.Level = 50;

        // The first submission holds the session open until the test lets it go, which is what a
        // long compile looks like from the other side of the guard. The deadline inside the
        // script is what keeps a failed handshake from spinning a pool thread forever.
        Thread running = new(() => f.Socket.Submit(
            "Self!.Level = 60; var until = DateTime.UtcNow.AddSeconds(5); "
            + "while (Self!.Level != 70 && DateTime.UtcNow < until) { }"));

        running.Start();

        Assert.True(SpinWait.SpinUntil(() => f.Actor.Level == 60, TimeSpan.FromSeconds(10)));

        ScriptResult second = f.Socket.Submit("1 + 1");

        f.Actor.Level = 70;
        Assert.True(running.Join(TimeSpan.FromSeconds(10)), "the first submission did not finish");

        Assert.False(second.Success);
        Assert.Contains(
            "A submission is already running in this session.",
            Assert.Single(second.Diagnostics),
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheSocketSessionAndTheEvalSessionAreSeparate()
    {
        Fixture f = Setup();
        IReadOnlyList<string> reply = [];

        Assert.True(f.Socket.Submit("var shared = 41;").Success);

        f.Console.Submit(f.Actor, "shared + 1", lines => reply = lines);
        f.World.DrainActions();

        Assert.Contains("CS0103", Assert.Single(reply), StringComparison.Ordinal);
    }

    [Fact]
    public void OneCharactersEvalSessionIsNotAnothers()
    {
        Fixture f = Setup();
        Character other = CommandFixtures.CreatePlayer(f.World, "other", f.World.GetRoom(3001)!, level: Levels.HighImmortal);
        IReadOnlyList<string> first = [];
        IReadOnlyList<string> second = [];

        f.Console.Submit(f.Actor, "var mine = 41;", _ => { });
        f.World.DrainActions();
        f.Console.Submit(other, "mine + 1", lines => second = lines);
        f.World.DrainActions();
        f.Console.Submit(f.Actor, "mine + 1", lines => first = lines);
        f.World.DrainActions();

        Assert.Contains("CS0103", Assert.Single(second), StringComparison.Ordinal);
        Assert.Equal("42", Assert.Single(first));
    }

    // ---------------------------------------------------------------- fixture

    /// <summary>
    /// Runs a picture of one pulse on a thread of its own and answers that thread's id.
    /// </summary>
    /// <remarks>
    /// The id is read on the thread itself, so it is the id of the thread that would drain the
    /// world's queue. A dedicated thread is not a pool thread, which is what makes it usable as
    /// the far side of a "not that one" assertion.
    /// </remarks>
    private static int RunOnItsOwnThread(MudWorld world, Action? action)
    {
        int id = 0;
        Exception? failure = null;

        Thread thread = new(() =>
        {
            try
            {
                id = Environment.CurrentManagedThreadId;
                action?.Invoke();
                world.DrainActions();
            }
            catch (Exception error)
            {
                failure = error;
            }
        });

        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "the pulse thread did not finish");

        if (failure is not null)
        {
            throw new InvalidOperationException("the pulse thread failed", failure);
        }

        return id;
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(
            world,
            "tester",
            world.GetRoom(3001)!,
            level: Levels.HighImmortal);

        return new Fixture(world, actor);
    }

    /// <summary>
    /// One world, one console, and one socket session, all over the same sink.
    /// </summary>
    /// <remarks>
    /// The socket host is given the acting character even though a real listener starts with none,
    /// because the case that matters here reads <c>Self</c> to hold a submission open; who a socket
    /// session answers for is 7.2's contract, not this one.
    /// </remarks>
    private sealed class Fixture
    {
        public Fixture(MudWorld world, Character actor)
        {
            World = world;
            Actor = actor;
            Console = new EvalConsole(world, Sink);
            Socket = ScriptSessions.Create(world, Sink, actor);
        }

        public MudWorld World { get; }

        public Character Actor { get; }

        public RecordingSink Sink { get; } = new();

        public EvalConsole Console { get; }

        public ScriptHost Socket { get; }

        /// <summary>A reader who passes the broadcast's own gate for the staff channel.</summary>
        /// <param name="name">Name of the reader.</param>
        public Character Immortal(string name)
        {
            Character reader = CommandFixtures.CreatePlayer(
                World,
                name,
                World.GetRoom(3001)!,
                level: Levels.Implementor);

            reader.Wiznet = WiznetFlags.On;

            return reader;
        }
    }
}
