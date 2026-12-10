// Ported from RoT 1.4 (rot14-src/src/interp.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The log and snoop block of <c>interpret</c> (<c>interp.c:546-566</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Three rules, in the source's order. A <c>LOG_NEVER</c> row blanks the line before either
/// consumer sees it, so a password typed at a command prompt reaches neither the log nor a
/// snooper. A line is then logged when the character carries <c>PLR_LOG</c>, when the global
/// log-all switch is on, or when the row is <c>LOG_ALWAYS</c> and the speaker is not the
/// implementor. Finally the line goes to the snooper, if there is one, as typed.
/// </para>
/// <para>
/// The secret announcement reuses the <c>wiznet</c> line the source builds, which means the
/// line is run through the <c>act</c> expansion a second time. A typed <c>$</c> therefore
/// expands in the announcement, exactly as it does in the C server; that is kept rather than
/// fixed, because the visible output is the ground truth.
/// </para>
/// </remarks>
public static class StaffLog
{
    /// <summary>Runs the log and snoop block for one accepted line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="line">The line as typed, after substitution.</param>
    /// <param name="policy">Logging policy of the row that matched, or <c>Never</c> when none did.</param>
    public static void Run(in CommandContext context, ReadOnlySpan<char> line, CommandLog policy)
    {
        Character actor = context.Character;

        if (policy == CommandLog.Never)
        {
            context.Sink.SnoopLine(actor, default);
            return;
        }

        bool flagged = !actor.IsNpc && ((ulong)actor.Act & (ulong)PlayerFlags.Log) != 0;

        if (flagged
            || context.World.LogAllCommands
            || (policy == CommandLog.Always && actor.Level != Levels.MaxLevel))
        {
            context.Sink.LogCommand(actor, line);

            WiznetBroadcast.Send(
                context,
                $"Log {actor.Name}: {line.ToString()}",
                actor,
                WiznetFlags.Secure,
                WiznetFlags.None,
                Interp.TrustResolver.Resolve(actor));
        }

        context.Sink.SnoopLine(actor, line);
    }
}
