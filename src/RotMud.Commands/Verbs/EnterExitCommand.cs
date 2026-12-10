// Ported from RoT 1.4 (rot14-src/src/act_move.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>enter_exit</c> port from <c>act_move.c:327</c>: stepping through a moveable exit, the
/// <c>ITEM_EXIT</c> objects <c>randomize_entrances</c> builds.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Two things reach it. Walking a direction the room has no exit for, where an object answers to
/// that direction, which is the chain gate and every builder-made door; and
/// <c>enter &lt;gate&gt;</c>, which is a different routine and a different object type.
/// <c>enter</c> is <c>act_enter.c</c>'s <c>do_enter</c>, the portal spell's gate, so it reads
/// charges and gate flags out of an <c>ITEM_PORTAL</c>; this one reads a destination room out of
/// <c>value[0]</c> of an <c>ITEM_EXIT</c> and has neither charges nor a fade.
/// </para>
/// <para>
/// The cost is the same average of the two sectors <c>move_char</c> charges, but the guild-room
/// refusal is not: a gate takes you where it points, which is what makes a chain gate into a
/// castle work for anybody. One round of lag is charged, which <c>move_char</c> does not do.
/// </para>
/// <para>
/// The departure and arrival lines take the same three part silence test as <c>move_char</c>,
/// through <see cref="MovementCommands.MovesUnannounced"/>, and a mobile's say description greets
/// the room through <see cref="MovementCommands.WriteArrival"/>.
/// </para>
/// </remarks>
public static class EnterExitCommand
{
    /// <summary>Runs <c>enter_exit</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the gate to step through.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.Fighting is not null || argument.IsEmpty || actor.InRoom is not Room oldRoom)
        {
            return;
        }

        if (ObjectSearch.FindInList(actor, oldRoom.Contents, argument) is not GameObject portal)
        {
            SendToCharacter.WriteLine(context, "Alas, you cannot go that way.");
            return;
        }

        if (portal.ItemType != ItemTypes.Exit)
        {
            SendToCharacter.WriteLine(context, "Alas, you cannot go that way.");
            return;
        }

        Room? location = context.World.GetRoom(portal.Value[0]);

        if (location is null
            || ReferenceEquals(location, oldRoom)
            || !Visibility.CanSeeRoom(actor, location)
            || (Visibility.RoomIsPrivate(actor, location) && TrustResolver.Resolve(actor) < Levels.Implementor))
        {
            SendToCharacter.WriteLine(context, "Alas, you cannot go that way.");
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0
            && actor.Master is not null
            && ReferenceEquals(oldRoom, actor.Master.InRoom))
        {
            SendToCharacter.WriteLine(context, "What?  And leave your beloved master?");
            return;
        }

        if (actor.IsNpc && (actor.Act & ActFlags.Aggressive) != 0 && (location.Flags & RoomFlags.Law) != 0)
        {
            SendToCharacter.WriteLine(context, "You aren't allowed in the city.");
            return;
        }

        if (!actor.IsNpc
            && !MovementCommands.CheckPlayerRestrictions(context, actor, oldRoom, location, quiet: false, guildRooms: false))
        {
            return;
        }

        Comm.Comm.WaitState(actor, 1);

        if (!MovementCommands.MovesUnannounced(actor))
        {
            Act.Write(context, "$n leaves $p.", ActTarget.ToRoom, item: portal);
        }

        actor.RecordTrack(oldRoom.Vnum, location.Vnum, (actor.AffectedBy & AffectedBy.Flying) != 0);
        actor.LeaveRoom();
        location.AddCharacter(actor);

        MovementCommands.WriteArrival(context, actor);
        LookCommand.Execute(context, "auto");

        EnterFollowers(context, actor, oldRoom, argument, location);
    }

    /// <summary>
    /// Brings the charmed followers through the same gate, the tail of <c>enter_exit</c>.
    /// </summary>
    /// <param name="context">Command context of the leader.</param>
    /// <param name="leader">Character who stepped through.</param>
    /// <param name="oldRoom">Room they left.</param>
    /// <param name="argument">Name of the gate, looked up again by each follower.</param>
    /// <param name="location">Room they arrived in.</param>
    private static void EnterFollowers(
        in CommandContext context,
        Character leader,
        Room oldRoom,
        ReadOnlySpan<char> argument,
        Room location)
    {
        List<Character> followers = [];

        for (Character? other = oldRoom.People; other is not null; other = other.NextInRoom)
        {
            followers.Add(other);
        }

        foreach (Character follower in followers)
        {
            if (!ReferenceEquals(follower.Master, leader))
            {
                continue;
            }

            if ((follower.AffectedBy & AffectedBy.Charm) != 0 && follower.Position < Positions.Standing)
            {
                PositionCommands.Stand(context.For(follower), default);
            }

            if (follower.Position != Positions.Standing || !Visibility.CanSeeRoom(follower, location))
            {
                continue;
            }

            if ((location.Flags & RoomFlags.Law) != 0
                && follower.IsNpc
                && (follower.Act & ActFlags.Aggressive) != 0)
            {
                Act.Write(context, "You can't bring $N into the city.", ActTarget.ToChar, follower);
                Act.Write(context.For(follower), "You aren't allowed in the city.", ActTarget.ToChar);
                continue;
            }

            Act.Write(context.For(follower), "You follow $N.", ActTarget.ToChar, leader);
            Execute(context.For(follower), argument);
        }
    }
}
