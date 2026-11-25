using RotMud.Commands.Olc;
using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// The ambient state a command handler runs with: the acting character, the
/// world, and the text sink.
/// </summary>
/// <remarks>
/// Passed by <see langword="in"/> so dispatch costs no copy. The struct is small
/// on purpose: anything else a handler needs is reachable from
/// <see cref="Character"/> or <see cref="World"/>.
/// </remarks>
public readonly struct CommandContext
{
    /// <summary>Creates a context for one command invocation.</summary>
    /// <param name="character">Character that issued the command.</param>
    /// <param name="world">Live world.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="random">
    /// Gameplay generator, or null to use the world's own, <see cref="MudWorld.Generator"/>.
    /// Combat needs it, and a test seeds the world or passes one so a swing is reproducible.
    /// </param>
    /// <param name="connections">
    /// Live connection view, or null when the caller has no transport. Only the staff
    /// commands that walk the descriptor list read it.
    /// </param>
    /// <param name="serverControl">
    /// Host control surface, or null when the caller has no process to lock or stop.
    /// Only the commands that flip <c>wizlock</c>, <c>newlock</c>, or half the server read it.
    /// </param>
    /// <param name="bans">
    /// Ban list, or null when the caller has no store behind it. Only the four access verbs
    /// read it.
    /// </param>
    /// <param name="archive">
    /// Stored character records, or null when the caller has no store behind it. Only
    /// <c>finger</c> reads it.
    /// </param>
    /// <param name="editor">
    /// The connection's OLC state, or null when the caller has no descriptor. Only the OLC
    /// rows read it, and a missing slot is the REPL and unit-test case.
    /// </param>
    /// <param name="areas">
    /// The area writer, or null when the caller has no area directory. Only <c>asave</c> reads
    /// it.
    /// </param>
    /// <param name="scripts">
    /// The C# session, or null when the caller has no scripting host behind it. Only <c>eval</c>
    /// reads it.
    /// </param>
    /// <exception cref="ArgumentNullException">The character, world, or sink is null.</exception>
    public CommandContext(
        Character character,
        MudWorld world,
        ICommandSink sink,
        Random? random = null,
        IConnectionDirectory? connections = null,
        IServerControl? serverControl = null,
        IBanControl? bans = null,
        ICharacterArchive? archive = null,
        OlcSession? editor = null,
        IAreaSaver? areas = null,
        IScriptEvaluator? scripts = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);

        Character = character;
        World = world;
        Sink = sink;
        Generator = random ?? world.Generator;
        Connections = connections;
        ServerControl = serverControl;
        Bans = bans;
        Archive = archive;
        Editor = editor;
        Areas = areas;
        Scripts = scripts;
    }

    /// <summary>Character that issued the command.</summary>
    public Character Character { get; }

    /// <summary>Live world.</summary>
    public MudWorld World { get; }

    /// <summary>Text sink, the <c>send_to_char</c> equivalent.</summary>
    public ICommandSink Sink { get; }

    /// <summary>
    /// Gameplay generator for the commands that roll, which is only combat so far. It is the one
    /// the caller passed, or the world's own, so two worlds in one process never share dice.
    /// Secrets never come from here: those go through
    /// <see cref="System.Security.Cryptography.RandomNumberGenerator"/>.
    /// </summary>
    public Random Generator { get; }

    /// <summary>
    /// Live connection view, or null when this context has no transport behind it.
    /// </summary>
    /// <remarks>
    /// Only the commands that answer questions about connections read this, and they
    /// refuse politely when it is null, which is what keeps a unit test from having
    /// to stand up a transport to run them.
    /// </remarks>
    public IConnectionDirectory? Connections { get; }

    /// <summary>
    /// Host control surface, or null when this context has no process behind it.
    /// </summary>
    /// <remarks>
    /// The two locks and the halt are host concerns, so <c>RotMud.Commands</c> may only
    /// reach them through this interface. A null value means the command answers that
    /// it cannot do that here rather than pretending the server was stopped.
    /// </remarks>
    public IServerControl? ServerControl { get; }

    /// <summary>
    /// Ban list, or null when this context has no store behind it.
    /// </summary>
    /// <remarks>
    /// The store owns a file, which the command layer may not touch, so the four access verbs
    /// reach it through this interface and report that the list is unavailable when it is null.
    /// </remarks>
    public IBanControl? Bans { get; }

    /// <summary>
    /// Stored character records, or null when this context has no store behind it.
    /// </summary>
    /// <remarks>
    /// Reading a stored record is disk work, so the verb that needs one reaches the store
    /// through this interface and receives its answer through the same seam. A null value means
    /// the command cannot answer rather than that the player never existed.
    /// </remarks>
    public ICharacterArchive? Archive { get; }

    /// <summary>
    /// The connection's OLC state, or null when this context has no descriptor.
    /// </summary>
    /// <remarks>
    /// The editors live on the connection rather than on the character, so a REPL session and a
    /// unit test have none, and every OLC row answers that it cannot open an editor instead of
    /// faulting. The type itself lives in the command layer, which is why this slot is a plain
    /// reference rather than an interface.
    /// </remarks>
    public OlcSession? Editor { get; }

    /// <summary>
    /// The area writer, or null when this context has no area directory behind it.
    /// </summary>
    /// <remarks>
    /// Writing an area file is disk work, so <c>asave</c> reaches the writer through this
    /// interface and prints the source's line only when the write reported no failure. A null
    /// value means the command cannot save rather than that the area was written.
    /// </remarks>
    public IAreaSaver? Areas { get; }

    /// <summary>
    /// The C# session, or null when this context has no scripting host behind it.
    /// </summary>
    /// <remarks>
    /// Roslyn lives in the scripting assembly, which this one may not reference, so the session
    /// arrives through this interface and <c>eval</c> reports that there is none rather than
    /// pretending the line ran. A null value is the unit-test and loopback case.
    /// </remarks>
    public IScriptEvaluator? Scripts { get; }

    /// <summary>
    /// The same world, sink, and generator, addressed to another character.
    /// </summary>
    /// <param name="character">Character the new context speaks for.</param>
    /// <returns>A context whose <see cref="Character"/> is <paramref name="character"/>.</returns>
    /// <remarks>
    /// A command that speaks for somebody else, a shopkeeper's refusal or a group line to one
    /// member, has to anchor its text on that character or <c>$n</c> expands to the wrong person.
    /// </remarks>
    public CommandContext For(Character character) =>
        new(
            character,
            World,
            Sink,
            Generator,
            Connections,
            ServerControl,
            Bans,
            Archive,
            Editor,
            Areas,
            Scripts);
}
