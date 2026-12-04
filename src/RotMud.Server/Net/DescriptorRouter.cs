using System.Diagnostics;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Server.Diagnostics;
using RotMud.Server.Net.Routing;

namespace RotMud.Server.Net;

/// <summary>
/// Routes one dispatched command through the ordered stage chain.
/// </summary>
/// <remarks>
/// <para>
/// This is the delegate passed to <see cref="Loop.GameLoop"/> as its dispatcher. It runs on
/// the pulse thread, so it may touch characters and staging buffers.
/// </para>
/// <para>
/// The stages run in the order <c>read_from_buffer</c> applies them: the idle wake-up, a waiting
/// page, the masked password prompts, the OLC string capture and editors, the command table, and
/// finally the login state machine. Each stage guards itself on the session state, so a play line
/// never reaches the login stage and a login line falls through the play stages.
/// </para>
/// <para>
/// An OLC line sits between the pager and the command table, which is the source's own order: a
/// description being typed never reaches a game command and a line an editor takes never reaches
/// the command table. A line an editor does not recognise goes to the interpreter without alias
/// substitution, because the C only calls <c>substitute_alias</c> on a line that no editor saw.
/// </para>
/// </remarks>
public sealed class DescriptorRouter
{
    private readonly SessionRegistry _sessions;
    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly CommandServices _services;
    private readonly RotMudTelemetry? _telemetry;
    private readonly ICommandRouterStage[] _stages;

    /// <summary>Creates the router with the standard stage order.</summary>
    /// <param name="sessions">Session lookup keyed by connection.</param>
    /// <param name="login">Login state machine.</param>
    /// <param name="pager">Listing pager.</param>
    /// <param name="passwords">Masked credential exchange.</param>
    /// <param name="executor">Command executor used once a character is in play.</param>
    /// <param name="world">World the idle wake-up moves characters in.</param>
    /// <param name="sink">Output path used for the wake-up line.</param>
    /// <param name="areas">
    /// Area writer, or null to use the writer the executor already carries. The parameter remains
    /// for callers that supplied it before the services value existed.
    /// </param>
    /// <param name="telemetry">Meter and activity source, or null when the router is not instrumented.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public DescriptorRouter(
        SessionRegistry sessions,
        ILoginGate login,
        IPager pager,
        IPasswordGate passwords,
        ICommandExecutor executor,
        MudWorld world,
        ICommandSink sink,
        IAreaSaver? areas = null,
        RotMudTelemetry? telemetry = null)
        : this(
            sessions,
            world,
            sink,
            WithAreas(executor.Services, areas),
            StandardStages(login, pager, passwords, executor),
            telemetry)
    {
    }

    /// <summary>Creates a router over an explicit stage order, which a test uses.</summary>
    /// <param name="sessions">Session lookup keyed by connection.</param>
    /// <param name="world">World the idle wake-up moves characters in.</param>
    /// <param name="sink">Command output.</param>
    /// <param name="areas">
    /// Area writer, or null to keep the one in <paramref name="services"/>.
    /// </param>
    /// <param name="stages">Stages in the order they run.</param>
    /// <param name="telemetry">Meter and activity source, or null when the router is not instrumented.</param>
    /// <param name="services">
    /// Host capabilities for the route context. Default is <see cref="CommandServices.None"/>.
    /// </param>
    /// <returns>The router.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static DescriptorRouter ForStages(
        SessionRegistry sessions,
        MudWorld world,
        ICommandSink sink,
        IAreaSaver? areas,
        IEnumerable<ICommandRouterStage> stages,
        RotMudTelemetry? telemetry = null,
        CommandServices? services = null) =>
        new(sessions, world, sink, WithAreas(services ?? CommandServices.None, areas), stages, telemetry);

    private DescriptorRouter(
        SessionRegistry sessions,
        MudWorld world,
        ICommandSink sink,
        CommandServices services,
        IEnumerable<ICommandRouterStage> stages,
        RotMudTelemetry? telemetry)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(stages);

        _sessions = sessions;
        _world = world;
        _sink = sink;
        _services = services;
        _telemetry = telemetry;
        _stages = [.. stages];
    }

    private static CommandServices WithAreas(CommandServices services, IAreaSaver? areas) =>
        areas is null || ReferenceEquals(services.Areas, areas)
            ? services
            : services with { Areas = areas };

    /// <summary>Stages in the order the chain runs them.</summary>
    public IReadOnlyList<ICommandRouterStage> Stages => _stages;

    /// <summary>Dispatches one command line.</summary>
    /// <param name="channel">Connection the line arrived on.</param>
    /// <param name="command">Canonical command text.</param>
    public void Dispatch(ConnectionChannel channel, string command)
    {
        if (_telemetry is null)
        {
            DispatchCore(channel, command);
            return;
        }

        long started = Stopwatch.GetTimestamp();
        Activity? activity = _telemetry.StartCommand();
        bool failed = false;

        try
        {
            DispatchCore(channel, command);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            _telemetry.RecordCommand(started, failed, activity);
        }
    }

    private void DispatchCore(ConnectionChannel channel, string command)
    {
        ArgumentNullException.ThrowIfNull(channel);

        if (!_sessions.TryGet(channel, out DescriptorData session))
        {
            return;
        }

        session.CommandSinceLastOutput = true;

        CommandContext context = default;
        bool hasContext = false;

        if (session.State == ConnectionState.Playing && session.Character is Character character)
        {
            context = new CommandContext(character, _world, _sink, random: null, services: _services, editor: session.Olc);
            hasContext = true;
        }

        CommandRoute route = new(session, command.AsSpan(), context, hasContext);

        foreach (ICommandRouterStage stage in _stages)
        {
            if (stage.Step(in route) == RouterStep.Consumed)
            {
                return;
            }
        }
    }

    private static ICommandRouterStage[] StandardStages(
        ILoginGate login,
        IPager pager,
        IPasswordGate passwords,
        ICommandExecutor executor) =>
    [
        new IdleWakeStage(),
        new PagerStage(pager),
        new PasswordStage(passwords),
        new OlcStage(executor),
        new PlayStage(executor),
        new LoginStage(login),
    ];
}
