// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The staff transport verbs: <c>at</c> runs a command somewhere else, <c>goto</c> moves the
/// staff member there, <c>transfer</c> and <c>teleport</c> move somebody else, and
/// <c>poofin</c>, <c>poofout</c>, and <c>gset</c> set the three values those verbs read.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>at</c> is the older of the two transports and the lower gated: level 104, where a
/// builder can try a command against a room they are not standing in. It moves
/// the character, dispatches the rest of the line, and moves them back, which is
/// why the source re-walks the character list afterwards: a line like
/// <c>at 3001 quit</c> removes the character, and moving a removed character
/// back would be a use after free.
/// </para>
/// <para>
/// <c>goto</c> is immortal only. Its departure and arrival lines come from <c>poofout</c> and
/// <c>poofin</c>, and the source prints those verbatim rather than expanding them, which is
/// why both verbs demand the character's own name. With no argument <c>goto</c> falls back to
/// the room <c>gset</c> recorded, which is the <c>pcdata-&gt;recall</c> field, and not the
/// destination <c>recall</c> uses.
/// </para>
/// <para>
/// <c>transfer</c> and <c>teleport</c> are one handler because <c>interp.c</c> points both
/// rows at <c>do_transfer</c>. The move itself, with its ladder and its two echoes, lives in
/// <see cref="StaffPunishmentCommands.Transfer"/> because <c>corner</c> already needed it.
/// </para>
/// </remarks>
public static class ImmortalTravelCommands
{
    /// <summary>Refusal for <c>at</c> when a mobile runs it.</summary>
    public const string AtMobileLine = "NPC's cannot use this command.";

    /// <summary>Refusal for both verbs when an argument is missing.</summary>
    public const string AtWhereWhatLine = "At where what?";

    /// <summary>Refusal for <c>goto</c> when an argument is missing.</summary>
    public const string GotoWhereLine = "Goto where?";

    /// <summary>Reply when the destination matches nothing.</summary>
    public const string NoSuchLocationLine = "No such location.";

    /// <summary>Reply when the destination refuses visitors.</summary>
    public const string PrivateRoomLine = "That room is private right now.";

    /// <summary>Departure line used when <c>poofout</c> has not been set.</summary>
    public const string DepartureLine = "$n leaves in a swirling mist.";

    /// <summary>Arrival line used when <c>poofin</c> has not been set.</summary>
    public const string ArrivalLine = "$n appears in a swirling mist.";

    /// <summary>Refusal for a bare <c>transfer</c>.</summary>
    public const string TransferWhomLine = "Transfer whom (and where)?";

    /// <summary>Reply when the victim is not in the world.</summary>
    public const string TransferArentHereLine = "They aren't here.";

    /// <summary>Reply after <c>gset</c> clears the point instead of setting one.</summary>
    public const string GotoClearedLine = "Goto point cleared.";

    /// <summary>Reply after <c>gset</c> records a room.</summary>
    public const string OkLine = "Ok.";

    /// <summary>Refusal shared by <c>poofin</c> and <c>poofout</c>.</summary>
    public const string PoofNeedsNameLine = "You must include your name.";

    /// <summary>Runs <c>at</c>: a command issued from another room.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Location, then the command line to run there.</param>
    public static void At(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            SendToCharacter.WriteLine(context, AtMobileLine);
            return;
        }

        ReadOnlySpan<char> locationWord = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (locationWord.IsEmpty || rest.IsEmpty)
        {
            SendToCharacter.WriteLine(context, AtWhereWhatLine);
            return;
        }

        if (FindLocation(context, locationWord) is not Room location)
        {
            SendToCharacter.WriteLine(context, NoSuchLocationLine);
            return;
        }

        if (Visibility.RoomIsPrivate(actor, location) && actor.Level < Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, PrivateRoomLine);
            return;
        }

        Room? original = actor.InRoom;

        if (original is null)
        {
            return;
        }

        actor.LeaveRoom();
        location.AddCharacter(actor);

        new Interpreter().Execute(context, rest);

        // The command may have been a quit, which removes the character, so the
        // journey home is only made when the character is still in the world.
        if (IsInWorld(context.World, actor) && actor.InRoom is not null)
        {
            actor.LeaveRoom();
            original.AddCharacter(actor);
        }
    }

    /// <summary>Runs <c>goto</c>: move a staff member to a room, a character, or an object.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Room vnum, character name, or object keyword.</param>
    public static void Goto(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        // The recall point is reached by the bare form, and that is the only form that drags a
        // pet along.
        bool toRecallPoint = name.IsEmpty;

        if (name.IsEmpty)
        {
            if (actor.GotoPoint == 0)
            {
                SendToCharacter.WriteLine(context, GotoWhereLine);
                return;
            }

            name = VerbText.Number(actor.GotoPoint);
        }

        if (FindLocation(context, name) is not Room location)
        {
            SendToCharacter.WriteLine(context, NoSuchLocationLine);
            return;
        }

        int occupants = 0;
        for (Character? person = location.People; person is not null; person = person.NextInRoom)
        {
            occupants++;
        }

        if (!StaffPunishmentCommands.IsRoomOwner(actor, location)
            && Visibility.RoomIsPrivate(actor, location)
            && (occupants > 1 || actor.Level < Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, PrivateRoomLine);
            return;
        }

        if (actor.Fighting is not null)
        {
            new Fight(context.World, context.Sink, context.Generator).StopFighting(actor, true);
        }

        AnnouncePoof(context, actor.BamfOut, DepartureLine);

        actor.LeaveRoom();
        location.AddCharacter(actor);

        AnnouncePoof(context, actor.BamfIn, ArrivalLine);

        // char_from_room and char_to_room on the pet, in the source's own order and only for
        // the bare form: goto <room> leaves the pet behind, goto to the recall point does not.
        if (toRecallPoint && actor.Pet is Character pet)
        {
            pet.LeaveRoom();
            location.AddCharacter(pet);
        }

        LookCommand.Execute(context, "auto");
    }

    /// <summary>
    /// Runs <c>transfer</c> and <c>teleport</c>: move somebody else to a room, or to the
    /// speaker's own room when no destination is given.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim, then an optional destination.</param>
    public static void Transfer(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> whom = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> destination = ArgumentReader.Word(rest, out _);

        if (whom.IsEmpty)
        {
            SendToCharacter.WriteLine(context, TransferWhomLine);
            return;
        }

        if (whom.Equals("all", StringComparison.OrdinalIgnoreCase) && actor.Level >= Levels.Creator)
        {
            // Copied first: a transfer changes rooms, and the source walks the descriptor
            // list rather than the room list for exactly that reason.
            List<Character> targets = [];

            foreach (Character candidate in context.World.Characters)
            {
                if (ReferenceEquals(candidate, actor)
                    || candidate.InRoom is null
                    || !Visibility.Sees(actor, candidate)
                    || !Visibility.CanSee(actor, candidate, context.World))
                {
                    continue;
                }

                targets.Add(candidate);
            }

            foreach (Character target in targets)
            {
                TransferOne(context, target.Name, destination);
            }

            return;
        }

        TransferOne(context, whom, destination);
    }

    /// <summary>Runs <c>poofin</c>: the line <c>goto</c> shows on arrival.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The line to store, or nothing to read it back.</param>
    public static void PoofIn(in CommandContext context, ReadOnlySpan<char> argument) =>
        SetPoofLine(context, argument, arrival: true);

    /// <summary>Runs <c>poofout</c>: the line <c>goto</c> shows on departure.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The line to store, or nothing to read it back.</param>
    public static void PoofOut(in CommandContext context, ReadOnlySpan<char> argument) =>
        SetPoofLine(context, argument, arrival: false);

    /// <summary>Runs <c>gset</c>: record, or clear, the room <c>goto</c> defaults to.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Room vnum, or nothing to clear the point.</param>
    public static void GSet(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (!int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int vnum))
        {
            actor.GotoPoint = 0;
            SendToCharacter.WriteLine(context, GotoClearedLine);
            return;
        }

        actor.GotoPoint = vnum;
        SendToCharacter.WriteLine(context, OkLine);
    }

    /// <summary>
    /// One victim's worth of <c>do_transfer</c>: the destination, the private-room gate, the
    /// victim lookup, and then the shared move.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="whom">Victim keyword.</param>
    /// <param name="where">Destination word, or empty for the speaker's own room.</param>
    private static void TransferOne(
        in CommandContext context,
        ReadOnlySpan<char> whom,
        ReadOnlySpan<char> where)
    {
        Character actor = context.Character;
        Room? destination;

        if (where.IsEmpty)
        {
            destination = actor.InRoom;

            if (destination is null)
            {
                SendToCharacter.WriteLine(context, NoSuchLocationLine);
                return;
            }
        }
        else
        {
            destination = FindLocation(context, where);

            if (destination is null)
            {
                SendToCharacter.WriteLine(context, NoSuchLocationLine);
                return;
            }

            if (StaffPunishmentCommands.RefusesEntry(context, destination))
            {
                SendToCharacter.WriteLine(context, PrivateRoomLine);
                return;
            }
        }

        if (WorldSearch.FindCharacter(context, whom) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TransferArentHereLine);
            return;
        }

        StaffPunishmentCommands.Transfer(context, victim, destination);
    }

    /// <summary>
    /// The departure or arrival echo of <c>do_goto</c>, taken from the traveller's own room
    /// at the moment it is called: the old room before the move, the new one after.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="custom">Configured line, empty for the default.</param>
    /// <param name="fallback">Default line.</param>
    /// <remarks>
    /// A stored line prints through <c>$t</c>, which expands nothing, so it goes out as the
    /// staff member typed it; that is why both verbs insist the name is in the text. The
    /// default is a real <c>act</c> string, so <c>$n</c> expands and the room's ordinary
    /// visibility rules decide who reads it.
    /// </remarks>
    private static void AnnouncePoof(
        in CommandContext context,
        string custom,
        string fallback) =>
        Act.Write(
            context,
            custom.Length > 0 ? "$t" : fallback,
            ActTarget.ToRoom,
            text: custom);

    /// <summary>The shared body of <c>poofin</c> and <c>poofout</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to store, or empty to read the current one back.</param>
    /// <param name="arrival">Whether this is the arrival line.</param>
    private static void SetPoofLine(in CommandContext context, ReadOnlySpan<char> argument, bool arrival)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        string noun = arrival ? "poofin" : "poofout";
        string current = arrival ? actor.BamfIn : actor.BamfOut;

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Your " + noun + " is " + current);
            return;
        }

        string line = SmashTilde(argument);

        // The line is printed with $t, which expands nothing, so the name has to be in the
        // text itself. That is why the source tests for it here.
        if (!line.Contains(actor.Name, StringComparison.Ordinal))
        {
            SendToCharacter.WriteLine(context, PoofNeedsNameLine);
            return;
        }

        if (arrival)
        {
            actor.BamfIn = line;
        }
        else
        {
            actor.BamfOut = line;
        }

        SendToCharacter.WriteLine(context, "Your " + noun + " is now " + line);
    }

    private static string SmashTilde(ReadOnlySpan<char> text) =>
        text.IndexOf('~') < 0 ? text.ToString() : text.ToString().Replace('~', '-');

    /// <summary>
    /// The <c>find_location</c> port (<c>act_wiz.c:919</c>): a room vnum, then a
    /// visible character anywhere in the world, then a visible object anywhere in
    /// the world.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="word">Number, name, or keyword, optionally led by a count.</param>
    /// <returns>The room, or <see langword="null"/> when nothing matches.</returns>
    /// <remarks>
    /// The two sweeps delegate to <see cref="WorldSearch.FindCharacter"/> and
    /// <see cref="WorldSearch.FindObject"/>, which are the <c>get_char_world</c> and
    /// <c>get_obj_world</c> ports the source calls, so <c>2.guard</c> and <c>2.portal</c>
    /// resolve to the second match as they do there. A carried object has no room, so a name
    /// that matches one first yields null rather than the next room it could have found,
    /// which is also what <c>obj-&gt;in_room</c> gives the source.
    /// </remarks>
    public static Room? FindLocation(in CommandContext context, ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            return null;
        }

        if (int.TryParse(word, out int vnum))
        {
            return context.World.GetRoom(vnum);
        }

        if (WorldSearch.FindCharacter(context, word) is Character victim)
        {
            return victim.InRoom;
        }

        return WorldSearch.FindObject(context, word)?.InRoom;
    }

    private static bool IsInWorld(MudWorld world, Character actor)
    {
        foreach (Character candidate in world.Characters)
        {
            if (ReferenceEquals(candidate, actor))
            {
                return true;
            }
        }

        return false;
    }
}
