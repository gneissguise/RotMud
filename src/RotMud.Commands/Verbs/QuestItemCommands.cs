// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The two object-flag toggles a builder needs: <c>mquest</c> (<c>act_wiz.c:5644</c>) sets
/// <c>ITEM_QUEST</c> and <c>mpoint</c> (<c>act_wiz.c:5673</c>) sets <c>ITEM_QUESTPOINT</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Both are the same three lines with a different bit, so they share one implementation: find the
/// carried object by keyword, flip the bit, and say which way it went. An object that already has
/// the bit loses it, which is how a builder undoes a mistake without restringing anything.
/// </para>
/// </remarks>
public static class QuestItemCommands
{
    /// <summary>Refusal when no keyword was given.</summary>
    public const string QuestItemWhatLine = "Make a quest item of what?";

    /// <summary>Refusal when no keyword was given to <c>mpoint</c>.</summary>
    public const string QuestPointWhatLine = "Make a questpoint item of what?";

    /// <summary>Refusal when the object is not carried.</summary>
    public const string NotCarriedLine = "You do not have that item.";

    /// <summary>Runs <c>mquest</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Keyword of a carried object.</param>
    public static void QuestItem(in CommandContext context, ReadOnlySpan<char> argument) =>
        Toggle(
            context,
            argument,
            ExtraFlags.Quest,
            QuestItemWhatLine,
            "$p is now a quest item.",
            "$p is no longer a quest item.");

    /// <summary>Runs <c>mpoint</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Keyword of a carried object.</param>
    public static void QuestPoint(in CommandContext context, ReadOnlySpan<char> argument) =>
        Toggle(
            context,
            argument,
            ExtraFlags.QuestPoint,
            QuestPointWhatLine,
            "$p is now a questpoint item.",
            "$p is no longer a questpoint item.");

    private static void Toggle(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        ExtraFlags flag,
        string whatLine,
        string setLine,
        string clearLine)
    {
        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, whatLine);
            return;
        }

        if (ObjectSearch.FindCarriedUnworn(context.Character, argument) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, NotCarriedLine);
            return;
        }

        bool set = (item.ExtraFlags & flag) != 0;

        item.ExtraFlags = set ? item.ExtraFlags & ~flag : item.ExtraFlags | flag;

        Act.Write(context, set ? clearLine : setLine, ActTarget.ToChar, item: item);
    }
}
