using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Server.Net;
using RotMud.Server.Net.Routing;

namespace RotMud.Tests.Unit;

/// <summary>
/// The command routing stages, tested without a socket.
/// </summary>
/// <remarks>
/// Each stage answers one question about one line: is this page, password, editor, game, or login
/// text. The router test pins the order and the stop at the first consumer.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class StageOrderTests
{
    [Fact]
    public void StandardStages_RunInTheSourceOrder()
    {
        SessionRegistry sessions = new();
        MudWorld world = new();
        RecordingSink sink = new();

        DescriptorRouter router = new(
            sessions,
            new RecordingLogin(),
            new RecordingPager(false),
            new RecordingPassword(false),
            new RecordingExecutor(),
            world,
            sink);

        Assert.Collection(
            router.Stages,
            stage => Assert.IsType<IdleWakeStage>(stage),
            stage => Assert.IsType<PagerStage>(stage),
            stage => Assert.IsType<PasswordStage>(stage),
            stage => Assert.IsType<OlcStage>(stage),
            stage => Assert.IsType<PlayStage>(stage),
            stage => Assert.IsType<LoginStage>(stage));
    }

    [Fact]
    public void PlayStage_ExecutesAPlayingLineAndMarksThePrompt()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        RecordingExecutor executor = new();
        CommandRoute route = NewRoute(session, "look", withCharacter: true);

        RouterStep step = new PlayStage(executor).Step(in route);

        Assert.Equal(RouterStep.Consumed, step);
        Assert.True(session.PromptPending);
        Assert.Equal(("look", false), Assert.Single(executor.Calls));
    }

    [Fact]
    public void PlayStage_IgnoresALoginLine()
    {
        DescriptorData session = NewSession(ConnectionState.GetName);
        RecordingExecutor executor = new();
        CommandRoute route = NewRoute(session, "look");

        RouterStep step = new PlayStage(executor).Step(in route);

        Assert.Equal(RouterStep.Continue, step);
        Assert.False(session.PromptPending);
        Assert.Empty(executor.Calls);
    }

    [Fact]
    public void PlayStage_IgnoresAPlayingSessionWithNoCharacter()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        RecordingExecutor executor = new();
        CommandRoute route = new(session, "look".AsSpan(), default, hasContext: false);

        RouterStep step = new PlayStage(executor).Step(in route);

        Assert.Equal(RouterStep.Continue, step);
        Assert.False(session.PromptPending);
        Assert.Empty(executor.Calls);
    }

    [Fact]
    public void LoginStage_HandlesALoginLineWithoutMarkingThePrompt()
    {
        DescriptorData session = NewSession(ConnectionState.GetName);
        RecordingLogin login = new();
        CommandRoute route = NewRoute(session, "Prober");

        RouterStep step = new LoginStage(login).Step(in route);

        Assert.Equal(RouterStep.Consumed, step);
        Assert.False(session.PromptPending);
        Assert.Equal("Prober", Assert.Single(login.Lines));
    }

    [Fact]
    public void LoginStage_IgnoresAPlayingLine()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        RecordingLogin login = new();
        CommandRoute route = NewRoute(session, "look");

        RouterStep step = new LoginStage(login).Step(in route);

        Assert.Equal(RouterStep.Continue, step);
        Assert.Empty(login.Lines);
    }

    [Fact]
    public void PagerStage_ConsumesWhenThePageAdvances()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        RecordingPager pager = new(result: true);
        CommandRoute route = NewRoute(session, " ", withCharacter: true);

        RouterStep step = new PagerStage(pager).Step(in route);

        Assert.Equal(RouterStep.Consumed, step);
        Assert.True(session.PromptPending);
        Assert.Equal(" ", Assert.Single(pager.Lines));
    }

    [Fact]
    public void PagerStage_ContinuesWhenNoPageIsWaiting()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        RecordingPager pager = new(result: false);
        CommandRoute route = NewRoute(session, "look", withCharacter: true);

        RouterStep step = new PagerStage(pager).Step(in route);

        Assert.Equal(RouterStep.Continue, step);
        Assert.False(session.PromptPending);
    }

    [Fact]
    public void PasswordStage_ConsumesWhenAPromptIsOutstanding()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        RecordingPassword passwords = new(result: true);
        CommandRoute route = NewRoute(session, "hunter2", withCharacter: true);

        RouterStep step = new PasswordStage(passwords).Step(in route);

        Assert.Equal(RouterStep.Consumed, step);
        Assert.True(session.PromptPending);
        Assert.Equal("hunter2", Assert.Single(passwords.Lines));
    }

    [Fact]
    public void PasswordStage_ContinuesWhenNoPromptIsOutstanding()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        RecordingPassword passwords = new(result: false);
        CommandRoute route = NewRoute(session, "look", withCharacter: true);

        RouterStep step = new PasswordStage(passwords).Step(in route);

        Assert.Equal(RouterStep.Continue, step);
        Assert.False(session.PromptPending);
    }

    [Fact]
    public void OlcStage_ContinuesWhenNoEditorIsOpen()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        RecordingExecutor executor = new();
        CommandRoute route = NewRoute(session, "look", withCharacter: true);

        RouterStep step = new OlcStage(executor).Step(in route);

        Assert.Equal(RouterStep.Continue, step);
        Assert.False(session.PromptPending);
        Assert.Empty(executor.Calls);
    }

    [Fact]
    public void OlcStage_FallsThroughToALiteralCommandWhenTheEditorDoesNotKnowTheWord()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        CommandContext context = NewContext(session);
        RecordingExecutor executor = new();
        session.Olc.Open(OlcState.Room, context.Character.InRoom!.Vnum);
        CommandRoute route = new(session, "notacommand".AsSpan(), context, hasContext: true);

        RouterStep step = new OlcStage(executor).Step(in route);

        Assert.Equal(RouterStep.Consumed, step);
        Assert.True(session.PromptPending);
        Assert.Equal(("notacommand", true), Assert.Single(executor.Calls));
    }

    [Fact]
    public void IdleWakeStage_DoesNotConsume()
    {
        DescriptorData session = NewSession(ConnectionState.Playing);
        CommandRoute route = NewRoute(session, "look", withCharacter: true);

        RouterStep step = new IdleWakeStage().Step(in route);

        Assert.Equal(RouterStep.Continue, step);
    }

    [Fact]
    public void Router_BuildsAContextOnlyForAPlayingCharacter()
    {
        SessionRegistry sessions = new();
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        RecordingSink sink = new();
        RecordingStage probe = new(RouterStep.Continue);
        DescriptorRouter router = DescriptorRouter.ForStages(sessions, world, sink, null, [probe]);

        ConnectionChannel channel = new();
        DescriptorData session = new(sessions.NextId(), channel, new OutboundBuffer(), "test");
        sessions.Add(session);

        router.Dispatch(channel, "look");
        Assert.False(probe.SawContext);

        session.TrySetState(ConnectionState.Playing);
        router.Dispatch(channel, "look");
        Assert.False(probe.SawContext);

        Character character = CommandFixtures.CreatePlayer(world, "tester", world.GetRoom(3001)!);
        session.Character = character;
        router.Dispatch(channel, "look");
        Assert.True(probe.SawContext);
    }

    [Fact]
    public void Router_BuildsTheRouteContextWithTheServicesItWasGiven()
    {
        SessionRegistry sessions = new();
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        RecordingSink sink = new();
        RecordingStage probe = new(RouterStep.Continue);
        FakeServerControl control = new();
        CommandServices services = new(ServerControl: control);
        DescriptorRouter router = DescriptorRouter.ForStages(
            sessions, world, sink, areas: null, stages: [probe], services: services);

        ConnectionChannel channel = new();
        DescriptorData session = new(sessions.NextId(), channel, new OutboundBuffer(), "test");
        sessions.Add(session);
        session.TrySetState(ConnectionState.Playing);
        session.Character = CommandFixtures.CreatePlayer(world, "tester", world.GetRoom(3001)!);

        router.Dispatch(channel, "look");

        Assert.True(probe.SawContext);
        Assert.Equal(services, probe.Services);
        Assert.Same(control, probe.Context.ServerControl);
    }

    [Fact]
    public void Router_StopsAtTheFirstConsumerAndMarksTheLineSeen()
    {
        SessionRegistry sessions = new();
        MudWorld world = new();
        RecordingSink sink = new();
        RecordingStage first = new(RouterStep.Continue);
        RecordingStage consumer = new(RouterStep.Consumed);
        RecordingStage last = new(RouterStep.Continue);
        DescriptorRouter router = DescriptorRouter.ForStages(
            sessions, world, sink, null, [first, consumer, last]);

        ConnectionChannel channel = new();
        DescriptorData session = new(sessions.NextId(), channel, new OutboundBuffer(), "test");
        sessions.Add(session);

        router.Dispatch(channel, "look");

        Assert.True(session.CommandSinceLastOutput);
        Assert.Equal(1, first.Steps);
        Assert.Equal(1, consumer.Steps);
        Assert.Equal(0, last.Steps);
    }

    [Fact]
    public void Router_IgnoresAnUnknownChannel()
    {
        SessionRegistry sessions = new();
        RecordingStage stage = new(RouterStep.Consumed);
        DescriptorRouter router = DescriptorRouter.ForStages(
            sessions, new MudWorld(), new RecordingSink(), null, [stage]);

        router.Dispatch(new ConnectionChannel(), "look");

        Assert.Equal(0, stage.Steps);
    }

    private static DescriptorData NewSession(ConnectionState state)
    {
        DescriptorData session = new(1, new ConnectionChannel(), new OutboundBuffer(), "test");
        session.TrySetState(state);
        return session;
    }

    private static CommandRoute NewRoute(DescriptorData session, string line, bool withCharacter = false)
    {
        if (!withCharacter)
        {
            return new CommandRoute(session, line.AsSpan(), default, hasContext: false);
        }

        return new CommandRoute(session, line.AsSpan(), NewContext(session), hasContext: true);
    }

    private static CommandContext NewContext(DescriptorData session)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character character = CommandFixtures.CreatePlayer(world, "tester", room);
        character.Security = 9;
        return new CommandContext(character, world, new RecordingSink(), editor: session.Olc);
    }

    private sealed class RecordingExecutor : ICommandExecutor
    {
        public List<(string Text, bool Literal)> Calls { get; } = [];

        public CommandContext? LastContext { get; private set; }

        public void Execute(DescriptorData session, ReadOnlySpan<char> command) =>
            Calls.Add((command.ToString(), false));

        public void ExecuteLiteral(DescriptorData session, ReadOnlySpan<char> command) =>
            Calls.Add((command.ToString(), true));

        public void Execute(in CommandContext context, ReadOnlySpan<char> command)
        {
            LastContext = context;
            Calls.Add((command.ToString(), false));
        }

        public void ExecuteLiteral(in CommandContext context, ReadOnlySpan<char> command)
        {
            LastContext = context;
            Calls.Add((command.ToString(), true));
        }
    }

    private sealed class RecordingPager : IPager
    {
        private readonly bool _result;

        public RecordingPager(bool result) => _result = result;

        public List<string> Lines { get; } = [];

        public bool Step(DescriptorData session, ReadOnlySpan<char> line)
        {
            Lines.Add(line.ToString());
            return _result;
        }
    }

    private sealed class RecordingPassword : IPasswordGate
    {
        private readonly bool _result;

        public RecordingPassword(bool result) => _result = result;

        public List<string> Lines { get; } = [];

        public bool Handle(DescriptorData session, ReadOnlySpan<char> line)
        {
            Lines.Add(line.ToString());
            return _result;
        }
    }

    private sealed class RecordingLogin : ILoginGate
    {
        public List<string> Lines { get; } = [];

        public void Handle(DescriptorData session, ReadOnlySpan<char> line) => Lines.Add(line.ToString());
    }

    private sealed class RecordingStage : ICommandRouterStage
    {
        private readonly RouterStep _result;

        public RecordingStage(RouterStep result) => _result = result;

        public int Steps { get; private set; }

        public bool SawContext { get; private set; }

        public CommandServices? Services { get; private set; }

        public CommandContext Context { get; private set; }

        public RouterStep Step(in CommandRoute route)
        {
            Steps++;
            SawContext = route.HasContext;
            Services = route.Context.Services;
            Context = route.Context;
            return _result;
        }
    }
}
