// Ported from RoT 1.4 (rot14-src/src/mob_cmds.c, the do_mp* statement bodies).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.MobCmds;

/// <summary>
/// The <c>mob_interpret</c> statements: everything a MobProg may do that an ordinary command may
/// not, plus the two staff inspectors.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each body keeps the source's refusal order and its silence: most of these answer nothing at
/// all when the argument is wrong, because a MobProg author is expected to have checked first.
/// The malformed cases the C logs as a bug stay silent here, since the port has no bug file on
/// the pulse thread and a builder never sees the line either way.
/// </para>
/// <para>
/// <c>mob call</c> is the one statement that needs more than the command context: it re-enters
/// the program engine, which lives in <c>RotMud.Scripting</c> behind the runtime the host built.
/// It is therefore the only statement that takes the runtime, and a builder who types
/// <c>mob call</c> from the command line reaches the source's invalid-program branch and does
/// nothing.
/// </para>
/// </remarks>
public static partial class MobStatements
{
    /// <summary>Starts a fight with a player in the room, the <c>do_mpkill</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim name.</param>
    public static void Kill(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (argument.IsEmpty)
        {
            return;
        }

        if (Target(context, argument) is not Character victim)
        {
            return;
        }

        if (ReferenceEquals(victim, character)
            || victim.IsNpc
            || character.Position == Positions.Fighting)
        {
            return;
        }

        if ((character.AffectedBy & AffectedBy.Charm) != 0
            && ReferenceEquals(character.Master, victim))
        {
            return;
        }

        Fight(context).MultiHit(character, victim, AttackTable.TypeUndefined);
    }

    /// <summary>Helps whoever a room character is fighting, the <c>do_mpassist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the character to help.</param>
    public static void Assist(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (argument.IsEmpty)
        {
            return;
        }

        if (Target(context, argument) is not Character victim)
        {
            return;
        }

        if (ReferenceEquals(victim, character)
            || character.Fighting is not null
            || victim.Fighting is not Character opponent)
        {
            return;
        }

        Fight(context).MultiHit(character, opponent, AttackTable.TypeUndefined);
    }

    /// <summary>Causes unconditional damage, the <c>do_mpdamage</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target or <c>all</c>, the two bounds, and an optional <c>kill</c>.</param>
    public static void Damage(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> target = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> min = ArgumentReader.Word(rest, out ReadOnlySpan<char> rest2);
        ReadOnlySpan<char> max = ArgumentReader.Word(rest2, out ReadOnlySpan<char> rest3);
        ReadOnlySpan<char> kill = ArgumentReader.Word(rest3, out _);

        if (target.IsEmpty)
        {
            return;
        }

        bool everyone = target.Equals("all", StringComparison.OrdinalIgnoreCase);
        Character? victim = everyone ? null : Target(context, target);

        if (!everyone && victim is null)
        {
            return;
        }

        if (!MobProgRuntime.IsNumber(min) || !MobProgRuntime.IsNumber(max))
        {
            return;
        }

        int low = (int)MobProgRuntime.ParseNumber(min);
        int high = (int)MobProgRuntime.ParseNumber(max);
        bool fatal = !kill.IsEmpty;
        Fight fight = Fight(context);

        if (!everyone)
        {
            Strike(fight, context, victim!, low, high, fatal);
            return;
        }

        Character? occupant = character.InRoom?.People;

        while (occupant is not null)
        {
            Character? next = occupant.NextInRoom;

            if (!ReferenceEquals(occupant, character))
            {
                Strike(fight, context, occupant, low, high, fatal);
            }

            occupant = next;
        }
    }

    /// <summary>Makes the mobile walk away, the <c>do_mpflee</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <remarks>
    /// The source refuses when the mobile is <em>already</em> fighting, which reads backwards and
    /// is what the file does: <c>if (ch-&gt;fighting != NULL) return;</c>. It is kept, because a
    /// program that wants a mobile to disengage would notice a change here.
    /// </remarks>
    public static void Flee(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character character = context.Character;

        if (character.Fighting is not null || character.InRoom is not Room origin)
        {
            return;
        }

        for (int attempt = 0; attempt < 6; attempt++)
        {
            int door = Roll.Bits(context.Generator, 3);

            if (door > 5)
            {
                // number_door() is number_mm() & 7, which reaches six and seven where no exit
                // exists; the port treats those as a door that is not there rather than reading
                // past the array.
                continue;
            }

            if (origin.Exits[door] is not Exit exit
                || exit.ToRoom is not Room destination
                || (exit.Flags & ExitFlags.Closed) != 0
                || (character.IsNpc && (destination.Flags & RoomFlags.NoMob) != 0))
            {
                continue;
            }

            MovementCommands.Move(context, door, quiet: false);

            if (!ReferenceEquals(character.InRoom, origin))
            {
                return;
            }
        }
    }

    /// <summary>One damage roll against one victim, the shared half of <c>do_mpdamage</c>.</summary>
    private static void Strike(
        Fight fight,
        in CommandContext context,
        Character victim,
        int low,
        int high,
        bool fatal)
    {
        int damage = Roll.Range(context.Generator, low, high);

        if (!fatal)
        {
            damage = Math.Min(victim.Vitals.Hit, damage);
        }

        fight.Damage(victim, victim, damage, AttackTable.TypeUndefined, DamageClass.None, false);
    }
}
