using System.Buffers;
using RotMud.Commands.Comm;
using RotMud.Commands.Lookup;
using RotMud.Commands.Socials;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Interp;

/// <summary>
/// The <c>interpret</c> port from <c>interp.c:463</c>.
/// </summary>
/// <remarks>
/// <para>
/// Order of operations: prefix and alias substitution, tilde smash, trim, empty-line return,
/// clear <c>AFF_HIDE</c>, reject a frozen player, extract the command word, scan the
/// ordered table with the trust and tier gates, refuse on position, then invoke
/// the handler with the untouched remainder.
/// </para>
/// <para>
/// A known row whose handler has not been ported yet answers
/// <c>That command is not available yet.</c> instead of <c>Huh?</c>. That is a
/// deliberate deviation, recorded in <c>ROADMAP.md</c>: the C engine has no such
/// case because every row carries a function pointer.
/// </para>
/// <para>
/// A word that misses the command table is offered to the social table, exactly
/// as the C interpreter does, so <c>smile</c> works without a <c>cmd_table</c>
/// row. Only a word that matches neither answers <c>Huh?</c>.
/// </para>
/// <para>
/// The log and snoop block runs after the table scan and before the handler, as the source
/// does, so a snooper reads the line as typed even when the row turns out to be missing.
/// See <see cref="Comm.StaffLog"/>.
/// </para>
/// </remarks>
public sealed class Interpreter
{
    /// <summary>Runs one input line on the pulse thread.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="line">Canonical command line without its terminator.</param>
    /// <remarks>
    /// The prefix and alias rewrite happens first, as the source's input loop does before it
    /// calls <c>interpret</c>, so the rest of this method only ever sees the line the player
    /// meant. The tilde smash runs on the rewritten text, because an alias substitution can
    /// introduce one.
    /// </remarks>
    public void Execute(in CommandContext context, ReadOnlySpan<char> line)
    {
        char[] scratch = ArrayPool<char>.Shared.Rent(InputSubstitution.ScratchLength);

        try
        {
            ReadOnlySpan<char> expanded = InputSubstitution.Apply(
                context.Character,
                line,
                scratch,
                out SubstitutionWarning warning);

            if (warning == SubstitutionWarning.PrefixTooLong)
            {
                SendToCharacter.WriteLine(context, InputSubstitution.PrefixTooLongLine);
            }
            else if (warning == SubstitutionWarning.AliasTooLong)
            {
                SendToCharacter.WriteLine(context, InputSubstitution.AliasTooLongLine);
            }

            ExecuteExpanded(context, expanded);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(scratch);
        }
    }

    /// <summary>
    /// Runs one line the way a second <c>interpret</c> call does, with no prefix or alias
    /// rewrite.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="line">Canonical command line without its terminator.</param>
    /// <remarks>
    /// An editor body in the source ends in <c>interpret(ch, arg)</c>, and
    /// <c>substitute_alias</c> is never called on a line that reached an editor, so an alias
    /// does not expand inside one. This is that path.
    /// </remarks>
    public void ExecuteLiteral(in CommandContext context, ReadOnlySpan<char> line) =>
        ExecuteExpanded(context, line);

    private void ExecuteExpanded(in CommandContext context, ReadOnlySpan<char> line)
    {
        if (line.IndexOf('~') < 0)
        {
            ExecuteCore(context, line);
            return;
        }

        char[] buffer = ArrayPool<char>.Shared.Rent(line.Length);

        try
        {
            line.CopyTo(buffer);

            for (int index = 0; index < line.Length; index++)
            {
                if (buffer[index] == '~')
                {
                    buffer[index] = '-';
                }
            }

            ExecuteCore(context, buffer.AsSpan(0, line.Length));
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    private static void ExecuteCore(in CommandContext context, ReadOnlySpan<char> line)
    {
        Character character = context.Character;
        ReadOnlySpan<char> text = line.TrimStart();

        if (text.IsEmpty)
        {
            return;
        }

        character.AffectedBy &= ~AffectedBy.Hide;

        if (!character.IsNpc && ((ulong)character.Act & (ulong)PlayerFlags.Freeze) != 0)
        {
            SendToCharacter.WriteLine(context, "You're totally frozen!");
            return;
        }

        ReadOnlySpan<char> word;
        ReadOnlySpan<char> argument;

        if (IsAsciiAlphanumeric(text[0]))
        {
            int length = 0;
            while (length < text.Length && !char.IsWhiteSpace(text[length]))
            {
                length++;
            }

            word = text[..length];
            argument = text[length..].TrimStart();
        }
        else
        {
            word = text[..1];
            argument = text[1..].TrimStart();
        }

        int trust = TrustResolver.Resolve(character);

        if (!CommandTable.TryResolve(word, trust, character.Class, character.Level, out CommandDef entry))
        {
            // The scan left the C table on its terminating row, which is LOG_NORMAL, so a
            // line that missed the table is logged and snooped like any other.
            StaffLog.Run(context, line, CommandLog.Normal);

            if (SocialCheck.Check(context, word, argument))
            {
                return;
            }

            SendToCharacter.WriteLine(context, "Huh?");
            return;
        }

        StaffLog.Run(context, line, entry.Log);

        if (character.Position < entry.Position)
        {
            WritePositionRefusal(context, character.Position);
            return;
        }

        CommandHandler? handler = entry.Handler;

        if (handler is null)
        {
            SendToCharacter.WriteLine(context, "That command is not available yet.");
            return;
        }

        handler(in context, argument);
    }

    private static void WritePositionRefusal(in CommandContext context, int position)
    {
        string? message = position switch
        {
            Positions.Dead => "Lie still; you are DEAD.",
            Positions.Mortal or Positions.Incap => "You are hurt far too bad for that.",
            Positions.Stunned => "You are too stunned to do that.",
            Positions.Sleeping => "In your dreams, or what?",
            Positions.Resting => "Nah... You feel too relaxed...",
            Positions.Sitting => "Better stand up first.",
            Positions.Fighting => "No way!  You are still fighting!",
            _ => null,
        };

        if (message is not null)
        {
            SendToCharacter.WriteLine(context, message);
        }
    }

    /// <summary><c>isalpha</c> plus <c>isdigit</c>, restricted to ASCII as the C locale is.</summary>
    private static bool IsAsciiAlphanumeric(char value) =>
        (uint)((value | 0x20) - 'a') <= 'z' - 'a' || (uint)(value - '0') <= 9;
}
