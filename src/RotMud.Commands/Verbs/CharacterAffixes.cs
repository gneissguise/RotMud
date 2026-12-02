// Ported from RoT 1.4 (rot14-src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The status affix block <c>show_char_to_char_0</c> builds before it names a character
/// (<c>act_info.c:299</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Two forms, chosen by the viewer's <c>COMM_LONG</c>. The compact form is a bracket of
/// single letters whose twelve slots sit on the dots of a template; a slot the victim does
/// not fill keeps its dot, and the whole bracket disappears when no slot is filled. The
/// long form spells each marker out as a bracketed word in the source's order.
/// </para>
/// <para>
/// The bracket runs invisible, hide, charm, pass door, faerie fire, the three elemental
/// shields, the evil and good auras, sanctuary, and the quest marker. The auras need the
/// viewer to carry the matching detection, so two players looking at the same victim see
/// different letters. <c>AFK</c> and <c>Wizi</c> follow the bracket in both forms and are
/// not part of it, which is why a bare <c>AFK</c> victim still reads.
/// </para>
/// </remarks>
internal static class CharacterAffixes
{
    /// <summary>The compact template, with a dot on every slot a flag can fill.</summary>
    private const string BracketTemplate = "{x[{y.{D.{c.{b.{w.{C.{r.{B.{R.{Y.{W.{G.{x]";

    /// <summary>
    /// The block a viewer sees in front of a victim's name, trailing space included.
    /// </summary>
    /// <param name="viewer">Character reading the line.</param>
    /// <param name="victim">Character the line describes.</param>
    /// <returns>The affixes, or an empty string when there are none.</returns>
    internal static string Status(Character viewer, Character victim)
    {
        string text = (viewer.Comm & CommFlags.Long) != 0
            ? LongForm(viewer, victim)
            : BracketForm(viewer, victim);

        if (!victim.IsNpc && ((ulong)victim.Act & (ulong)PlayerFlags.Twit) != 0)
        {
            text += "({rTWIT{x)";
        }

        return text.Length == 0 ? text : text + " ";
    }

    private static string BracketForm(Character viewer, Character victim)
    {
        ulong shielded = (ulong)victim.ShieldedBy;
        ulong affected = (ulong)victim.AffectedBy;
        ulong viewerAffected = (ulong)viewer.AffectedBy;

        char[] bracket = BracketTemplate.ToCharArray();
        bool marked = false;

        marked |= Set(bracket, 5, (shielded & (ulong)ShieldFlags.Invisible) != 0, 'V');
        marked |= Set(bracket, 8, (affected & (ulong)AffectedBy.Hide) != 0, 'H');
        marked |= Set(bracket, 11, (affected & (ulong)AffectedBy.Charm) != 0, 'C');
        marked |= Set(bracket, 14, (affected & (ulong)AffectedBy.PassDoor) != 0, 'T');
        marked |= Set(bracket, 17, (affected & (ulong)AffectedBy.FaerieFire) != 0, 'P');
        marked |= Set(bracket, 20, (shielded & (ulong)ShieldFlags.Ice) != 0, 'I');
        marked |= Set(bracket, 23, (shielded & (ulong)ShieldFlags.Fire) != 0, 'F');
        marked |= Set(bracket, 26, (shielded & (ulong)ShieldFlags.Shock) != 0, 'L');
        marked |= Set(
            bracket,
            29,
            victim.Alignment < 0 && (viewerAffected & (ulong)AffectedBy.DetectEvil) != 0,
            'E');
        marked |= Set(
            bracket,
            32,
            victim.Alignment > 0 && (viewerAffected & (ulong)AffectedBy.DetectGood) != 0,
            'G');
        marked |= Set(bracket, 35, (shielded & (ulong)ShieldFlags.Sanctuary) != 0, 'S');
        marked |= Set(bracket, 38, victim.OnQuest, 'Q');

        // The source compares the bracket with its own template and drops it when the two
        // still match, which keeps an unmarked victim from carrying an empty frame.
        string text = marked ? new string(bracket) : "";

        if ((victim.Comm & CommFlags.Afk) != 0)
        {
            text += "[{yAFK{x]";
        }

        if (victim.InvisLevel >= Levels.Hero)
        {
            text += "({WWizi{x)";
        }

        return text;
    }

    private static string LongForm(Character viewer, Character victim)
    {
        ulong shielded = (ulong)victim.ShieldedBy;
        ulong affected = (ulong)victim.AffectedBy;
        ulong viewerAffected = (ulong)viewer.AffectedBy;
        string text = "";

        if ((victim.Comm & CommFlags.Afk) != 0)
        {
            text += "[{yAFK{x]";
        }

        if ((shielded & (ulong)ShieldFlags.Invisible) != 0)
        {
            text += "({yInvis{x)";
        }

        if (victim.InvisLevel >= Levels.Hero)
        {
            text += "({WWizi{x)";
        }

        if ((affected & (ulong)AffectedBy.Hide) != 0)
        {
            text += "({DHide{x)";
        }

        if ((affected & (ulong)AffectedBy.Charm) != 0)
        {
            text += "({cCharmed{x)";
        }

        if ((affected & (ulong)AffectedBy.PassDoor) != 0)
        {
            text += "({bTranslucent{x)";
        }

        if ((affected & (ulong)AffectedBy.FaerieFire) != 0)
        {
            text += "({wPink Aura{x)";
        }

        if ((shielded & (ulong)ShieldFlags.Ice) != 0)
        {
            text += "({DGrey Aura{x)";
        }

        if ((shielded & (ulong)ShieldFlags.Fire) != 0)
        {
            text += "({rOrange Aura{x)";
        }

        if ((shielded & (ulong)ShieldFlags.Shock) != 0)
        {
            text += "({BBlue Aura{x)";
        }

        if (victim.Alignment < 0 && (viewerAffected & (ulong)AffectedBy.DetectEvil) != 0)
        {
            text += "({RRed Aura{x)";
        }

        if (victim.Alignment > 0 && (viewerAffected & (ulong)AffectedBy.DetectGood) != 0)
        {
            text += "({YGolden Aura{x)";
        }

        if ((shielded & (ulong)ShieldFlags.Sanctuary) != 0)
        {
            text += "({WWhite Aura{x)";
        }

        if (victim.OnQuest)
        {
            text += "({GQuest{x)";
        }

        return text;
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
