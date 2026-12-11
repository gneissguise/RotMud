// Ported from RoT 1.4 (rot14-src/src/act_enter.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobProg;
using RotMud.Commands.World;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_enter</c> port from <c>act_enter.c:69</c>: stepping through a portal.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A portal's four values carry the whole contract: <c>value[0]</c> is its charge count,
/// <c>value[1]</c> its <c>EX_*</c> door bits, <c>value[2]</c> its <c>GATE_*</c> flags, and
/// <c>value[3]</c> the vnum it leads to. An empty charge count of minus one means the gate is
/// spent and will fade once the last traveller is through.
/// </para>
/// <para>
/// Deferred: the area-reset tick of the portal's own timer, which <c>obj_update</c> already
/// handles.
/// </para>
/// </remarks>
public static class EnterCommand
{
    /// <summary>The chance, out of a hundred, that a buggy gate misbehaves.</summary>
    private const int BuggyChance = 5;

    /// <summary>Runs <c>enter</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the portal to step through.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.Fighting is not null)
        {
            return;
        }

        // The source has no empty-argument branch of its own: a bare enter skips the whole portal
        // block and lands on the line at the tail of the function, which is why a player who
        // types `enter` alone is told the command cannot be done rather than what to enter.
        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Nope, can't do it.");
            return;
        }

        if (actor.InRoom is not Room oldRoom)
        {
            return;
        }

        if (ObjectSearch.FindHere(actor, argument) is not GameObject portal)
        {
            SendToCharacter.WriteLine(context, "You don't see that here.");
            return;
        }

        int trust = TrustResolver.Resolve(actor);
        bool knight = trust >= Levels.Knight;
        GateFlags gate = (GateFlags)portal.Value[2];

        if (portal.ItemType != ItemTypes.Portal
            || (((ExitFlags)portal.Value[1] & ExitFlags.Closed) != 0 && !knight))
        {
            SendToCharacter.WriteLine(context, "You can't seem to find a way in.");
            return;
        }

        if (!knight
            && (gate & GateFlags.NoCurse) == 0
            && ((actor.AffectedBy & AffectedBy.Curse) != 0 || (oldRoom.Flags & RoomFlags.NoRecall) != 0))
        {
            SendToCharacter.WriteLine(context, "Something prevents you from leaving...");
            return;
        }

        Room? location;

        if ((gate & GateFlags.Random) != 0 || portal.Value[3] == -1)
        {
            location = RandomRooms.Draw(context.World, actor, context.Generator);

            if (location is not null)
            {
                portal.Value[3] = location.Vnum;
            }
        }
        else if ((gate & GateFlags.Buggy) != 0 && Roll.Percent(context.Generator) < BuggyChance)
        {
            location = RandomRooms.Draw(context.World, actor, context.Generator);
        }
        else
        {
            location = context.World.GetRoom(portal.Value[3]);
        }

        if (location is null
            || ReferenceEquals(location, oldRoom)
            || !Visibility.CanSeeRoom(actor, location)
            || (Visibility.RoomIsPrivate(actor, location) && trust < Levels.Implementor))
        {
            Act.Write(context, "$p doesn't seem to go anywhere.", ActTarget.ToChar, null, portal);
            return;
        }

        if (actor.IsNpc && (actor.Act & ActFlags.Aggressive) != 0 && (location.Flags & RoomFlags.Law) != 0)
        {
            SendToCharacter.WriteLine(context, "Something prevents you from leaving...");
            return;
        }

        Act.Write(
            context,
            (gate & GateFlags.NormalExit) != 0
                ? "You enter $p."
                : "You walk through $p and find yourself somewhere else...",
            ActTarget.ToChar,
            null,
            portal);

        actor.LeaveRoom();
        location.AddCharacter(actor);

        if ((gate & GateFlags.GoWith) != 0)
        {
            portal.Detach();
            location.AddObject(portal);
        }

        Act.Write(
            context,
            (gate & GateFlags.NormalExit) != 0 ? "$n has arrived." : "$n has arrived through $p.",
            ActTarget.ToRoom,
            null,
            portal);

        LookCommand.Execute(context, "auto");

        if (portal.Value[0] > 0)
        {
            portal.Value[0]--;

            if (portal.Value[0] == 0)
            {
                portal.Value[0] = -1;
            }
        }

        if (!ReferenceEquals(oldRoom, location))
        {
            Followers(context, actor, oldRoom, argument, portal);
        }

        if (portal.Value[0] != -1)
        {
            Triggers.Arrival(context, actor);
            return;
        }

        Act.Write(context, "$p fades out of existence.", ActTarget.ToChar, null, portal);

        if (ReferenceEquals(actor.InRoom, oldRoom))
        {
            Act.Write(context, "$p fades out of existence.", ActTarget.ToRoom, null, portal);
            Triggers.Arrival(context, actor);
            return;
        }

        if (oldRoom.People is Character witness)
        {
            Act.Write(context.For(witness), "$p fades out of existence.", ActTarget.ToChar, null, portal);
            Act.Write(context.For(witness), "$p fades out of existence.", ActTarget.ToRoom, null, portal);
        }

        Triggers.Arrival(context, actor);
    }

    /// <summary>
    /// Brings the charmed followers along, the chain at the end of <c>do_enter</c>.
    /// </summary>
    /// <remarks>
    /// The same shape as the tail of <c>move_char</c>: a charmed follower lying down stands
    /// first, then follows through the portal with <c>enter_exit</c> in place of a move, and an
    /// aggressive mobile is left behind rather than dragged into a law room.
    /// </remarks>
    /// <param name="context">Command context.</param>
    /// <param name="leader">Character who stepped through.</param>
    /// <param name="oldRoom">Room they left.</param>
    /// <param name="argument">Name of the portal, looked up again by each follower.</param>
    /// <param name="portal">Portal that was used.</param>
    private static void Followers(
        in CommandContext context,
        Character leader,
        Room oldRoom,
        ReadOnlySpan<char> argument,
        GameObject portal)
    {
        List<Character> followers = [];

        for (Character? other = oldRoom.People; other is not null; other = other.NextInRoom)
        {
            followers.Add(other);
        }

        foreach (Character follower in followers)
        {
            if (portal.Value[0] == -1)
            {
                continue;
            }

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
                || leader.InRoom is not Room destination
                || !Visibility.CanSeeRoom(follower, destination))
            {
                continue;
            }

            if ((destination.Flags & RoomFlags.Law) != 0
                && follower.IsNpc
                && (follower.Act & ActFlags.Aggressive) != 0)
            {
                Act.Write(context.For(leader), "You can't bring $N into the city.", ActTarget.ToChar, follower);
                Act.Write(context.For(follower), "You aren't allowed in the city.", ActTarget.ToChar);
                continue;
            }

            Act.Write(context.For(follower), "You follow $N.", ActTarget.ToChar, leader);
            Execute(context.For(follower), argument);
        }
    }
}
