// Ported from RoT 1.4 (rot14-src/src/act_wiz.c and rot14-src/src/db.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The staff inspection verbs: <c>stat</c> with its three dumps, the two world
/// searches <c>mwhere</c> and <c>owhere</c>, the <c>memory</c> report, the
/// <c>dump</c> file, and the <c>string</c> field editor.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>stat</c> is a dispatcher with a fallback: a bare word is tried as an object, then a
/// character, then a room, which is why <c>stat fountain</c> finds the fountain and
/// <c>stat 3001</c> finds the room. Each of the three dumps prints one field per line so a
/// builder can read it on a narrow terminal.
/// </para>
/// <para>
/// <c>dump</c> writes a file in the source and says nothing on screen. The port keeps that
/// shape but routes the write through the queued report channel, because the pulse loop may
/// not touch the disk; the file lands as <c>mem.txt</c> beside the bug and typo reports.
/// </para>
/// </remarks>
public static partial class StaffInspectionCommands
{
    /// <summary>Header for a bare <c>stat</c>.</summary>
    public const string StatSyntaxLine = "Syntax:";

    /// <summary>First usage line.</summary>
    public const string StatUsagePlainLine = "  stat <name>";

    /// <summary>Second usage line.</summary>
    public const string StatUsageObjectLine = "  stat obj <name>";

    /// <summary>Third usage line.</summary>
    public const string StatUsageMobileLine = "  stat mob <name>";

    /// <summary>Fourth usage line.</summary>
    public const string StatUsageRoomLine = "  stat room <number>";

    /// <summary>Reply when the bare-word fallback finds nothing.</summary>
    public const string StatNothingLine = "Nothing by that name found anywhere.";

    /// <summary>Reply when a room search finds nothing.</summary>
    public const string StatNoLocationLine = "No such location.";

    /// <summary>Reply when a room refuses visitors.</summary>
    public const string StatPrivateRoomLine = "That room is private right now.";

    /// <summary>Refusal for a bare <c>stat obj</c>.</summary>
    public const string StatObjectWhatLine = "Stat what?";

    /// <summary>Reply when an object is nowhere.</summary>
    public const string StatNoObjectLine = "Nothing like that in hell, earth, or heaven.";

    /// <summary>Refusal for a bare <c>stat mob</c>.</summary>
    public const string StatMobileWhatLine = "Stat whom?";

    /// <summary>Refusal for <c>mwhere</c>.</summary>
    public const string MWhereWhatLine = "Find what?";

    /// <summary>Refusal for <c>owhere</c>.</summary>
    public const string OWhereWhatLine = "Find what?";

    /// <summary>Reply when no object matches <c>owhere</c>.</summary>
    public const string OWhereNothingLine = "Nothing like that in heaven or earth.";

    /// <summary>Refusal for a bare <c>string</c>, first line.</summary>
    public const string StringSyntaxLine = "Syntax:";

    /// <summary>Character form of <c>string</c>.</summary>
    public const string StringCharacterUsageLine = "  string char <name> <field> <string>";

    /// <summary>Character fields.</summary>
    public const string StringCharacterFieldsLine = "    fields: name short long title who spec";

    /// <summary>Object form of <c>string</c>.</summary>
    public const string StringObjectUsageLine = "  string obj  <name> <field> <string>";

    /// <summary>Object fields.</summary>
    public const string StringObjectFieldsLine = "    fields: name short long extended";

    /// <summary>Refusal when a field is aimed at the wrong kind of target.</summary>
    public const string StringNotOnPlayersLine = "Not on PC's.";

    /// <summary>Refusal when a mobile field is aimed at a player.</summary>
    public const string StringNotOnMobilesLine = "Not on NPC's.";

    /// <summary>Refusal when the target is at or above the editor's level.</summary>
    public const string StringRefusedLine = "That will not be done.";

    /// <summary>Refusal for a first-tier mortal's <c>who</c> field.</summary>
    public const string StringFirstTierLine = "Not on 1st tier mortals.";

    /// <summary>Reply when a spec function name matches nothing.</summary>
    public const string StringNoSpecLine = "No such spec fun.";

    /// <summary>Refusal when an exit object is edited.</summary>
    public const string StringExitObjectLine = "You cannot modify exit objects.";

    /// <summary>Extra description usage.</summary>
    public const string StringExtraDescriptionUsageLine = "Syntax: oset <object> ed <keyword> <string>";

    /// <summary>Length the <c>who</c> field pads to, the source's ten-column card.</summary>
    public const int WhoFieldLength = 10;

    private static void WriteLines(in CommandContext context, List<string> lines)
    {
        foreach (string line in lines)
        {
            SendToCharacter.WriteLine(context, line);
        }
    }

    private static bool IsPrefix(ReadOnlySpan<char> word, ReadOnlySpan<char> keyword) =>
        keyword.StartsWith(word, StringComparison.OrdinalIgnoreCase);

    private static bool IsSkillIndex(int value) => value >= 0 && value < SkillTable.Count;

    /// <summary>The vnum of a mobile instance, or zero for a player.</summary>
    private static int VnumOf(Character character) =>
        character.IsNpc ? character.Prototype?.Vnum ?? 0 : 0;

    /// <summary>The remote address behind a character, or <c>(none)</c> without a session.</summary>
    private static string SessionHost(in CommandContext context, Character character)
    {
        if (context.Connections is not IConnectionDirectory connections)
        {
            return "(none)";
        }

        foreach (SessionInfo session in connections.Snapshot())
        {
            if (ReferenceEquals(session.Character, character))
            {
                return session.Host;
            }
        }

        return "(none)";
    }
}
