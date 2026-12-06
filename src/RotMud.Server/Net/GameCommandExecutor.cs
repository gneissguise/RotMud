using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Server.Net;

/// <summary>
/// Runs player commands through the real interpreter.
/// </summary>
/// <remarks>
/// The interpreter itself knows nothing about connections. This adapter supplies
/// the acting character, the world, the sink, and the host services the verb
/// handlers may reach, and does nothing when a session has no character yet.
/// </remarks>
public sealed class GameCommandExecutor : ICommandExecutor
{
    private readonly MudWorld _world;
    private readonly Interpreter _interpreter;
    private readonly ICommandSink _sink;

    /// <summary>Creates the executor.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="interpreter">Command interpreter.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="connections">Live connection view, or null when there is no transport.</param>
    /// <param name="serverControl">Host control surface, or null when there is no process.</param>
    /// <param name="bans">Ban list, or null when there is no store.</param>
    /// <param name="archive">Stored character records, or null when there is no store.</param>
    /// <param name="areas">
    /// Area writer, or null when no area directory was configured. Without it <c>asave</c>
    /// answers that the files are not available.
    /// </param>
    /// <param name="scripts">
    /// The scripting session behind <c>eval</c>, or null when there is no scripting host.
    /// </param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public GameCommandExecutor(
        MudWorld world,
        Interpreter interpreter,
        ICommandSink sink,
        IConnectionDirectory? connections = null,
        IServerControl? serverControl = null,
        IBanControl? bans = null,
        ICharacterArchive? archive = null,
        IAreaSaver? areas = null,
        IScriptEvaluator? scripts = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(interpreter);
        ArgumentNullException.ThrowIfNull(sink);

        _world = world;
        _interpreter = interpreter;
        _sink = sink;
        Services = new CommandServices(connections, serverControl, bans, archive, areas, scripts);
    }

    /// <inheritdoc />
    public CommandServices Services { get; }

    /// <inheritdoc />
    public void Execute(DescriptorData session, ReadOnlySpan<char> command) =>
        Run(session, command, substitute: true);

    /// <inheritdoc />
    public void ExecuteLiteral(DescriptorData session, ReadOnlySpan<char> command) =>
        Run(session, command, substitute: false);

    /// <inheritdoc />
    public void Execute(in CommandContext context, ReadOnlySpan<char> command) =>
        _interpreter.Execute(context, command);

    /// <inheritdoc />
    public void ExecuteLiteral(in CommandContext context, ReadOnlySpan<char> command) =>
        _interpreter.ExecuteLiteral(context, command);

    private void Run(DescriptorData session, ReadOnlySpan<char> command, bool substitute)
    {
        ArgumentNullException.ThrowIfNull(session);

        Character? character = session.Character;

        if (character is null)
        {
            return;
        }

        CommandContext context = new(
            character,
            _world,
            _sink,
            random: null,
            services: Services,
            editor: session.Olc);

        if (substitute)
        {
            _interpreter.Execute(context, command);
        }
        else
        {
            _interpreter.ExecuteLiteral(context, command);
        }
    }
}
