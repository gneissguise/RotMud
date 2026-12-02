// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;

namespace RotMud.Commands.Spells;

/// <summary>
/// The <c>say_spell</c> port from <c>magic.c:141</c>: the incantation the room hears.
/// </summary>
/// <remarks>
/// <para>
/// A classmate hears the spell's real name and everyone else hears the same words run through
/// a syllable substitution table. That is the source's whole language system, and it is why a
/// mage can shout their spell in a crowded room without giving it away.
/// </para>
/// <para>
/// The substitution walks the spell name from the front, preferring the longest syllable that
/// matches, and falls back to a letter-for-letter table. Building it in a stack buffer keeps
/// the cast path free of allocation.
/// </para>
/// </remarks>
public static class SaySpell
{
    /// <summary>Longest substituted incantation the buffer holds.</summary>
    private const int IncantationLength = 256;

    private static readonly (string Old, string New)[] Syllables =
    [
        (" ", " "),
        ("ar", "abra"),
        ("au", "kada"),
        ("bless", "fido"),
        ("blind", "nose"),
        ("bur", "mosa"),
        ("cu", "judi"),
        ("de", "oculo"),
        ("en", "unso"),
        ("light", "dies"),
        ("lo", "hi"),
        ("mor", "zak"),
        ("move", "sido"),
        ("ness", "lacri"),
        ("ning", "illa"),
        ("per", "duda"),
        ("ra", "gru"),
        ("fresh", "ima"),
        ("re", "candus"),
        ("son", "sabru"),
        ("tect", "infra"),
        ("tri", "cula"),
        ("ven", "nofo"),
        ("a", "a"),
        ("b", "b"),
        ("c", "q"),
        ("d", "e"),
        ("e", "z"),
        ("f", "y"),
        ("g", "o"),
        ("h", "p"),
        ("i", "u"),
        ("j", "y"),
        ("k", "t"),
        ("l", "r"),
        ("m", "w"),
        ("n", "i"),
        ("o", "a"),
        ("p", "s"),
        ("q", "d"),
        ("r", "f"),
        ("s", "g"),
        ("t", "h"),
        ("u", "j"),
        ("v", "z"),
        ("w", "x"),
        ("x", "n"),
        ("y", "l"),
        ("z", "k"),
    ];

    /// <summary>
    /// Announces a spell to everyone in the room but the caster.
    /// </summary>
    /// <param name="context">Spell context.</param>
    /// <param name="skill">Spell being cast.</param>
    /// <param name="caster">Character casting.</param>
    /// <exception cref="ArgumentNullException"><paramref name="caster"/> is null.</exception>
    public static void Announce(in SpellContext context, int skill, Character caster)
    {
        ArgumentNullException.ThrowIfNull(caster);

        if (caster.InRoom is not Room room)
        {
            return;
        }

        ReadOnlySpan<char> realName = SkillTable.NameOf(skill);

        Span<char> incantation = stackalloc char[IncantationLength];
        int incantationLength = BuildIncantation(realName, incantation);

        Span<char> message = stackalloc char[IncantationLength];
        PhraseBuilder phrase = new(message);

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, caster) || other.Position < Positions.Resting)
            {
                continue;
            }

            phrase.Clear();
            phrase.Append("$n utters the words, '");

            if (other.Class == caster.Class)
            {
                phrase.Append(realName);
            }
            else
            {
                phrase.Append(incantation[..incantationLength]);
            }

            phrase.Append("'.");

            Act.Write(context.For(caster), phrase.Text, ActTarget.ToVictim, other);
        }
    }

    /// <summary>The substituted words for a spell name.</summary>
    /// <param name="name">Spell name.</param>
    /// <returns>The incantation, which may be empty for an unknown name.</returns>
    public static string IncantationOf(ReadOnlySpan<char> name)
    {
        Span<char> buffer = stackalloc char[IncantationLength];
        int written = BuildIncantation(name, buffer);
        return new string(buffer[..written]);
    }

    /// <summary>
    /// Fills a buffer with the syllable substitution, matching the source's greedy scan.
    /// </summary>
    /// <returns>How many characters were written.</returns>
    private static int BuildIncantation(ReadOnlySpan<char> name, Span<char> buffer)
    {
        int written = 0;
        int index = 0;

        while (index < name.Length && written < buffer.Length)
        {
            int consumed = 1;

            foreach ((string old, string replacement) in Syllables)
            {
                if (old.Length > name.Length - index
                    || !name[index..].StartsWith(old, StringComparison.Ordinal))
                {
                    continue;
                }

                int room = buffer.Length - written;
                ReadOnlySpan<char> piece = replacement.AsSpan(0, Math.Min(replacement.Length, room));
                piece.CopyTo(buffer[written..]);
                written += piece.Length;
                consumed = old.Length;
                break;
            }

            index += consumed;
        }

        return written;
    }
}
