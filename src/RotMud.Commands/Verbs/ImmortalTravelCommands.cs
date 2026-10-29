// Ported from RoT 1.4 (ROT1_4Src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The two staff transport verbs: <c>at</c> runs a command somewhere else and
/// <c>goto</c> moves the staff member there, both from <c>act_wiz.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>at</c> is the older of the two and the lower gated: level 104, where a
/// builder can try a command against a room they are not standing in. It moves
/// the character, dispatches the rest of the line, and moves them back, which is
/// why the source re-walks the character list afterwards: a line like
/// <c>at 3001 quit</c> removes the character, and moving a removed character
/// back would be a use after free.
/// </para>
/// <para>
/// <c>goto</c> is immortal only. The custom arrival and departure lines come from
/// <c>poofin</c> and <c>poofout</c>, which are not ported yet, so both defaults
/// are used.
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

    /// <summary>Departure line used until <c>poofout</c> exists.</summary>
    public const string DepartureLine = "$n leaves in a swirling mist.";

    /// <summary>Arrival line used until <c>poofin</c> exists.</summary>
    public const string ArrivalLine = "$n appears in a swirling mist.";

    /// <summary>Runs <c>at</c>: a command issued from another room.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Location, then the command line to run there.</param>
    public static void At(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ch.IsNpc)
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

        if (Visibility.RoomIsPrivate(ch, location) && ch.Level < Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, PrivateRoomLine);
            return;
        }

        Room? original = ch.InRoom;

        if (original is null)
        {
            return;
        }

        ch.LeaveRoom();
        location.AddCharacter(ch);

        new Interpreter().Execute(context, rest);

        // The command may have been a quit, which removes the character, so the
        // journey home is only made when the character is still in the world.
        if (IsInWorld(context.World, ch) && ch.InRoom is not null)
        {
            ch.LeaveRoom();
            original.AddCharacter(ch);
        }
    }

    /// <summary>Runs <c>goto</c>: move a staff member to a room, a character, or an object.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Room vnum, character name, or object keyword.</param>
    public static void Goto(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, GotoWhereLine);
            return;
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

        if (Visibility.RoomIsPrivate(ch, location)
            && (occupants > 1 || ch.Level < Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, PrivateRoomLine);
            return;
        }

        if (ch.Fighting is not null)
        {
            new Fight(context.World, context.Sink, context.Generator).StopFighting(ch, true);
        }

        if (ch.InRoom is Room origin)
        {
            Act.WriteToRoom(context, origin, DepartureLine, ActTarget.ToRoom);
        }

        ch.LeaveRoom();
        location.AddCharacter(ch);

        Act.Write(context, ArrivalLine, ActTarget.ToRoom);
        LookCommand.Execute(context, "auto");
    }

    /// <summary>
    /// The <c>find_location</c> port (<c>act_wiz.c:919</c>): a room vnum, then a
    /// visible character anywhere in the world, then a visible object anywhere in
    /// the world.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="word">Number, name, or keyword.</param>
    /// <returns>The room, or <see langword="null"/> when nothing matches.</returns>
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

        Character ch = context.Character;

        foreach (Character candidate in context.World.Characters)
        {
            if (candidate.InRoom is null
                || !KeywordResolver.IsName(word, candidate.Name)
                || !Visibility.CanSee(ch, candidate, context.World))
            {
                continue;
            }

            return candidate.InRoom;
        }

        foreach (GameObject item in context.World.GameObjects)
        {
            if (item.InRoom is null
                || !KeywordResolver.IsName(word, item.Keywords)
                || !Visibility.CanSeeObject(ch, item))
            {
                continue;
            }

            return item.InRoom;
        }

        return null;
    }

    private static bool IsInWorld(MudWorld world, Character ch)
    {
        foreach (Character candidate in world.Characters)
        {
            if (ReferenceEquals(candidate, ch))
            {
                return true;
            }
        }

        return false;
    }
}
