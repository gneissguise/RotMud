using RotMud.Core.Domain;

namespace RotMud.Scripting.Repl;

/// <summary>The ambient names a REPL submission can read without a <c>using</c> or a qualifier.</summary>
/// <remarks>
/// <para>
/// Roslyn binds these through the script's globals object, so every member is a property or a
/// method on one public type and nothing else is reachable by name. <see cref="World"/> and
/// <see cref="Self"/> are live references rather than copies: a submission that mutates either
/// changes the running world, which is the whole point of the surface and the reason the host is
/// gated.
/// </para>
/// <para>
/// <see cref="Self"/> is read from the host on every call rather than captured, so an owner that
/// attaches a character after the first submission (a login that finishes later, a <c>switch</c>
/// into a mobile) changes what the next submission sees.
/// </para>
/// </remarks>
public sealed class ScriptGlobals
{
    private readonly ScriptHost _host;

    internal ScriptGlobals(ScriptHost host) => _host = host;

    /// <summary>The four ambient names, in the order <c>:globals</c> prints them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["World", "Self", "Dump", "Announce"];

    /// <summary>The live world: areas, rooms, characters, objects, and the clock.</summary>
    public MudWorld World => _host.World;

    /// <summary>
    /// The operator's character, or null for a session nobody is attached to. A TCP session
    /// starts with null and stays null unless its owner attaches one.
    /// </summary>
    public Character? Self => _host.Self;

    /// <summary>Prints an object graph to the session's output, one line per member.</summary>
    /// <param name="value">The object to render. Null prints <c>null</c>.</param>
    public void Dump(object? value) => _host.WriteDump(value);

    /// <summary>Sends a line to the staff channel.</summary>
    /// <param name="message">The line. It is written verbatim.</param>
    /// <remarks>
    /// With no sink attached the line joins the session's own output instead, so a diagnostic that
    /// announced itself never disappears silently.
    /// </remarks>
    public void Announce(string message) => _host.WriteAnnouncement(message);

    /// <summary>Renders the ambient surface for <c>:globals</c>, one line per name.</summary>
    internal static IReadOnlyList<string> Describe() =>
    [
        "World     MudWorld                     the live world: areas, rooms, characters, objects",
        "Self      Character?                   the operator's character, when the session has one",
        "Dump      void Dump(object? value)     prints an object graph to this session",
        "Announce  void Announce(string line)   sends a line to the staff channel",
    ];

    /// <summary>Renders one value the way a submission's return value is printed.</summary>
    internal static string Render(object? value) =>
        string.Join(Environment.NewLine, ScriptDumper.Render(value));

    /// <summary>Renders one exception as the single line a failed submission reports.</summary>
    internal static string Describe(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        return failure.GetType().Name + ": " + failure.Message;
    }
}
