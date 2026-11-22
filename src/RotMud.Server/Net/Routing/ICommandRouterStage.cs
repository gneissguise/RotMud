using RotMud.Commands.Interp;

namespace RotMud.Server.Net.Routing;

/// <summary>What one stage decided about a line.</summary>
public enum RouterStep
{
    /// <summary>The line is not this stage's, so the next one runs.</summary>
    Continue,

    /// <summary>The stage took the line and the chain stops.</summary>
    Consumed,
}

/// <summary>
/// One stage of the command routing chain.
/// </summary>
/// <remarks>
/// The stages run in the source's <c>read_from_buffer</c> order: idle wake, pager, password
/// prompts, OLC capture and editors, the command table, then login. Each stage guards itself on
/// the route's state, so a login line falls through the play stages and a play line never reaches
/// the login stage.
/// </remarks>
public interface ICommandRouterStage
{
    /// <summary>Offers one line to the stage.</summary>
    /// <param name="route">Session, text, and the context when a character is in play.</param>
    /// <returns>Whether the stage took the line.</returns>
    RouterStep Step(in CommandRoute route);
}

/// <summary>
/// The inputs and captured state for one dispatched line.
/// </summary>
/// <remarks>
/// A <see langword="ref struct"/> so the command text stays a span and the route costs no
/// allocation on the pulse path. <see cref="Context"/> is only meaningful when
/// <see cref="HasContext"/> is true.
/// </remarks>
public readonly ref struct CommandRoute
{
    /// <summary>Captures one line for the chain.</summary>
    /// <param name="session">Session the line arrived on.</param>
    /// <param name="line">Canonical command text.</param>
    /// <param name="context">Command context, or default when no character is in play.</param>
    /// <param name="hasContext">Whether <paramref name="context"/> was built.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public CommandRoute(
        DescriptorData session,
        ReadOnlySpan<char> line,
        CommandContext context,
        bool hasContext)
    {
        ArgumentNullException.ThrowIfNull(session);

        Session = session;
        Line = line;
        Context = context;
        HasContext = hasContext;
    }

    /// <summary>Session the line arrived on.</summary>
    public DescriptorData Session { get; }

    /// <summary>Canonical command text, without its terminator.</summary>
    public ReadOnlySpan<char> Line { get; }

    /// <summary>Command context when a character is in play.</summary>
    public CommandContext Context { get; }

    /// <summary>Whether <see cref="Context"/> was built.</summary>
    public bool HasContext { get; }

    /// <summary>Whether the session has reached the playing state.</summary>
    public bool IsPlaying => Session.State == ConnectionState.Playing;

    /// <summary>Whether a character is attached and the session is playing.</summary>
    public bool IsPlayingWithCharacter => IsPlaying && HasContext;
}
