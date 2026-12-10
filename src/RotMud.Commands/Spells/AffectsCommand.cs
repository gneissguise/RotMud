// Ported from RoT 1.4 (rot14-src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;

namespace RotMud.Commands.Spells;

/// <summary>
/// The <c>do_affects</c> port from <c>act_info.c:1967</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A spell that applied two affects prints once and then indents, and below level twenty the
/// repeats are hidden entirely. The location and remaining time are only shown from level
/// twenty up, which is the source's gate on the developer view.
/// </para>
/// <para>
/// The list is written whole rather than paged, which is the port's standing choice for its long
/// reports: the browser terminal carries scrollback, and <c>help</c> and the OLC record dumps are
/// the only callers of <see cref="ICommandSink.Page"/>.
/// </para>
/// </remarks>
public static class AffectsCommand
{
    /// <summary>The level at which details and repeats become visible.</summary>
    public const int DetailLevel = 20;

    /// <summary>Runs <c>affects</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.Affects.Count == 0)
        {
            SendToCharacter.WriteLine(context, "You are not affected by any spells.");
            return;
        }

        SendToCharacter.WriteLine(context, "You are affected by the following spells:");

        Span<char> buffer = stackalloc char[160];
        int previousType = -1;

        foreach (Affect affect in actor.Affects)
        {
            if (affect.Type == previousType)
            {
                if (actor.Level < DetailLevel)
                {
                    continue;
                }

                SendToCharacter.WriteLine(context, "                      ");
            }
            else
            {
                PhraseBuilder phrase = new(buffer);
                phrase.Append("Spell: ");
                phrase.Append(SkillTable.NameOf(affect.Type));
                SendToCharacter.Write(context, phrase.Text);
            }

            if (actor.Level >= DetailLevel)
            {
                PhraseBuilder phrase = new(buffer);
                phrase.Append(": modifies ");
                phrase.Append(ApplyLocations.NameOf(affect.Location));
                phrase.Append(" by ");
                phrase.Append(affect.Modifier);
                phrase.Append(' ');

                if (affect.Duration == -1)
                {
                    phrase.Append("permanently");
                }
                else
                {
                    phrase.Append("for ");
                    phrase.Append(affect.Duration);
                    phrase.Append(" hours");
                }

                SendToCharacter.Write(context, phrase.Text);
            }

            SendToCharacter.WriteBreak(context);
            previousType = affect.Type;
        }
    }
}
