using RotMud.Core.Ansi;

namespace RotMud.IO.Ansi;

/// <summary>
/// The colour state of one recipient, resolved once per message.
/// </summary>
/// <remarks>
/// <para>
/// <c>colour</c> returns an empty string for non-player characters, so an NPC
/// recipient uses <see cref="Plain"/> and receives the source text with braces
/// intact. A player without <c>PLR_COLOUR</c> is also <see cref="Plain"/>.
/// </para>
/// <para>
/// <see cref="DefaultForeground"/> is the stored <c>ch-&gt;color</c> selection:
/// 0 or unset means plain reset, 1 to 16 select a colour that is applied after
/// every reset.
/// </para>
/// </remarks>
public readonly struct AnsiColorState
{
    /// <summary>Colour transform disabled. Brace tokens are stripped, matching the C no-colour path.</summary>
    public static AnsiColorState Plain => default;

    /// <summary>Colour enabled with the default palette and no default foreground.</summary>
    public static AnsiColorState Default => new(true, 0, null);

    /// <summary>Creates a state.</summary>
    /// <param name="enabled">Whether the transform runs.</param>
    /// <param name="defaultForeground">Stored <c>ch-&gt;color</c> selection, 0 to 16.</param>
    /// <param name="channels">Channel overrides, or null for the defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="defaultForeground"/> exceeds 16.</exception>
    public AnsiColorState(bool enabled, byte defaultForeground, AnsiChannelPalette? channels)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(defaultForeground, (byte)16);

        Enabled = enabled;
        DefaultForeground = defaultForeground;
        Channels = channels;
    }

    /// <summary>Whether the transform runs.</summary>
    public bool Enabled { get; }

    /// <summary>Stored <c>ch-&gt;color</c> selection, 0 to 16.</summary>
    public byte DefaultForeground { get; }

    /// <summary>Channel overrides, or null for the defaults.</summary>
    public AnsiChannelPalette? Channels { get; }
}
