// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Money;

/// <summary>
/// The <c>do_split</c> port from <c>act_comm.c:3019</c>: share coins with the group.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The three arguments are silver, gold, and platinum, in that order, because silver is the
/// base unit. Each metal is divided by the member count, and the remainder is broken down
/// into the next metal down, so a group of three splitting ten platinum still hands out every
/// coin. The splitter keeps the loose silver.
/// </para>
/// <para>
/// The arithmetic ends where <c>do_split</c> ends: the bribe trigger belongs to <c>do_give</c>
/// alone, so there is nothing of the source left over in this verb.
/// </para>
/// </remarks>
public static class SplitCommand
{
    /// <summary>Runs <c>split</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Silver, then optional gold and platinum.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> silverWord = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> goldWord = ArgumentReader.Word(rest, out ReadOnlySpan<char> last);
        ReadOnlySpan<char> platinumWord = ArgumentReader.Word(last, out _);

        if (silverWord.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Split how much?");
            return;
        }

        Split(
            context,
            Number(silverWord),
            Number(goldWord),
            Number(platinumWord));
    }

    /// <summary>
    /// Shares an exact purse, which is what <c>get</c> calls when auto-split is on, and what a
    /// sacrifice hands its coins back to.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="silver">Silver to share.</param>
    /// <param name="gold">Gold to share.</param>
    /// <param name="platinum">Platinum to share.</param>
    /// <exception cref="ArgumentNullException">The context is default, which cannot happen here.</exception>
    /// <remarks>
    /// This is the body of <c>do_split</c> after the argument parsing, exposed so the coin
    /// pickup can reuse it without formatting a command line.
    /// </remarks>
    public static void Split(in CommandContext context, int silver, int gold, int platinum)
    {
        Character actor = context.Character;

        if (platinum < 0 || gold < 0 || silver < 0)
        {
            SendToCharacter.WriteLine(context, "Your group wouldn't like that.");
            return;
        }

        if (platinum == 0 && gold == 0 && silver == 0)
        {
            SendToCharacter.WriteLine(context, "You hand out zero coins, but no one notices.");
            return;
        }

        Currency total = new(platinum, gold, silver);

        if (actor.Currency.TotalSilver < total.TotalSilver)
        {
            SendToCharacter.WriteLine(context, "You don't have that much to split.");
            return;
        }

        if (actor.InRoom is not Room room)
        {
            return;
        }

        int members = 0;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (CombatMath.IsSameGroup(other, actor) && (other.AffectedBy & AffectedBy.Charm) == 0)
            {
                members++;
            }
        }

        if (members < 2)
        {
            SendToCharacter.WriteLine(context, "Just keep it all.");
            return;
        }

        int sharePlatinum = platinum / members;
        int extraPlatinum = platinum % members;

        gold += extraPlatinum * (int)Currency.GoldPerPlatinum;
        int shareGold = gold / members;
        int extraGold = gold % members;

        silver += extraGold * (int)Currency.SilverPerGold;
        int shareSilver = silver / members;
        int extraSilver = silver % members;

        if (sharePlatinum == 0 && shareGold == 0 && shareSilver == 0)
        {
            SendToCharacter.WriteLine(context, "Don't even bother, cheapskate.");
            return;
        }

        actor.Currency -= new Currency(platinum - extraPlatinum, gold - extraGold, silver);
        actor.Currency += new Currency(sharePlatinum, shareGold, shareSilver + extraSilver);

        Span<char> buffer = stackalloc char[160];
        PhraseBuilder phrase = new(buffer);

        if (sharePlatinum > 0)
        {
            phrase.Clear();
            phrase.Append("You split ");
            phrase.Append(platinum - extraPlatinum);
            phrase.Append(" platinum coins. Your share is ");
            phrase.Append(sharePlatinum);
            phrase.Append(" platinum.");
            SendToCharacter.WriteLine(context, phrase.Text);
        }

        if (shareGold > 0)
        {
            phrase.Clear();
            phrase.Append("You split ");
            phrase.Append(gold - extraGold);
            phrase.Append(" gold coins. Your share is ");
            phrase.Append(shareGold);
            phrase.Append(" gold.");
            SendToCharacter.WriteLine(context, phrase.Text);
        }

        if (shareSilver > 0)
        {
            phrase.Clear();
            phrase.Append("You split ");
            phrase.Append(silver);
            phrase.Append(" silver coins. Your share is ");
            phrase.Append(shareSilver + extraSilver);
            phrase.Append(" silver.");
            SendToCharacter.WriteLine(context, phrase.Text);
        }

        PayGroup(context, room, actor, platinum - extraPlatinum, gold - extraGold, silver, sharePlatinum, shareGold, shareSilver);
    }

    private static void PayGroup(
        in CommandContext context,
        Room room,
        Character actor,
        int platinum,
        int gold,
        int silver,
        int sharePlatinum,
        int shareGold,
        int shareSilver)
    {
        Span<char> buffer = stackalloc char[200];
        PhraseBuilder phrase = new(buffer);

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, actor)
                || !CombatMath.IsSameGroup(other, actor)
                || (other.AffectedBy & AffectedBy.Charm) != 0)
            {
                continue;
            }

            other.Currency += new Currency(sharePlatinum, shareGold, shareSilver);

            phrase.Clear();
            phrase.Append("$n splits ");

            if (sharePlatinum > 0)
            {
                phrase.Append(platinum);
                phrase.Append(" platinum");
            }

            if (shareGold > 0)
            {
                phrase.Append(sharePlatinum > 0 ? " and " : "");
                phrase.Append(gold);
                phrase.Append(" gold");
            }

            phrase.Append(" coins. Your share is ");

            if (sharePlatinum > 0)
            {
                phrase.Append(sharePlatinum);
                phrase.Append(" platinum");
            }

            if (shareGold > 0)
            {
                phrase.Append(sharePlatinum > 0 ? " and " : "");
                phrase.Append(shareGold);
                phrase.Append(" gold");
            }

            if (shareSilver > 0)
            {
                phrase.Append(" and ");
                phrase.Append(shareSilver);
                phrase.Append(" silver");
            }

            phrase.Append('.');

            Act.Write(context, phrase.Text, ActTarget.ToVictim, other);
        }
    }

    private static int Number(ReadOnlySpan<char> word) =>
        word.IsEmpty ? 0 : int.TryParse(word, out int value) ? value : 0;
}
