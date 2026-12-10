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
    /// <summary>
    /// Prints the argument into every room adjacent to the mobile, the <c>do_mpasound</c> port.
    /// </summary>
    /// <param name="context">Command context, addressed at the mobile.</param>
    /// <param name="argument">Line to echo.</param>
    /// <remarks>
    /// The source clears <c>MOBtrigger</c> around the echo so the line cannot start another
    /// program in the room that hears it. That guard is <see cref="MobTriggerGuard"/>, which the
    /// act trigger reads.
    /// </remarks>
    public static void Asound(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty || context.Character.InRoom is not Room room)
        {
            return;
        }

        for (int door = 0; door < 6; door++)
        {
            if (room.Exits[door]?.ToRoom is not Room destination
                || ReferenceEquals(destination, room))
            {
                continue;
            }

            bool previous = MobTriggerGuard.Disable(context.World);

            try
            {
                Act.WriteToRoom(context, destination, argument, ActTarget.ToRoom);
            }
            finally
            {
                MobTriggerGuard.Restore(context.World, previous);
            }
        }
    }

    /// <summary>Prints the argument to every player in the world, the <c>do_mpgecho</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to print.</param>
    public static void GlobalEcho(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty)
        {
            return;
        }

        foreach (Character player in context.World.Characters)
        {
            if (!player.IsNpc)
            {
                Echo(context, player, argument);
            }
        }
    }

    /// <summary>Prints the argument to every player in the mobile's area, the <c>do_mpzecho</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to print.</param>
    public static void AreaEcho(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty || context.Character.InRoom?.Area is not Area area)
        {
            return;
        }

        foreach (Character player in context.World.Characters)
        {
            if (!player.IsNpc && ReferenceEquals(player.InRoom?.Area, area))
            {
                Echo(context, player, argument);
            }
        }
    }

    /// <summary>Prints the argument to the room, the <c>do_mpecho</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to print.</param>
    public static void Echo(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        if (!argument.IsEmpty)
        {
            Act.Write(context, argument, ActTarget.ToRoom);
        }
    }

    /// <summary>Prints the argument to the room except one character, the <c>do_mpechoaround</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim name and the line.</param>
    public static void EchoAround(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty)
        {
            return;
        }

        if (Target(context, word) is not Character victim)
        {
            return;
        }

        Act.Write(context, rest, ActTarget.ToNotVictim, victim);
    }

    /// <summary>Prints the argument to one character, the <c>do_mpechoat</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim name and the line.</param>
    public static void EchoAt(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty || rest.IsEmpty)
        {
            return;
        }

        if (Target(context, word) is not Character victim)
        {
            return;
        }

        Act.Write(context, rest, ActTarget.ToVictim, victim);
    }

    /// <summary>Writes an echo to one character, with the staff prefix the source uses.</summary>
    private static void Echo(in CommandContext context, Character recipient, ReadOnlySpan<char> line)
    {
        if (recipient.IsImmortal)
        {
            SendToCharacter.Write(context, recipient, "Mob echo> ");
        }

        SendToCharacter.WriteLine(context, recipient, line);
    }
}
