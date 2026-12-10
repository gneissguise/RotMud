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
    /// <summary>Runs <c>mwhere</c>: where a character is, or who is where.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name to look for, or empty for the player list.</param>
    public static void MWhere(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, string.Empty);

            List<string> lines = [];
            int count = 0;

            foreach (Character candidate in context.World.Characters)
            {
                // A switched body is in the descriptor list, so it is listed here as its
                // puppeteer; an ordinary mobile has no connection and never appears.
                if ((candidate.IsNpc && candidate.Original is null)
                    || candidate.InRoom is not Room room
                    || !Visibility.CanSee(actor, candidate, context.World))
                {
                    continue;
                }

                if (candidate.Level > Levels.MaxLevel - 1 && actor.Level <= Levels.MaxLevel - 1)
                {
                    continue;
                }

                count++;

                lines.Add(candidate.Original is Character staff
                    ? $"{VerbText.PadNumber(count, 3)}) {staff.Name} (in the body of {candidate.ShortDescription})"
                        + $" is in {room.Name} [{room.Vnum}]"
                    : $"{VerbText.PadNumber(count, 3)}) {candidate.Name} is in {room.Name} [{room.Vnum}]");
            }

            WriteLines(context, lines);
            return;
        }

        List<string> matches = [];
        int found = 0;

        foreach (Character candidate in context.World.Characters)
        {
            if (candidate.InRoom is not Room room)
            {
                continue;
            }

            if (!KeywordResolver.IsName(name, candidate.Name))
            {
                continue;
            }

            if (candidate.Level > Levels.MaxLevel - 1 && actor.Level <= Levels.MaxLevel - 1)
            {
                continue;
            }

            found++;

            string label = candidate.IsNpc ? candidate.ShortDescription : candidate.Name;

            matches.Add(
                $"{VerbText.PadNumber(found, 3)}) [{VerbText.PadNumber(VnumOf(candidate), 5)}]"
                + $" {VerbText.Pad(label, 28)} [{VerbText.PadNumber(room.Vnum, 5)}] {room.Name}");
        }

        if (found == 0)
        {
            Act.Write(context, "You didn't find any $T.", ActTarget.ToChar, text: name);
            return;
        }

        WriteLines(context, matches);
    }

    /// <summary>Runs <c>owhere</c>: where an object is.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object keywords.</param>
    public static void OWhere(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, OWhereWhatLine);
            return;
        }

        const int MaximumFound = 200;
        List<string> lines = [];
        int number = 0;

        // do_owhere numbers from object_list (act_wiz.c:2372), which the source head-links
        // (db.c:2459), so the newest object comes first. Milestone 11.18 in ROADMAP.md.
        for (GameObject? item = context.World.GameObjects.Tail; item is not null; item = item.PrevLive)
        {
            if (!Visibility.CanSeeObject(actor, item)
                || !KeywordResolver.IsName(name, item.Keywords)
                || actor.Level < item.Level
                || (item.CarriedBy is Character holder && !Visibility.CanSee(actor, holder, context.World)))
            {
                continue;
            }

            number++;

            GameObject outermost = item;
            while (outermost.InObject is GameObject parent)
            {
                outermost = parent;
            }

            string line;

            if (outermost.CarriedBy is Character carrier
                && Visibility.CanSee(actor, carrier, context.World)
                && carrier.InRoom is Room carriedRoom)
            {
                line = $"{VerbText.PadNumber(number, 3)}) {item.ShortDescription} is carried by"
                    + $" {SendToCharacter.Pers(carrier)} [Room {carriedRoom.Vnum}]";
            }
            else if (outermost.InRoom is Room floor)
            {
                line = $"{VerbText.PadNumber(number, 3)}) {item.ShortDescription} is in"
                    + $" {floor.Name} [Room {floor.Vnum}]";
            }
            else
            {
                line = $"{VerbText.PadNumber(number, 3)}) {item.ShortDescription} is somewhere";
            }

            lines.Add(line);

            if (number >= MaximumFound)
            {
                break;
            }
        }

        if (number == 0)
        {
            SendToCharacter.WriteLine(context, OWhereNothingLine);
            return;
        }

        WriteLines(context, lines);
    }
}
