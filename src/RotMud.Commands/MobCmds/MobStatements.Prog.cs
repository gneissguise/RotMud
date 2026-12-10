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
    /// <summary>Casts a spell with no mana cost, the <c>do_mpcast</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Spell name, then an optional target.</param>
    /// <remarks>
    /// The source calls the routine directly and checks almost nothing beyond the target kind, so
    /// a program is expected to have done its own checks. A spell row the port has no routine for
    /// does nothing, which is the same shape as the source's <c>spell_null</c>.
    /// </remarks>
    public static void Cast(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> spellWord = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> targetWord = ArgumentReader.Word(rest, out _);

        if (spellWord.IsEmpty)
        {
            return;
        }

        int skill = SkillTable.Lookup(spellWord);

        if (skill < 0)
        {
            return;
        }

        Character? victim = targetWord.IsEmpty ? null : Target(context, targetWord);
        GameObject? item = targetWord.IsEmpty ? null : ObjectSearch.FindHere(character, targetWord);

        Character? castOn;
        GameObject? castItem = null;

        switch (SkillTable.TargetOf(skill))
        {
            case SpellTargets.Ignore:
                castOn = null;
                break;

            case SpellTargets.CharOffensive:
                if (victim is null || ReferenceEquals(victim, character))
                {
                    return;
                }

                castOn = victim;
                break;

            case SpellTargets.CharDefensive:
                castOn = victim ?? character;
                break;

            case SpellTargets.CharSelf:
                castOn = character;
                break;

            case SpellTargets.ObjectOrCharDefensive:
            case SpellTargets.ObjectOrCharOffensive:
            case SpellTargets.ObjectInventory:
                if (item is null)
                {
                    return;
                }

                castOn = null;
                castItem = item;
                break;

            default:
                return;
        }

        if (RotMud.Commands.Spells.Spells.Find(skill) is not SpellRoutine routine)
        {
            return;
        }

        SpellContext spell = new(context.World, context.Sink, context.Generator, Fight(context));

        routine(in spell, skill, character.Level, character, castOn, castItem);
    }

    /// <summary>Remembers a target for <c>$q</c>, the <c>do_mpremember</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Character name.</param>
    public static void Remember(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (!word.IsEmpty)
        {
            context.Character.ProgTarget = WorldSearch.FindCharacter(context, word);
        }
    }

    /// <summary>Forgets the remembered target, the <c>do_mpforget</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Forget(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        _ = argument;

        context.Character.ProgTarget = null;
    }

    /// <summary>Arms the delay trigger, the <c>do_mpdelay</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Pulse count.</param>
    public static void Delay(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (MobProgRuntime.IsNumber(word))
        {
            context.Character.ProgDelay = (int)MobProgRuntime.ParseNumber(word);
        }
    }

    /// <summary>Disarms the delay trigger, the <c>do_mpcancel</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Cancel(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        _ = argument;

        context.Character.ProgDelay = -1;
    }

    /// <summary>Calls another program, the <c>do_mpcall</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Program vnum, then a victim and two objects.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Call(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty)
        {
            return;
        }

        ReadOnlySpan<char> victimWord = ArgumentReader.Word(rest, out ReadOnlySpan<char> rest2);
        ReadOnlySpan<char> firstWord = ArgumentReader.Word(rest2, out ReadOnlySpan<char> rest3);
        ReadOnlySpan<char> secondWord = ArgumentReader.Word(rest3, out _);

        Character? victim = null;
        GameObject? first = null;
        GameObject? second = null;

        if (!victimWord.IsEmpty)
        {
            victim = Target(context, victimWord);
        }

        if (!firstWord.IsEmpty)
        {
            first = ObjectSearch.FindHere(character, firstWord);
        }

        if (!secondWord.IsEmpty)
        {
            second = ObjectSearch.FindHere(character, secondWord);
        }

        ProgContext invocation = new()
        {
            Character = character,
            Victim = victim,
            Room = character.InRoom,
            Runtime = runtime,
        };

        runtime?.Call(invocation, (int)MobProgRuntime.ParseNumber(word), victim, first, second);
    }
}
