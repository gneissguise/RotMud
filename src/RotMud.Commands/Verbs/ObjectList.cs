using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The object list printer that <c>inventory</c>, <c>look in</c>, <c>peek</c>, and the
/// equipment sheet share: <c>format_obj_to_char</c> (<c>act_info.c:129</c>) and
/// <c>show_list_to_char</c> (<c>act_info.c:184</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <see cref="Format"/> builds the decorations the source puts in front of a description.
/// The compact form is a bracket of single letters on a template's dots, and the long form
/// spells them out as bracketed words. Evil, blessed, and magical objects only answer to a
/// viewer carrying the matching detection, exactly as the source gates them.
/// </para>
/// <para>
/// <see cref="Write"/> drops worn and invisible objects, merges identical lines into one
/// with a two-column count, and says <c>Nothing.</c> when the list comes out empty. Merging
/// only happens for a mobile viewer or a player who set <c>combine</c>, and the merged count
/// replaces the five spaces an unmerged line carries so the descriptions still line up.
/// </para>
/// </remarks>
internal static class ObjectList
{
    /// <summary>The compact template, with a dot on every marker a flag can fill.</summary>
    private const string BracketTemplate = "{x[{y.{R.{B.{M.{Y.{W.{G.{x]";

    /// <summary>
    /// One object's decorations and description, the <c>format_obj_to_char</c> port.
    /// </summary>
    /// <param name="viewer">Character reading the line.</param>
    /// <param name="item">Object being described.</param>
    /// <param name="shortForm">True for the short description, false for the long one.</param>
    /// <returns>The formatted line, which is empty when the object has no description.</returns>
    internal static string Format(Character viewer, GameObject item, bool shortForm)
    {
        // An object without a long description is invisible to this printer whatever the
        // caller asked for, which is the source's two-clause guard.
        if ((shortForm && item.ShortDescription.Length == 0) || item.Description.Length == 0)
        {
            return "";
        }

        string text = (viewer.Comm & CommFlags.Long) != 0
            ? LongForm(viewer, item)
            : BracketForm(viewer, item);

        if (text.Length > 0)
        {
            text += " ";
        }

        text += shortForm ? item.ShortDescription : item.Description;

        // Unreachable, because the guard above rejects exactly the objects this covers, but
        // kept so the source's last resort survives a future change to that guard.
        return text.Length > 0 ? text : "This object has no description. Please inform the IMP.";
    }

    /// <summary>Writes one line per visible object in a list.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="list">Head of the list to print.</param>
    /// <param name="shortForm">True for short descriptions, false for long ones.</param>
    /// <param name="showNothing">True to print <c>Nothing.</c> when the list comes out empty.</param>
    internal static void Write(
        in CommandContext context,
        GameObject? list,
        bool shortForm = true,
        bool showNothing = true)
    {
        Character viewer = context.Character;
        bool combine = viewer.IsNpc || (viewer.Comm & CommFlags.Combine) != 0;
        int shown = 0;

        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            if (item.WearLoc != WearSlots.None || !Visibility.CanSeeObject(viewer, item))
            {
                continue;
            }

            string text = Format(viewer, item, shortForm);

            if (text.Length == 0)
            {
                continue;
            }

            if (combine)
            {
                // Identical lines merge into the first of the run, so a repeat is skipped
                // rather than counted twice.
                if (AppearsEarlier(list, item, viewer, shortForm, text))
                {
                    continue;
                }

                int count = 1 + CountLaterMatches(item, viewer, shortForm, text);
                SendToCharacter.Write(context, CountColumn(count));
            }

            SendToCharacter.WriteLine(context, text);
            shown++;
        }

        if (showNothing && shown == 0)
        {
            if (combine)
            {
                SendToCharacter.Write(context, "     ");
            }

            SendToCharacter.WriteLine(context, "Nothing.");
        }
    }

    private static string BracketForm(Character viewer, GameObject item)
    {
        ulong extra = (ulong)item.ExtraFlags;
        ulong viewerAffected = (ulong)viewer.AffectedBy;

        char[] bracket = BracketTemplate.ToCharArray();
        bool marked = false;

        marked |= Set(bracket, 5, (extra & (ulong)ExtraFlags.Invis) != 0, 'V');
        marked |= Set(
            bracket,
            8,
            (extra & (ulong)ExtraFlags.Evil) != 0
                && (viewerAffected & (ulong)AffectedBy.DetectEvil) != 0,
            'E');
        marked |= Set(
            bracket,
            11,
            (extra & (ulong)ExtraFlags.Bless) != 0
                && (viewerAffected & (ulong)AffectedBy.DetectGood) != 0,
            'B');
        marked |= Set(
            bracket,
            14,
            (extra & (ulong)ExtraFlags.Magic) != 0
                && (viewerAffected & (ulong)AffectedBy.DetectMagic) != 0,
            'M');
        marked |= Set(bracket, 17, (extra & (ulong)ExtraFlags.Glow) != 0, 'G');
        marked |= Set(bracket, 20, (extra & (ulong)ExtraFlags.Hum) != 0, 'H');
        marked |= Set(bracket, 23, (extra & (ulong)ExtraFlags.Quest) != 0, 'Q');

        return marked ? new string(bracket) : "";
    }

    private static string LongForm(Character viewer, GameObject item)
    {
        ulong extra = (ulong)item.ExtraFlags;
        ulong viewerAffected = (ulong)viewer.AffectedBy;
        string text = "";

        if ((extra & (ulong)ExtraFlags.Invis) != 0)
        {
            text += "({yInvis{x)";
        }

        if ((extra & (ulong)ExtraFlags.Dark) != 0)
        {
            text += "({DHidden{x)";
        }

        if ((extra & (ulong)ExtraFlags.Evil) != 0
            && (viewerAffected & (ulong)AffectedBy.DetectEvil) != 0)
        {
            text += "({RRed Aura{x)";
        }

        if ((extra & (ulong)ExtraFlags.Bless) != 0
            && (viewerAffected & (ulong)AffectedBy.DetectGood) != 0)
        {
            text += "({BBlue Aura{x)";
        }

        if ((extra & (ulong)ExtraFlags.Magic) != 0
            && (viewerAffected & (ulong)AffectedBy.DetectMagic) != 0)
        {
            text += "({yMagical{x)";
        }

        if ((extra & (ulong)ExtraFlags.Glow) != 0)
        {
            text += "({YGlowing{x)";
        }

        if ((extra & (ulong)ExtraFlags.Hum) != 0)
        {
            text += "({yHumming{x)";
        }

        if ((extra & (ulong)ExtraFlags.Quest) != 0)
        {
            text += "({GQuest{x)";
        }

        return text;
    }

    private static bool AppearsEarlier(
        GameObject? list,
        GameObject item,
        Character viewer,
        bool shortForm,
        string text)
    {
        for (GameObject? earlier = list;
            earlier is not null && !ReferenceEquals(earlier, item);
            earlier = earlier.NextContent)
        {
            if (earlier.WearLoc != WearSlots.None || !Visibility.CanSeeObject(viewer, earlier))
            {
                continue;
            }

            if (string.Equals(text, Format(viewer, earlier, shortForm), StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static int CountLaterMatches(
        GameObject item,
        Character viewer,
        bool shortForm,
        string text)
    {
        int count = 0;

        for (GameObject? later = item.NextContent; later is not null; later = later.NextContent)
        {
            if (later.WearLoc != WearSlots.None || !Visibility.CanSeeObject(viewer, later))
            {
                continue;
            }

            if (string.Equals(text, Format(viewer, later, shortForm), StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The <c>(%2d) </c> count column that replaces an unmerged line's indent.</summary>
    private static string CountColumn(int count)
    {
        if (count == 1)
        {
            return "     ";
        }

        string number = count.ToString(CultureInfo.InvariantCulture);
        return count < 10 ? "( " + number + ") " : "(" + number + ") ";
    }

    private static bool Set(char[] bracket, int index, bool condition, char letter)
    {
        if (condition)
        {
            bracket[index] = letter;
        }

        return condition;
    }
}
