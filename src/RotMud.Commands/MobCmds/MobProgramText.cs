// Ported from RoT 1.4 (ROT1_4Src/src/mob_prog.c, expand_arg).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Buffers;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;

namespace RotMud.Commands.MobCmds;

/// <summary>
/// The <c>$</c> token expansion a MobProg line gets before it reaches the interpreter, the
/// <c>expand_arg</c> port from <c>mob_prog.c:659</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source writes into a <c>MAX_STRING_LENGTH</c> stack buffer and the caller then interprets
/// it, so the expansion never outlives the statement. <see cref="Expand"/> is the same shape: a
/// pooled buffer behind a <see cref="ref struct"/> the caller disposes, and the interpreter is
/// handed a span over it. A mob program speaks on every trigger, so allocating a string per line
/// would be the one allocation in the engine's scripting path.
/// </para>
/// <para>
/// The buffer is the source's own bound. A <c>$N</c> can be longer than the token it replaces, so
/// an expansion that would overrun stops rather than growing: the C would run past the end of the
/// buffer instead, which is the one behaviour here that is deliberately not copied.
/// </para>
/// <para>
/// Only the tokens the source implements are here, and they are the whole of <c>expand_arg</c>:
/// <c>$i $I $n $N $t $T $r $R $q $Q $j $e $E $J $X $k $m $M $K $Y $l $s $S $L $Z $o $O $p $P</c>.
/// A token the source does not know prints <c> &lt;@@@&gt; </c> there and is kept here, because a
/// builder sees it and fixes the program.
/// </para>
/// </remarks>
public static class MobProgramText
{
    /// <summary>The source's <c>MAX_STRING_LENGTH</c>, which bounds one expanded line.</summary>
    public const int MaxLineLength = 4608;

    private static readonly string[] HeShe = ["it", "he", "she"];
    private static readonly string[] HimHer = ["it", "him", "her"];
    private static readonly string[] HisHer = ["its", "his", "her"];

    private const string Someone = "someone";
    private const string Something = "something";
    private const string Someones = "someone's";
    private const string BadToken = " <@@@> ";

    /// <summary>
    /// Expands every <c>$</c> token in a line, the <c>expand_arg</c> port.
    /// </summary>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="world">Live world, used for the visibility the source applies.</param>
    /// <param name="format">Line as written, with its <c>$</c> tokens.</param>
    /// <returns>The expanded text, which the caller must dispose.</returns>
    public static ExpandedLine Expand(ProgContext context, MudWorld world, ReadOnlySpan<char> format)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(world);

        if (format.IsEmpty)
        {
            return ExpandedLine.Empty();
        }

        char[] buffer = ArrayPool<char>.Shared.Rent(
            Math.Min(MaxLineLength, Math.Max(format.Length * 2, 64)));

        // A pooled array is at least the size asked for and often larger, so the bound has to be
        // applied to the slice rather than left to the rent.
        int bound = Math.Min(MaxLineLength, buffer.Length);
        int written = ExpandInto(context, world, format, buffer.AsSpan(0, bound));

        return new ExpandedLine(buffer, written);
    }

    private static int ExpandInto(
        ProgContext context,
        MudWorld world,
        ReadOnlySpan<char> format,
        Span<char> destination)
    {
        Character mob = context.Character;
        Character? ch = context.Victim;
        Character? rch = null;
        int point = 0;

        for (int index = 0; index < format.Length && point < destination.Length; index++)
        {
            if (format[index] != '$')
            {
                destination[point++] = format[index];
                continue;
            }

            if (++index >= format.Length)
            {
                break;
            }

            ReadOnlySpan<char> word = Token(
                format[index],
                context,
                world,
                mob,
                ch,
                ref rch);

            for (int source = 0; source < word.Length && point < destination.Length; source++)
            {
                destination[point++] = word[source];
            }
        }

        return point;
    }

    /// <summary>Resolves one token, which is one case of the source's switch.</summary>
    /// <param name="code">Token letter after the <c>$</c>.</param>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="world">Live world, for the visibility test.</param>
    /// <param name="mob">Mobile the program belongs to.</param>
    /// <param name="ch">Character the program acts on, <c>expand_arg</c>'s <c>ch</c>.</param>
    /// <param name="rch">The random character, computed once per call.</param>
    private static ReadOnlySpan<char> Token(
        char code,
        ProgContext context,
        MudWorld world,
        Character mob,
        Character? ch,
        ref Character? rch)
    {
        // expand_arg takes two character arguments and they are not interchangeable: `ch` is what
        // fired the trigger and `arg2` is the trigger's own second argument, which is where `$t`,
        // `$T`, `$e`, `$E`, `$m`, `$M`, `$s`, and `$S` read from (mob_prog.c:659, the `vch` local).
        Character? vch = context.SecondaryCharacter;

        switch (code)
        {
            case 'i':
                return FirstWord(mob.Name);

            case 'I':
                return mob.ShortDescription;

            case 'n':
                return ch is not null && Visibility.CanSee(mob, ch, world)
                    ? Capitalised(FirstWord(ch.Name))
                    : Someone;

            case 'N':
                return ch is not null && Visibility.CanSee(mob, ch, world) ? LongNameOf(ch) : Someone;

            case 't':
                return vch is not null && Visibility.CanSee(mob, vch, world)
                    ? Capitalised(FirstWord(vch.Name))
                    : Someone;

            case 'T':
                return vch is not null && Visibility.CanSee(mob, vch, world) ? LongNameOf(vch) : Someone;

            case 'r':
                rch ??= RandomCharacter(context, world);
                return rch is not null && Visibility.CanSee(mob, rch, world)
                    ? Capitalised(FirstWord(rch.Name))
                    : Someone;

            case 'R':
                rch ??= RandomCharacter(context, world);
                // The source reads ch here rather than rch, which is a bug it has always had.
                return rch is not null && Visibility.CanSee(mob, rch, world) && ch is not null
                    ? LongNameOf(ch)
                    : Someone;

            case 'q':
                return mob.ProgTarget is not null && Visibility.CanSee(mob, mob.ProgTarget, world)
                    ? Capitalised(FirstWord(mob.ProgTarget.Name))
                    : Someone;

            case 'Q':
                return mob.ProgTarget is not null && Visibility.CanSee(mob, mob.ProgTarget, world)
                    ? LongNameOf(mob.ProgTarget)
                    : Someone;

            case 'j':
                return HeShe[Clamp(mob.Sex)];

            case 'e':
                return Pronoun(ch, world, mob, HeShe, Someone);

            case 'E':
                return Pronoun(vch, world, mob, HeShe, Someone);

            case 'J':
                rch ??= RandomCharacter(context, world);
                return Pronoun(rch, world, mob, HeShe, Someone);

            case 'X':
                return Pronoun(mob.ProgTarget, world, mob, HeShe, Someone);

            case 'k':
                return HimHer[Clamp(mob.Sex)];

            case 'm':
                return Pronoun(ch, world, mob, HimHer, Someone);

            case 'M':
                return Pronoun(vch, world, mob, HimHer, Someone);

            case 'K':
                rch ??= RandomCharacter(context, world);
                return Pronoun(rch, world, mob, HimHer, Someone);

            case 'Y':
                return Pronoun(mob.ProgTarget, world, mob, HimHer, Someone);

            case 'l':
                return HisHer[Clamp(mob.Sex)];

            case 's':
                return Pronoun(ch, world, mob, HisHer, Someones);

            case 'S':
                return Pronoun(vch, world, mob, HisHer, Someones);

            case 'L':
                rch ??= RandomCharacter(context, world);
                return Pronoun(rch, world, mob, HisHer, Someones);

            case 'Z':
                return Pronoun(mob.ProgTarget, world, mob, HisHer, Someones);

            case 'o':
                return context.PrimaryObject is GameObject primary
                    && Visibility.CanSeeObject(mob, primary, world)
                        ? FirstWord(primary.Keywords)
                        : Something;

            case 'O':
                return context.PrimaryObject is GameObject primaryObject
                    && Visibility.CanSeeObject(mob, primaryObject, world)
                        ? primaryObject.ShortDescription
                        : Something;

            case 'p':
                return context.SecondaryObject is GameObject secondary
                    && Visibility.CanSeeObject(mob, secondary, world)
                        ? FirstWord(secondary.Keywords)
                        : Something;

            case 'P':
                return context.SecondaryObject is GameObject secondaryObject
                    && Visibility.CanSeeObject(mob, secondaryObject, world)
                        ? secondaryObject.ShortDescription
                        : Something;

            default:
                return BadToken;
        }
    }

    /// <summary>
    /// A pronoun for one character, or the source's fallback when it is absent or unseen.
    /// </summary>
    private static ReadOnlySpan<char> Pronoun(
        Character? target,
        MudWorld world,
        Character mob,
        string[] table,
        string fallback) =>
        target is not null && Visibility.CanSee(mob, target, world) ? table[Clamp(target.Sex)] : fallback;

    /// <summary>
    /// The source's <c>get_random_char</c>: a visible player in the mobile's room, chosen by the
    /// highest percentage roll, or null when nobody qualifies.
    /// </summary>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="world">Live world, for the visibility test.</param>
    /// <returns>The chosen character, or null.</returns>
    private static Character? RandomCharacter(ProgContext context, MudWorld world)
    {
        Character mob = context.Character;
        Character? picked = null;
        int highest = 0;

        for (Character? occupant = mob.InRoom?.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            if (ReferenceEquals(occupant, mob)
                || occupant.IsNpc
                || !Visibility.CanSee(mob, occupant, world))
            {
                continue;
            }

            int roll = Roll.Percent(context.Generator);

            if (roll > highest)
            {
                picked = occupant;
                highest = roll;
            }
        }

        return picked;
    }

    /// <summary>The source's <c>URANGE(0, sex, 2)</c>.</summary>
    private static int Clamp(int sex) => sex < 0 ? 0 : sex > 2 ? 2 : sex;

    /// <summary>The first word of a keyword list, which is what <c>one_argument</c> leaves.</summary>
    private static ReadOnlySpan<char> FirstWord(string text)
    {
        ReadOnlySpan<char> span = text.AsSpan().TrimStart();

        for (int index = 0; index < span.Length; index++)
        {
            if (char.IsWhiteSpace(span[index]))
            {
                return span[..index];
            }
        }

        return span;
    }

    /// <summary>How a character reads in a line: a mobile's short description, a player's name.</summary>
    private static ReadOnlySpan<char> LongNameOf(Character character) =>
        character.IsNpc ? character.ShortDescription : character.Name;

    private static ReadOnlySpan<char> Capitalised(ReadOnlySpan<char> word) =>
        VerbText.Capitalise(word);
}

/// <summary>
/// One expanded line over a pooled buffer, the caller's <c>using</c> statement returning it.
/// </summary>
/// <remarks>
/// A <c>ref struct</c> because it holds a span: the buffer can never escape the statement that
/// produced it, which is exactly the lifetime the source's stack buffer has.
/// </remarks>
public readonly ref struct ExpandedLine
{
    private readonly char[]? _buffer;

    internal ExpandedLine(char[] buffer, int length)
    {
        _buffer = buffer;
        Text = buffer.AsSpan(0, length);
    }

    /// <summary>The expanded text.</summary>
    public ReadOnlySpan<char> Text { get; }

    /// <summary>An empty line, which rents nothing.</summary>
    internal static ExpandedLine Empty() => default;

    /// <summary>Returns the buffer to the pool.</summary>
    public void Dispose()
    {
        if (_buffer is not null)
        {
            ArrayPool<char>.Shared.Return(_buffer);
        }
    }
}
