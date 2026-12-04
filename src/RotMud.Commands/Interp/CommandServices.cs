namespace RotMud.Commands.Interp;

/// <summary>
/// The optional host capabilities a command may reach, gathered into one value.
/// </summary>
/// <remarks>
/// <para>
/// The character, world, sink, generator, and editor change with every dispatch, so
/// <see cref="CommandContext"/> keeps those separately. Everything here belongs to the process
/// and is built once when the host starts. <see cref="None"/> is the REPL and unit-test value:
/// every slot is null and the verbs that need one answer that it is unavailable.
/// </para>
/// <para>
/// Keeping the capabilities together means a context copy moves one reference instead of six,
/// and a host that adds a seventh capability has one place to bind it. This is a reference type
/// so the context stays small: the six references live in the one services object.
/// </para>
/// </remarks>
public sealed record CommandServices(
    IConnectionDirectory? Connections = null,
    IServerControl? ServerControl = null,
    IBanControl? Bans = null,
    ICharacterArchive? Archive = null,
    IAreaSaver? Areas = null,
    IScriptEvaluator? Scripts = null)
{
    /// <summary>The all-null value used by a context with no host behind it.</summary>
    public static readonly CommandServices None = new();
}
