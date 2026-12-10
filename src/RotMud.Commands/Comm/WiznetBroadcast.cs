// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Buffers;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The <c>wiznet</c> broadcast from <c>act_wiz.c:184</c>: one line to every staff
/// member who has asked for that class of news.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source walks the descriptor list; the port walks the world's characters, which is
/// the same set once a descriptor is past login, because a character only joins the world
/// when it finishes login. The eligibility test is the source's: a playing player who is a
/// hero or has a class at or above half the class count, who has <c>WIZ_ON</c>, whose vector
/// holds the requested bit and not the skip bit, and whose trust reaches the floor.
/// </para>
/// <para>
/// The line is a <c>$</c> format expanded per reader, with the source character in the
/// <c>$N</c> slot rather than <c>$n</c>. That is not a port choice: <c>wiznet</c> calls
/// <c>act_new</c> with the recipient as the actor and the speaker as the second party, so
/// every wiznet string in the source names the speaker as <c>$N</c>.
/// </para>
/// </remarks>
public static class WiznetBroadcast
{
    /// <summary>Prefix written in front of the line for a reader who asked for it.</summary>
    public const string Prefix = "{Y-->{x ";

    /// <summary>Colour token the source wraps every wiznet line in.</summary>
    private const string ColourOn = "{V";

    /// <summary>Reset token matching <see cref="ColourOn"/>.</summary>
    private const string ColourOff = "{x";

    /// <summary>Sends one line to the staff who asked for it.</summary>
    /// <param name="context">Command context, supplying the world and the sink.</param>
    /// <param name="format">
    /// Format with ROT brace colour tokens and <c>$</c> substitutions. <c>$N</c> is the
    /// speaker and <c>$p</c> an object they used.
    /// </param>
    /// <param name="source">
    /// Character the line is about, or <see langword="null"/> when nobody is speaking, which is
    /// how the tick announces itself.
    /// </param>
    /// <param name="flag">Bit a reader must hold, or <see cref="WiznetFlags.None"/> for any.</param>
    /// <param name="skip">Bit that keeps a reader out, or <see cref="WiznetFlags.None"/>.</param>
    /// <param name="minimumTrust">Lowest trust that receives the line.</param>
    /// <param name="item">Object for <c>$p</c>, when the line names one.</param>
    public static void Send(
        in CommandContext context,
        ReadOnlySpan<char> format,
        Character? source,
        WiznetFlags flag,
        WiznetFlags skip,
        int minimumTrust,
        GameObject? item = null) =>
        Send(context.World, context.Sink, format, source, flag, skip, minimumTrust, item);

    /// <summary>
    /// Sends one line to the staff who asked for it, without a command context behind it.
    /// </summary>
    /// <param name="world">World whose characters are the candidate readers.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="format">Format with ROT brace colour tokens and <c>$</c> substitutions.</param>
    /// <param name="source">Character the line is about, or <see langword="null"/>.</param>
    /// <param name="flag">Bit a reader must hold, or <see cref="WiznetFlags.None"/> for any.</param>
    /// <param name="skip">Bit that keeps a reader out, or <see cref="WiznetFlags.None"/>.</param>
    /// <param name="minimumTrust">Lowest trust that receives the line.</param>
    /// <param name="item">Object for <c>$p</c>, when the line names one.</param>
    /// <remarks>
    /// The pulse handlers have no character to build a context around, so this is the entry point
    /// the tick uses for <c>TICK!</c> and the reset pass uses in 2.83. A null source is the
    /// source's own <c>wiznet(..., NULL, NULL, ...)</c>: the <c>$N</c> slot expands to nothing and
    /// nobody is excluded from the line.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The world or the sink is null.</exception>
    public static void Send(
        MudWorld world,
        ICommandSink sink,
        ReadOnlySpan<char> format,
        Character? source,
        WiznetFlags flag,
        WiznetFlags skip,
        int minimumTrust,
        GameObject? item = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);

        char[] scratch = ArrayPool<char>.Shared.Rent(format.Length + ColourOn.Length + ColourOff.Length);

        try
        {
            ReadOnlySpan<char> coloured = Colour(scratch, format);

            foreach (Character reader in world.Characters)
            {
                if (!Wants(reader, source, flag, skip, minimumTrust))
                {
                    continue;
                }

                CommandContext readerContext = new(reader, world, sink);

                if ((reader.Wiznet & WiznetFlags.Prefix) != 0)
                {
                    SendToCharacter.Write(readerContext, Prefix);
                }

                Act.Write(readerContext, coloured, ActTarget.ToChar, victim: source, item: item);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(scratch);
        }
    }

    /// <summary>Whether one reader should receive a line.</summary>
    /// <param name="reader">Candidate recipient.</param>
    /// <param name="source">Character the line is about, or null when nobody is.</param>
    /// <param name="flag">Bit a reader must hold, or none.</param>
    /// <param name="skip">Bit that keeps a reader out, or none.</param>
    /// <param name="minimumTrust">Lowest trust that receives the line.</param>
    /// <returns>Whether the reader qualifies.</returns>
    /// <remarks>
    /// Public so a staff command can ask the same question the broadcast asks, which keeps the
    /// two from drifting apart. A null source excludes nobody, which is the source's own
    /// <c>d-&gt;character != ch</c> test when <c>ch</c> is NULL.
    /// </remarks>
    public static bool Wants(
        Character reader,
        Character? source,
        WiznetFlags flag,
        WiznetFlags skip,
        int minimumTrust)
    {
        if (reader.IsNpc
            || ReferenceEquals(reader, source)
            || (reader.Level < Levels.Hero && reader.Class < Levels.TierClassMinimum))
        {
            return false;
        }

        WiznetFlags bits = reader.Wiznet;

        if ((bits & WiznetFlags.On) == 0)
        {
            return false;
        }

        if (flag != WiznetFlags.None && (bits & flag) == 0)
        {
            return false;
        }

        if (skip != WiznetFlags.None && (bits & skip) != 0)
        {
            return false;
        }

        return TrustResolver.Resolve(reader) >= minimumTrust;
    }

    /// <summary>
    /// Copies the format into the scratch buffer between the source's colour token and its
    /// reset, so the whole line is handed to <c>act</c> as one span.
    /// </summary>
    private static ReadOnlySpan<char> Colour(Span<char> scratch, ReadOnlySpan<char> format)
    {
        ColourOn.CopyTo(scratch);
        format.CopyTo(scratch[ColourOn.Length..]);
        int length = ColourOn.Length + format.Length;
        ColourOff.CopyTo(scratch[length..]);

        return scratch[..(length + ColourOff.Length)];
    }
}
