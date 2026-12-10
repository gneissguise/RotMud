// Ported from RoT 1.4 (rot14-src/src/fight.c, rot14-src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_voodoo</c> family from <c>fight.c:3381</c>, plus the two doll queries every other
/// subsystem asks: <c>is_voodood</c> and <c>remove_voodoo</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A doll exists only because somebody cut a body part off a player and cast <c>voodoo</c> on
/// it: <c>spell_voodoo</c> rewrites the doll's keywords, short description, and long description
/// so that the first word of the keywords is the player's name. That first word is the whole
/// link back to the victim, which is why every routine here reads it instead of storing a name
/// anywhere.
/// </para>
/// <para>
/// Each of the three actions does the same four things: find the player the doll names, refuse
/// three ways (too powerful, too young, still reeling), tell both rooms what happened, and hang a
/// one tick <c>SHD_PROTECT_VOODOO</c> shield on the victim. The shield is the cooldown, so a
/// second pin in the same tick is refused, and the victim's own
/// <c>protection voodoo</c> spell uses the same bit.
/// </para>
/// <para>
/// Two recorded deviations. The source walks the descriptor list, which only ever holds players;
/// the port walks the world's characters and skips mobiles, which is the same set. And the
/// throw's random door comes from <c>number_mm() &amp; 7</c>, which reaches six and seven where
/// no exit slot exists, an out of bounds read in C; the port treats those two values as a door
/// that is not there and retries.
/// </para>
/// </remarks>
public static class VoodooCommands
{
    /// <summary>Level a victim needs before a mortal may work the doll on them.</summary>
    private const int MinimumVictimLevel = 20;

    /// <summary>Doors the throw tries before it gives up, the source's loop bound.</summary>
    private const int ThrowAttempts = 6;

    /// <summary>Chance out of a hundred that the throw slams the victim into a wall instead.</summary>
    private const int ThrowWallChance = 25;

    /// <summary>Width of the bit mask the throw masks its random door out of.</summary>
    private const int DoorRandomBits = 3;

    private const string NotHoldingLine = "You are not holding a voodoo doll.";

    private const string VictimAbsentLine = "Your victim doesn't seem to be in the realm.";

    private const string TooPowerfulLine = "That's not a good idea.";

    private const string TooYoungLine = "They are a little too young for that.";

    private const string StillReelingLine = "They are still realing from a previous voodoo.";

    private const string PinnedLine = "You stick a pin into your voodoo doll.";

    private const string PinnedRoomLine = "$n sticks a pin into a voodoo doll.";

    private const string TrippedLine = "You slam your voodoo doll against the ground.";

    private const string TrippedRoomLine = "$n slams a voodoo doll against the ground.";

    private const string TossedLine = "You toss your voodoo doll into the air.";

    private const string TossedRoomLine = "$n tosses a voodoo doll into the air.";

    private const string ThrownLine = "{RA sudden gust of wind throws you through the air!{x";

    private const string SlamLine = "{RYou slam face first into the nearest wall!{x";

    private const string WallRoomLine = "A sudden gust of wind picks up $n and throws $m into a wall!";

    private const string LandingRoomLine = "$n sails into the room and slams face first into a wall!";

    /// <summary>What a doll may be asked to do, the three words <c>do_voodoo</c> accepts.</summary>
    private enum DollAction
    {
        /// <summary><c>pin</c>: a sudden pain in the victim's gut.</summary>
        Pin,

        /// <summary><c>trip</c>: the victim's feet slide out from under them.</summary>
        Trip,

        /// <summary><c>throw</c>: the victim is thrown through a random exit.</summary>
        Throw,
    }

    /// <summary>Runs <c>voodoo</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">One of <c>pin</c>, <c>trip</c>, or <c>throw</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        if (actor.GetEquipment(WearSlots.Hold) is not GameObject doll
            || doll.Prototype.Vnum != ObjectVnums.Voodoo)
        {
            SendToCharacter.WriteLine(context, NotHoldingLine);
            return;
        }

        ReadOnlySpan<char> action = ArgumentReader.Word(argument, out _);

        if (action.IsEmpty)
        {
            WriteSyntax(context);
            return;
        }

        ReadOnlySpan<char> victimName = ArgumentReader.Word(doll.Keywords, out _);

        if (action.Equals("pin", StringComparison.OrdinalIgnoreCase))
        {
            Work(context, victimName, DollAction.Pin);
            return;
        }

        if (action.Equals("trip", StringComparison.OrdinalIgnoreCase))
        {
            Work(context, victimName, DollAction.Trip);
            return;
        }

        if (action.Equals("throw", StringComparison.OrdinalIgnoreCase))
        {
            Work(context, victimName, DollAction.Throw);
            return;
        }

        WriteSyntax(context);
    }

    /// <summary>
    /// Whether a player carries a doll naming the attacker, the <c>is_voodood</c> port from
    /// <c>fight.c:2041</c>.
    /// </summary>
    /// <param name="attacker">Character who wants to start a fight.</param>
    /// <param name="victim">Character they want to fight.</param>
    /// <returns>Whether the victim is carrying the attacker's doll.</returns>
    /// <remarks>
    /// This is the one clause that lets a player attack another player outside the clan rules,
    /// and it stops working above hero level: an immortal does not need the doll, because the
    /// immortality check in the safety ladder already exempts them.
    /// </remarks>
    public static bool IsVoodood(Character attacker, Character victim)
    {
        if (attacker.Level > Levels.Hero)
        {
            return false;
        }

        for (GameObject? item = victim.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Prototype.Vnum == ObjectVnums.Voodoo
                && ArgumentReader.Word(item.Keywords, out _)
                    .Equals(attacker.Name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Marks every doll naming the buyer for decay, the <c>remove_voodoo</c> port from
    /// <c>handler.c:3366</c>.
    /// </summary>
    /// <param name="world">World whose players are searched.</param>
    /// <param name="buyer">Character whose name the dolls must carry.</param>
    /// <returns>Whether any doll was found.</returns>
    /// <remarks>
    /// A doll is not taken away, it is timed: a timer of one makes <c>obj_update</c> destroy it on
    /// its next pass, which is why the priest says the curses will soon be destroyed rather than
    /// gone. A doll held by an immortal above the buyer's level is left alone, so a staff
    /// member's doll cannot be undone by its own victim.
    /// </remarks>
    public static bool RemoveDolls(MudWorld world, Character buyer)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(buyer);

        bool found = false;

        foreach (Character holder in world.Characters)
        {
            if (holder.IsNpc || (holder.IsImmortal && holder.Level > buyer.Level))
            {
                continue;
            }

            for (GameObject? item = holder.Carrying; item is not null; item = item.NextContent)
            {
                if (item.Prototype.Vnum == ObjectVnums.Voodoo
                    && ArgumentReader.Word(item.Keywords, out _)
                        .Equals(buyer.Name, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    item.Timer = 1;
                }
            }
        }

        return found;
    }

    /// <summary>Prints the two usage lines a bare or unknown <c>voodoo</c> earns.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax: voodoo <action>");
        SendToCharacter.WriteLine(context, "Actions: pin trip throw");
    }

    /// <summary>Runs one of the three actions against the player the doll names.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victimName">First keyword of the doll, which is the victim's name.</param>
    /// <param name="action">What to do to them.</param>
    private static void Work(in CommandContext context, ReadOnlySpan<char> victimName, DollAction action)
    {
        if (FindVictim(context, victimName) is not Character victim)
        {
            return;
        }

        switch (action)
        {
            case DollAction.Pin:
                SendToCharacter.WriteLine(context, PinnedLine);
                Act.Write(context, PinnedRoomLine, ActTarget.ToRoom);
                SendToCharacter.WriteLine(
                    context.For(victim),
                    "{RYou double over with a sudden pain in your gut!{x");
                Act.Write(
                    context.For(victim),
                    "$n suddenly doubles over with a look of extreme pain!",
                    ActTarget.ToRoom);
                Shield(victim);
                return;

            case DollAction.Trip:
                SendToCharacter.WriteLine(context, TrippedLine);
                Act.Write(context, TrippedRoomLine, ActTarget.ToRoom);
                SendToCharacter.WriteLine(context.For(victim), "{RYour feet slide out from under you!{x");
                SendToCharacter.WriteLine(context.For(victim), "{RYou hit the ground face first!{x");
                Act.Write(
                    context.For(victim),
                    "$n trips over $s own feet, and does a nose dive into the ground!",
                    ActTarget.ToRoom);
                Shield(victim);
                return;

            default:
                SendToCharacter.WriteLine(context, TossedLine);
                Act.Write(context, TossedRoomLine, ActTarget.ToRoom);
                Shield(victim);
                Throw(context, victim);
                return;
        }
    }

    /// <summary>
    /// Finds the player whose name the doll carries, refusing the three ways the source does.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="victimName">First keyword of the doll.</param>
    /// <returns>The victim, or null after the refusal line has been written.</returns>
    private static Character? FindVictim(in CommandContext context, ReadOnlySpan<char> victimName)
    {
        Character actor = context.Character;

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || !Visibility.CanSee(actor, other, context.World)
                || !other.Name.Equals(victimName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (other.IsImmortal && other.Level > actor.Level)
            {
                SendToCharacter.WriteLine(context, TooPowerfulLine);
                return null;
            }

            if (other.Level < MinimumVictimLevel && !actor.IsImmortal)
            {
                SendToCharacter.WriteLine(context, TooYoungLine);
                return null;
            }

            if ((other.ShieldedBy & ShieldFlags.ProtectVoodoo) != 0)
            {
                SendToCharacter.WriteLine(context, StillReelingLine);
                return null;
            }

            return other;
        }

        SendToCharacter.WriteLine(context, VictimAbsentLine);
        return null;
    }

    /// <summary>Hangs the one tick protection on the victim, which is the action's cooldown.</summary>
    /// <param name="victim">Character the doll was worked on.</param>
    private static void Shield(Character victim) =>
        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Shields,
            Type = SpellSlots.ProtectionVoodoo,
            Level = victim.Level,
            Duration = 1,
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)ShieldFlags.ProtectVoodoo,
        });

    /// <summary>The <c>throw</c> tail: a gust that either flattens the victim or moves them.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character thrown.</param>
    private static void Throw(in CommandContext context, Character victim)
    {
        if (victim.Fighting is not null
            || Roll.Percent(context.Generator) < ThrowWallChance
            || victim.InRoom is not Room from)
        {
            WriteWall(context, victim);
            return;
        }

        victim.Position = Positions.Standing;

        for (int attempt = 0; attempt < ThrowAttempts; attempt++)
        {
            int door = Roll.Bits(context.Generator, DoorRandomBits);

            if (from.Exits[door] is not Exit exit
                || exit.ToRoom is not Room destination
                || (exit.Flags & ExitFlags.Closed) != 0
                || (victim.IsNpc && (destination.Flags & RoomFlags.NoMob) != 0))
            {
                continue;
            }

            // The move is silent: the source's own quiet flag suppresses every message a step
            // makes, because the throw prints its own lines about the same move.
            MovementCommands.Move(context.For(victim), door, quiet: true, echoes: false);

            if (ReferenceEquals(victim.InRoom, from))
            {
                continue;
            }

            Act.WriteToRoom(
                context.For(victim),
                from,
                string.Concat(
                    "A sudden gust of wind picks up $n and throws $m to the ",
                    Directions.Name(door),
                    "."),
                ActTarget.ToRoom);

            SendToCharacter.WriteLine(context.For(victim), ThrownLine);
            Act.Write(context.For(victim), LandingRoomLine, ActTarget.ToRoom);
            LookCommand.Execute(context.For(victim), "auto");
            SendToCharacter.WriteLine(context.For(victim), SlamLine);
            return;
        }

        WriteWall(context, victim);
    }

    /// <summary>Writes the three lines of a throw that went nowhere.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character thrown.</param>
    private static void WriteWall(in CommandContext context, Character victim)
    {
        SendToCharacter.WriteLine(context.For(victim), ThrownLine);
        SendToCharacter.WriteLine(context.For(victim), SlamLine);
        Act.Write(context.For(victim), WallRoomLine, ActTarget.ToRoom);
    }
}
