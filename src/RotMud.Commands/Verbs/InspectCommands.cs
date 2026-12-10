// Ported from RoT 1.4 (rot14-src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The two reading verbs from <c>act_info.c</c>: <c>do_read</c> (1496) and <c>do_examine</c>
/// (1501).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// `read` is one line in the source, because it is `do_look` with a different name: ROT puts the
/// whole description pipeline behind `look`, so a scroll or a sign is read exactly as it is
/// looked at. The port keeps that, so the two verbs cannot drift apart.
/// </para>
/// <para>
/// `examine` is `look` plus a second look that only some item types earn: a pile of coins says
/// how many coins it holds, a container, pit, or corpse also lists what is inside it, a drink
/// container reports how full it is, and a jukebox lists the songs it carries. The coin wording is
/// the source's, including the two ways it says "Wow." for a single coin. The container and drink
/// branches are one sentence each in the source, because it builds `in &lt;argument&gt;` and runs
/// the look again, and the port does the same rather than keeping a second copy of the listing.
/// </para>
/// </remarks>
public static class InspectCommands
{
    /// <summary>Runs <c>read</c>, which the source defines as <c>do_look</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">What to read.</param>
    public static void Read(in CommandContext context, ReadOnlySpan<char> argument) =>
        LookCommand.Execute(context, argument);

    /// <summary>Runs <c>examine</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">What to examine.</param>
    public static void Examine(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Examine what?");
            return;
        }

        LookCommand.Execute(context, name);

        if (ObjectSearch.FindHere(actor, name) is not GameObject item)
        {
            return;
        }

        switch (item.ItemType)
        {
            case ItemTypes.Jukebox:
                // Examining a jukebox is how a player finds out what it carries.
                PlayCommand.Execute(context, "list");
                break;

            case ItemTypes.Money:
                DescribeCoins(context, item);
                break;

            case ItemTypes.DrinkContainer:
            case ItemTypes.Container:
            case ItemTypes.Pit:
            case ItemTypes.CorpseNpc:
            case ItemTypes.CorpsePlayer:
                // The source builds "in <argument>" and runs the look again, which is what lists
                // a container's contents.
                LookCommand.Execute(context, string.Concat("in ", name));
                break;

            default:
                break;
        }
    }

    /// <summary>Prints how a pile of coins reads, the <c>ITEM_MONEY</c> branch of <c>examine</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Coin pile.</param>
    /// <remarks>
    /// A money object keeps silver in <c>value[0]</c> and gold in <c>value[1]</c>, and the source
    /// has a separate sentence for each combination because a pile of one coin is worth remarking
    /// on.
    /// </remarks>
    private static void DescribeCoins(in CommandContext context, GameObject item)
    {
        int silver = item.Value[0];
        int gold = item.Value[1];

        if (gold == 0)
        {
            if (silver == 0)
            {
                SendToCharacter.WriteLine(context, "Odd...there's no coins in the pile.");
            }
            else if (silver == 1)
            {
                SendToCharacter.WriteLine(context, "Wow. One silver coin.");
            }
            else
            {
                SendToCharacter.WriteLine(context, $"There are {silver} silver coins in the pile.");
            }

            return;
        }

        if (silver == 0)
        {
            SendToCharacter.WriteLine(
                context,
                gold == 1 ? "Wow. One gold coin." : $"There are {gold} gold coins in the pile.");
            return;
        }

        SendToCharacter.WriteLine(
            context,
            $"There are {gold} gold and {silver} silver coins in the pile.");
    }
}
