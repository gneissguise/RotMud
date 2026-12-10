// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The info channel, <c>do_announce</c>: the line every player reads when somebody
/// arrives.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source registers no <c>announce</c> command row, so this function is only ever
/// reached from the arrival block of <c>nanny</c>. Its no-argument branch, which toggles
/// <c>COMM_NOANNOUNCE</c>, is therefore unreachable in the shipped server and is not
/// ported; only the broadcast half is.
/// </para>
/// <para>
/// Speaking clears <c>COMM_NOANNOUNCE</c> on the speaker, which is how a player who had
/// silenced the channel starts reading it again once they use it.
/// </para>
/// </remarks>
public static class Announce
{
    /// <summary>The line format, with <c>$n</c> for the speaker and <c>$t</c> for the text.</summary>
    public const string InfoFormat = "{D[{RINFO{D] {C$n {L$t{x";

    /// <summary>
    /// What the arrival path says. The source's literal is `has entered RoD.`, which names the
    /// upstream mud; the port uses the neutral `the realm` instead, as recorded in the 11.12
    /// bug entry and the 2026-11-08 architectural decision.
    /// </summary>
    public const string ArrivalText = "has entered the realm.";

    /// <summary>Announces that a character just entered the world.</summary>
    /// <param name="context">Context of the arriving character, which is the speaker.</param>
    public static void EnteredWorld(in CommandContext context) => Broadcast(context, ArrivalText);

    /// <summary>Sends one info line to the speaker and to every listener who allows it.</summary>
    /// <param name="context">Context of the speaker.</param>
    /// <param name="text">Text that fills the <c>$t</c> slot.</param>
    /// <remarks>
    /// The source filters listeners on <c>CON_PLAYING</c> and <c>COMM_NOANNOUNCE</c> only.
    /// Quiet mode and the forget list both apply to the public channels and deliberately
    /// do not apply here, so the port does not add them.
    /// </remarks>
    public static void Broadcast(in CommandContext context, ReadOnlySpan<char> text)
    {
        Character actor = context.Character;

        actor.Comm &= ~CommFlags.NoAnnounce;

        Act.Write(context, InfoFormat, ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || ReferenceEquals(other, actor)
                || (other.Comm & CommFlags.NoAnnounce) != 0)
            {
                continue;
            }

            Act.Write(context, InfoFormat, ActTarget.ToVictim, other, text: text);
        }
    }
}
