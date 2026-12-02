// Ported from RoT 1.4 (rot14-src/src/alias.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// The <c>substitute_alias</c> port from <c>alias.c:44</c>: the prefix every line carries and
/// the alias that replaces its first word.
/// </summary>
/// <remarks>
/// <para>
/// The source runs this in the input loop, before <c>interpret</c>, so the rewrite happens once
/// and the result is interpreted normally. The same order is kept here: a line is prefixed, then
/// alias-matched, then dispatched, and neither step recurses, so an alias that expands to another
/// alias stops at the first rewrite.
/// </para>
/// <para>
/// Three words are exempt from alias matching, because they are how the player edits the very
/// things being matched: anything starting with <c>alias</c>, <c>una</c>, or <c>prefix</c>.
/// <c>prefix</c> is exempt from prefixing too, or a player could never clear their own prefix.
/// </para>
/// <para>
/// A mobile has no aliases and no prefix, so the whole pass is a player concern.
/// </para>
/// </remarks>
public static class InputSubstitution
{
    /// <summary>The longest line the source accepts once a prefix has been added.</summary>
    public const int MaxInputLength = PlayerLimits.MaxInputLength;

    /// <summary>Characters of scratch space one rewrite can need.</summary>
    public const int ScratchLength = PlayerLimits.MaxInputLength + PlayerLimits.MaxInputLength + 1;

    /// <summary>Warns that the prefix pushed the line past <see cref="MaxInputLength"/>.</summary>
    public const string PrefixTooLongLine = "Line to long, prefix not processed.";

    /// <summary>Warns that a substitution pushed the line past <see cref="MaxInputLength"/>.</summary>
    public const string AliasTooLongLine = "Alias substitution too long. Truncated.";

    /// <summary>
    /// Rewrites one input line for a character, writing any rewrite into
    /// <paramref name="scratch"/>.
    /// </summary>
    /// <param name="character">Character whose prefix and aliases apply.</param>
    /// <param name="line">Line as typed.</param>
    /// <param name="scratch">Scratch buffer of at least <see cref="ScratchLength"/> characters.</param>
    /// <param name="warning">
    /// Set when the prefix or a substitution overflowed <see cref="MaxInputLength"/>, so the
    /// caller can print the source's warning.
    /// </param>
    /// <returns>
    /// The line to interpret. It points at <paramref name="line"/> when nothing applied and at
    /// <paramref name="scratch"/> otherwise, so it is only valid until the scratch is reused.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="scratch"/> is too small.</exception>
    public static ReadOnlySpan<char> Apply(
        Character character,
        ReadOnlySpan<char> line,
        Span<char> scratch,
        out SubstitutionWarning warning)
    {
        ArgumentNullException.ThrowIfNull(character);

        warning = SubstitutionWarning.None;

        if (scratch.Length < ScratchLength)
        {
            throw new ArgumentException($"Scratch must hold {ScratchLength} characters.", nameof(scratch));
        }

        if (character.IsNpc)
        {
            return line;
        }

        ReadOnlySpan<char> text = line;
        int offset = 0;

        if (character.Prefix.Length > 0
            && !text.StartsWith("prefix", StringComparison.OrdinalIgnoreCase))
        {
            if (character.Prefix.Length + text.Length > MaxInputLength)
            {
                warning = SubstitutionWarning.PrefixTooLong;
            }
            else
            {
                text = Join(character.Prefix, text, scratch, 0);
                offset = character.Prefix.Length + 1;
            }
        }

        if (character.Aliases.Count == 0
            || text.StartsWith("alias", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("una", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("prefix", StringComparison.OrdinalIgnoreCase))
        {
            return text;
        }

        foreach (CommandAlias alias in character.Aliases)
        {
            if (!text.StartsWith(alias.Name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int length = 0;
            while (length < text.Length && !char.IsWhiteSpace(text[length]))
            {
                length++;
            }

            ReadOnlySpan<char> word = text[..length];
            ReadOnlySpan<char> rest = text[length..].TrimStart();

            // The table is ordered and the source stops at the first entry whose *name* equals
            // the first word, which is why a longer word is not a match even though it starts
            // with the alias.
            if (!word.Equals(alias.Name, StringComparison.OrdinalIgnoreCase))
            {
                if (line.Length > MaxInputLength)
                {
                    warning = SubstitutionWarning.AliasTooLong;
                }

                continue;
            }

            return Join(alias.Substitution, rest, scratch, offset);
        }

        return text;
    }

    /// <summary>Whether an alias name is one the source refuses to store.</summary>
    /// <param name="text">Candidate name.</param>
    /// <returns>Whether the name collides with the commands that edit aliases.</returns>
    /// <remarks>
    /// <c>do_alias</c> refuses a name starting with <c>una</c> or equal to <c>alias</c>, because
    /// either would make the editing commands unreachable.
    /// </remarks>
    public static bool IsReservedName(ReadOnlySpan<char> text) =>
        text.StartsWith("una", StringComparison.OrdinalIgnoreCase)
        || text.Equals("alias", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a substitution would shadow the commands that edit aliases.</summary>
    /// <param name="text">Candidate substitution.</param>
    /// <returns>Whether the substitution is refused, the <c>delete</c> and <c>prefix</c> tests of <c>do_alias</c>.</returns>
    public static bool IsReservedSubstitution(ReadOnlySpan<char> text) =>
        text.StartsWith("delete", StringComparison.OrdinalIgnoreCase)
        || text.StartsWith("prefix", StringComparison.OrdinalIgnoreCase);

    // Writes "<head> <tail>" at an offset that may already hold the head of the line, so a
    // rewrite that follows a prefix does not copy the prefix twice.
    private static ReadOnlySpan<char> Join(
        ReadOnlySpan<char> head,
        ReadOnlySpan<char> tail,
        Span<char> scratch,
        int offset)
    {
        head.CopyTo(scratch[offset..]);
        int written = offset + head.Length;

        scratch[written++] = ' ';
        tail.CopyTo(scratch[written..]);
        written += tail.Length;

        return scratch[..written];
    }
}

/// <summary>What went wrong during a rewrite, if anything.</summary>
public enum SubstitutionWarning : byte
{
    /// <summary>The line was accepted as it stood, or rewritten in full.</summary>
    None = 0,

    /// <summary>The prefix would have pushed the line past the cap, so it was not added.</summary>
    PrefixTooLong = 1,

    /// <summary>The line was already past the cap when an alias nearly matched.</summary>
    AliasTooLong = 2,
}
