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
    /// <summary>Forces one character or the room, the <c>do_mpforce</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target, or <c>all</c>, then the command.</param>
    public static void Force(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (name.IsEmpty || rest.IsEmpty)
        {
            return;
        }

        int trust = TrustResolver.Resolve(character);

        if (name.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            foreach (Character candidate in context.World.Characters)
            {
                if (ReferenceEquals(candidate.InRoom, character.InRoom)
                    && TrustResolver.Resolve(candidate) < trust
                    && Visibility.CanSee(character, candidate, context.World))
                {
                    new Interpreter().Execute(context.For(candidate), rest);
                }
            }

            return;
        }

        if (Target(context, name) is not Character victim || ReferenceEquals(victim, character))
        {
            return;
        }

        new Interpreter().Execute(context.For(victim), rest);
    }

    /// <summary>Forces a whole group, the <c>do_mpgforce</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Group member name, then the command.</param>
    public static void GroupForce(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (name.IsEmpty || rest.IsEmpty)
        {
            return;
        }

        if (Target(context, name) is not Character victim || ReferenceEquals(victim, character))
        {
            return;
        }

        Character? occupant = victim.InRoom?.People;

        while (occupant is not null)
        {
            Character? next = occupant.NextInRoom;

            if (CombatMath.IsSameGroup(victim, occupant))
            {
                new Interpreter().Execute(context.For(occupant), rest);
            }

            occupant = next;
        }
    }

    /// <summary>Forces every mobile of a vnum, the <c>do_mpvforce</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Mobile vnum, then the command.</param>
    public static void VnumForce(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty || rest.IsEmpty || !MobProgRuntime.IsNumber(word))
        {
            return;
        }

        int vnum = (int)MobProgRuntime.ParseNumber(word);

        foreach (Character candidate in context.World.Characters)
        {
            if (candidate.IsNpc
                && candidate.Prototype?.Vnum == vnum
                && !ReferenceEquals(candidate, character)
                && candidate.Fighting is null)
            {
                new Interpreter().Execute(context.For(candidate), rest);
            }
        }
    }
}
