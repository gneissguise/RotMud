// Ported from RoT 1.4 (ROT1_4Src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_compare</c> port from <c>act_info.c:2848</c>: whether one carried
/// object is better than another.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// With one argument the comparison is against whatever is already worn, which is
/// why the search needs an overlapping wear flag: a sword is compared with the
/// weapon in hand, not with a hat that happens to be a weapon type match.
/// </para>
/// <para>
/// Armour compares the sum of its three <c>value</c> slots and a weapon compares
/// its damage, and the answer is one of three sentences. The clan branch is not
/// ported, because no object knows which clan may wear it yet, so a clan object
/// falls through to the same plain sum everything else uses.
/// </para>
/// </remarks>
public static class CompareCommand
{
    /// <summary>Refusal when only one word is not enough.</summary>
    public const string CompareWhatLine = "Compare what to what?";

    /// <summary>Refusal when the first object is not carried.</summary>
    public const string NotCarriedLine = "You do not have that item.";

    /// <summary>Refusal when nothing worn is comparable.</summary>
    public const string NothingComparableLine = "You aren't wearing anything comparable.";

    /// <summary>Runs <c>compare</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">One keyword, or two.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> first = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> second = ArgumentReader.Word(rest, out _);

        if (first.IsEmpty)
        {
            SendToCharacter.WriteLine(context, CompareWhatLine);
            return;
        }

        if (ObjectSearch.FindCarried(ch, first) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, NotCarriedLine);
            return;
        }

        GameObject? other;

        if (second.IsEmpty)
        {
            other = FindWornComparable(context, item);

            if (other is null)
            {
                SendToCharacter.WriteLine(context, NothingComparableLine);
                return;
            }
        }
        else if (ObjectSearch.FindCarried(ch, second) is not GameObject named)
        {
            SendToCharacter.WriteLine(context, NotCarriedLine);
            return;
        }
        else
        {
            other = named;
        }

        string message;

        if (ReferenceEquals(item, other))
        {
            message = "You compare $p to itself.  It looks about the same.";
        }
        else if (item.Prototype.ItemType != other.Prototype.ItemType)
        {
            message = "You can't compare $p and $P.";
        }
        else
        {
            int value1 = Score(ch, item);
            int value2 = Score(ch, other);

            message = value1 == value2
                ? "$p and $P look about the same."
                : value1 > value2
                    ? "$p looks better than $P."
                    : "$p looks worse than $P.";

            if (value1 < 0 || value2 < 0)
            {
                message = "You can't compare $p and $P.";
            }
        }

        Act.Write(context, message, ActTarget.ToChar, obj: item, victimObject: other);
    }

    /// <summary>
    /// Scores one object against the type's own metric, or returns -1 for a type
    /// the source does not compare.
    /// </summary>
    /// <param name="ch">Character doing the comparing, for the clan level term.</param>
    /// <param name="item">Object to score.</param>
    /// <returns>The score, or -1 when the type has no comparison.</returns>
    private static int Score(Character ch, GameObject item)
    {
        switch (item.Prototype.ItemType)
        {
            case ItemTypes.Armor:
                return item.Value[0] + item.Value[1] + item.Value[2];

            case ItemTypes.Weapon:
                if (item.Prototype.Clan != 0)
                {
                    return 4 * (ch.Level / 3);
                }

                return item.Prototype.NewFormat
                    ? (1 + item.Value[2]) * item.Value[1]
                    : item.Value[1] + item.Value[2];

            default:
                return -1;
        }
    }

    /// <summary>
    /// The one-argument search: the first worn object of the same type that shares
    /// a wear flag other than <c>ITEM_TAKE</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object being compared.</param>
    /// <returns>The worn object, or <see langword="null"/> when none matches.</returns>
    private static GameObject? FindWornComparable(in CommandContext context, GameObject item)
    {
        Character ch = context.Character;

        for (GameObject? worn = ch.Carrying; worn is not null; worn = worn.NextContent)
        {
            if (worn.WearLoc == WearSlots.None
                || !Visibility.CanSeeObject(ch, worn)
                || worn.Prototype.ItemType != item.Prototype.ItemType)
            {
                continue;
            }

            if ((item.Prototype.WearFlags & worn.Prototype.WearFlags & ~WearFlags.Take) != 0)
            {
                return worn;
            }
        }

        return null;
    }
}
