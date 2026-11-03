using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobProg;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The movement verbs and the <c>move_char</c> body from <c>act_move.c:61</c>.
/// </summary>
/// <remarks>
/// <para>
/// Covered: the door-range guard, the evil-aligned underground slot preference,
/// unreachable exits, closed doors with the pass-door exemption, charmed
/// characters refusing to leave their master, private rooms, the guild-room
/// refusal, the air and boat checks, sector-based movement cost with the flying,
/// haste, and slow modifiers, exhaustion, the arrival look, and the follower
/// tail that drags a charmed companion through the same door.
/// </para>
/// <para>
/// The tails are here too: <see cref="Triggers.Exit"/> cancels a step a program answers,
/// <see cref="Triggers.Arrival"/> runs the entry pair, a gate object named for a direction stands
/// in for a missing exit through <see cref="EnterExitCommand"/>, the twenty room
/// <see cref="Character.RecordTrack"/> ring is written on every step, and the departure and
/// arrival lines go through <see cref="MovesUnannounced"/>, which silences a sneaking character
/// and one hidden behind an invisibility or ghost level above hero, while
/// <see cref="WriteArrival"/> adds a mobile's say description.
/// </para>
/// </remarks>
public static class MovementCommands
{
    /// <summary><c>ITEM_BOAT</c> from the item type table in <c>AreaLookups</c>.</summary>
    private const int BoatItemType = 22;

    /// <summary>Runs <c>north</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_north</c>.</param>
    public static void North(in CommandContext context, ReadOnlySpan<char> argument) =>
        Move(context, Directions.North, quiet: false);

    /// <summary>Runs <c>east</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_east</c>.</param>
    public static void East(in CommandContext context, ReadOnlySpan<char> argument) =>
        Move(context, Directions.East, quiet: false);

    /// <summary>Runs <c>south</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_south</c>.</param>
    public static void South(in CommandContext context, ReadOnlySpan<char> argument) =>
        Move(context, Directions.South, quiet: false);

    /// <summary>Runs <c>west</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_west</c>.</param>
    public static void West(in CommandContext context, ReadOnlySpan<char> argument) =>
        Move(context, Directions.West, quiet: false);

    /// <summary>Runs <c>up</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_up</c>.</param>
    public static void Up(in CommandContext context, ReadOnlySpan<char> argument) =>
        Move(context, Directions.Up, quiet: false);

    /// <summary>Runs <c>down</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_down</c>.</param>
    public static void Down(in CommandContext context, ReadOnlySpan<char> argument) =>
        Move(context, Directions.Down, quiet: false);

    /// <summary>
    /// Moves a character through one exit, mirroring <c>move_char</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="door">Direction index from 0 to 11.</param>
    /// <param name="quiet">Suppresses refusals and the arrival look, as followers do.</param>
    /// <param name="echoes">
    /// Whether the departure and arrival lines are sent. The source's own <c>quiet</c> flag
    /// suppresses every message a move makes, which is what a voodoo throw needs: it prints its
    /// own lines about the same move.
    /// </param>
    public static void Move(in CommandContext context, int door, bool quiet, bool echoes = true)
    {
        Character character = context.Character;

        if (door is < 0 or > 11 || character.InRoom is not Room from)
        {
            if (!quiet)
            {
                SendToCharacter.WriteLine(context, "Alas, you cannot go that way.");
            }

            return;
        }

        // An exit trigger runs before the step is taken, and a program that fired cancels it
        // outright: only players wake one, which is the source's own guard.
        if (!character.IsNpc && Triggers.Exit(context, character, door))
        {
            return;
        }

        int outlet = door;
        if (character.Alignment < 0 && door < 6 && from.Exits[door + 6] is not null)
        {
            outlet = door + 6;
        }

        Exit? exit = from.Exits[outlet];

        if (exit is null)
        {
            // A gate named for the direction stands in for a missing exit, which is how the
            // chain in redferne.are is walked through at all. The source reaches this only when
            // nobody is reading quietly, so a mobile never steps into one.
            if (!quiet
                && ObjectSearch.FindInList(character, from.Contents, Directions.Name(outlet)) is not null)
            {
                EnterExitCommand.Execute(context, Directions.Name(outlet));
                return;
            }

            if (!quiet)
            {
                SendToCharacter.WriteLine(context, "Alas, you cannot go that way.");
            }

            return;
        }

        Room? destination = exit.ToRoom;

        if (destination is null || !Visibility.CanSeeRoom(character, destination))
        {
            if (!quiet)
            {
                SendToCharacter.WriteLine(context, "Alas, you cannot go that way.");
            }

            return;
        }

        bool passDoor = (character.AffectedBy & AffectedBy.PassDoor) != 0
            && (exit.Flags & ExitFlags.NoPass) == 0;

        if ((exit.Flags & ExitFlags.Closed) != 0 && !passDoor)
        {
            if (!quiet)
            {
                SendToCharacter.Write(context, "The ");
                SendToCharacter.Write(context, exit.Prototype.Keywords);
                SendToCharacter.WriteLine(context, " is closed.");
            }

            return;
        }

        if ((character.AffectedBy & AffectedBy.Charm) != 0
            && character.Master is not null
            && ReferenceEquals(from, character.Master.InRoom))
        {
            if (!quiet)
            {
                SendToCharacter.WriteLine(context, "What?  And leave your beloved master?");
            }

            return;
        }

        if (Visibility.RoomIsPrivate(character, destination))
        {
            if (!quiet)
            {
                SendToCharacter.WriteLine(context, "That room is private right now.");
            }

            return;
        }

        if (!character.IsNpc && !CheckPlayerRestrictions(context, character, from, destination, quiet, guildRooms: true))
        {
            return;
        }

        if (echoes && !MovesUnannounced(character))
        {
            WriteDeparture(context, Directions.Name(outlet));
        }

        character.RecordTrack(from.Vnum, destination.Vnum, (character.AffectedBy & AffectedBy.Flying) != 0);

        character.LeaveRoom();
        destination.AddCharacter(character);

        if (echoes)
        {
            WriteArrival(context, character);

            if (!quiet)
            {
                SendToCharacter.WriteBreak(context);
                LookCommand.Execute(context, "auto");
            }
        }

        // The source's "no circular follows" guard. A move that finishes where it
        // started drags nobody, so two rooms joined in both directions cannot bounce
        // a follower back and forth for ever.
        if (ReferenceEquals(from, destination))
        {
            return;
        }

        BringFollowers(context, from, outlet, destination);

        // Followers arrive first, then the mover's own entry trigger if it is a mobile, then the
        // greets of the mobiles standing in the room a player just walked into.
        Triggers.Arrival(context, character);
    }

    /// <summary>    /// Whether a mover's departure and arrival lines are suppressed, the source's three-part
    /// test: a sneaking character, and one hidden behind an invisibility or ghost level above
    /// hero, arrives and leaves without a word.
    /// </summary>
    /// <param name="character">Character that moved.</param>
    /// <returns>Whether the two lines are skipped.</returns>
    internal static bool MovesUnannounced(Character character) =>
        (character.AffectedBy & AffectedBy.Sneak) != 0
        || character.InvisLevel > Levels.Hero
        || character.GhostLevel > Levels.Hero;

    /// <summary>
    /// Writes the arrival pair: <c>$n has arrived.</c> and, for a mobile carrying a say
    /// description, the line it greets the room with. Both are suppressed together.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character that just arrived.</param>
    internal static void WriteArrival(in CommandContext context, Character character)
    {
        if (MovesUnannounced(character))
        {
            return;
        }

        Act.Write(context, "$n has arrived.", ActTarget.ToRoom);

        if (character.IsNpc
            && character.Prototype is MobileData prototype
            && prototype.SayDescription.Length > 0)
        {
            Act.Write(
                context,
                "$n says '{a$T{x'",
                ActTarget.ToRoom,
                victim: null,
                obj: null,
                victimObject: null,
                text: prototype.SayDescription);
        }
    }

    /// <summary>    /// Brings the mover's followers through the same door, the tail of <c>move_char</c>.
    /// </summary>
    /// <remarks>
    /// A follower whose master is the mover stands up first if it is charmed and lying
    /// down, then follows when it can see where the mover went. An aggressive mobile is
    /// refused entry to a law room and stays behind. Each follower runs this same method,
    /// so a follower's own followers come along in turn.
    /// </remarks>
    /// <param name="context">Command context of the mover.</param>
    /// <param name="from">Room the mover left.</param>
    /// <param name="door">Exit slot the mover used, already shifted for alignment.</param>
    /// <param name="destination">Room the mover arrived in.</param>
    private static void BringFollowers(in CommandContext context, Room from, int door, Room destination)
    {
        Character leader = context.Character;
        Character[] occupants = [.. Occupants(from)];

        foreach (Character follower in occupants)
        {
            if (!ReferenceEquals(follower.Master, leader))
            {
                continue;
            }

            if ((follower.AffectedBy & AffectedBy.Charm) != 0
                && follower.Position < Positions.Standing)
            {
                PositionCommands.Stand(context.For(follower), default);
            }

            if (follower.Position != Positions.Standing
                || !Visibility.CanSeeRoom(follower, destination))
            {
                continue;
            }

            if ((destination.Flags & RoomFlags.Law) != 0
                && follower.IsNpc
                && (follower.Act & ActFlags.Aggressive) != 0)
            {
                Act.Write(context, "You can't bring $N into the city.", ActTarget.ToChar, follower);
                Act.Write(context.For(follower), "You aren't allowed in the city.", ActTarget.ToChar);
                continue;
            }

            Act.Write(context.For(follower), "You follow $N.", ActTarget.ToChar, leader);
            Move(context.For(follower), door, quiet: false);
        }
    }

    /// <summary>Copies a room's occupants, since a follower leaves the room mid-loop.</summary>
    /// <param name="room">Room to read.</param>
    /// <returns>The occupants in the source's linked-list order.</returns>
    private static List<Character> Occupants(Room room)
    {
        List<Character> occupants = [];

        for (Character? occupant = room.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            occupants.Add(occupant);
        }

        return occupants;
    }

    /// <summary>
    /// Sends the <c>$n leaves $T.</c> line from <c>move_char</c>, built in a stack
    /// buffer so the phrase costs no allocation.
    /// </summary>
    private static void WriteDeparture(in CommandContext context, string direction)
    {
        Span<char> phrase = stackalloc char[32];
        int written = 0;

        "$n leaves ".AsSpan().CopyTo(phrase);
        written += 10;

        direction.AsSpan().CopyTo(phrase[written..]);
        written += direction.Length;

        phrase[written++] = '.';

        Act.Write(context, phrase[..written], ActTarget.ToRoom);
    }

    /// <summary>
    /// The player-only half of <c>move_char</c>: guild rooms, air, water, cost,
    /// and exhaustion. Returns <see langword="false"/> when the move is refused.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character moving.</param>
    /// <param name="from">Room being left.</param>
    /// <param name="destination">Room being entered.</param>
    /// <param name="quiet">Whether the refusal lines are suppressed.</param>
    /// <param name="guildRooms">
    /// Whether the foreign-guild-room refusal applies. <c>move_char</c> applies it and
    /// <c>enter_exit</c> does not, so <see cref="EnterExitCommand"/> passes
    /// <see langword="false"/> for the same cost ladder without the refusal.
    /// </param>
    /// <returns>Whether the character may proceed, having paid the movement cost.</returns>
    internal static bool CheckPlayerRestrictions(
        in CommandContext context,
        Character character,
        Room from,
        Room destination,
        bool quiet,
        bool guildRooms)
    {
        if (guildRooms
            && ClassTable.IsForeignGuildRoom(character.Class, destination.Vnum)
            && !ClassTable.IsGuildRoom(character.Class, destination.Vnum))
        {
            if (!quiet)
            {
                SendToCharacter.WriteLine(context, "You aren't allowed in there.");
            }

            return false;
        }

        if (from.Prototype.SectorType == Sectors.Air || destination.Prototype.SectorType == Sectors.Air)
        {
            if ((character.AffectedBy & AffectedBy.Flying) == 0 && !Visibility.IsImmortal(character))
            {
                if (!quiet)
                {
                    SendToCharacter.WriteLine(context, "You can't fly.");
                }

                return false;
            }
        }

        bool onWater = from.Prototype.SectorType == Sectors.WaterNoSwim
            || destination.Prototype.SectorType == Sectors.WaterNoSwim;

        if (onWater && (character.AffectedBy & AffectedBy.Flying) == 0
            && !Visibility.IsImmortal(character) && !HasBoat(character))
        {
            if (!quiet)
            {
                SendToCharacter.WriteLine(context, "You need a boat to go there.");
            }

            return false;
        }

        int cost = (Sectors.MovementLoss(from.Prototype.SectorType)
            + Sectors.MovementLoss(destination.Prototype.SectorType)) / 2;

        if ((character.AffectedBy & (AffectedBy.Flying | AffectedBy.Haste)) != 0)
        {
            cost /= 2;
        }

        if ((character.AffectedBy & AffectedBy.Slow) != 0)
        {
            cost *= 2;
        }

        if (character.Vitals.Move < cost)
        {
            if (!quiet)
            {
                SendToCharacter.WriteLine(context, "You are too exhausted.");
            }

            return false;
        }

        character.Vitals.Move -= (short)cost;
        return true;
    }

    private static bool HasBoat(Character character)
    {
        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            if (item.ItemType == BoatItemType)
            {
                return true;
            }
        }

        return false;
    }
}
