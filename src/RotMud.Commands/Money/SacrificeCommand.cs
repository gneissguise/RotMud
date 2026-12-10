// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Money;

/// <summary>
/// The <c>do_sacrifice</c> port from <c>act_obj.c:2603</c>: burn an object for coins.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A sacrifice pays three silver per level of the object, capped at its cost unless it is a
/// corpse, and a player corpse still holding anything is refused because the deity will not
/// take a body that has not been stripped. Naming yourself offers the character instead, which
/// the source answers with a joke. With auto-split on, the coins are handed to
/// <see cref="SplitCommand"/> before the offering is announced, so the group is paid rather than
/// the offerer.
/// </para>
/// </remarks>
public static class SacrificeCommand
{
    /// <summary>Runs <c>sacrifice</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object to burn.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty || KeywordResolver.IsName(name, actor.Name))
        {
            Act.Write(context, "$n offers $mself to $G, who graciously declines.", ActTarget.ToRoom);
            Act.Write(context, "$G appreciates your offer and may accept it later.", ActTarget.ToChar);
            return;
        }

        GameObject? item = actor.InRoom is Room room ? ObjectSearch.FindInList(actor, room.Contents, name) : null;

        if (item is null)
        {
            SendToCharacter.WriteLine(context, "You can't find it.");
            return;
        }

        if (item.ItemType == ItemTypes.CorpsePlayer && item.Contains is not null)
        {
            Act.Write(context, "$G wouldn't like that.", ActTarget.ToChar);
            return;
        }

        if (!item.IsTakeable || (item.ExtraFlags & ExtraFlags.NoSac) != 0)
        {
            Act.Write(context, "$p is not an acceptable sacrifice.", ActTarget.ToChar, null, item);
            return;
        }

        int silver = Math.Max(1, item.Level * 3);

        if (item.ItemType is not (ItemTypes.CorpseNpc or ItemTypes.CorpsePlayer))
        {
            silver = Math.Min(silver, item.Cost);
        }

        if (silver == 1)
        {
            Act.Write(context, "$G gives you one silver coin for your sacrifice.", ActTarget.ToChar);
        }
        else
        {
            Span<char> buffer = stackalloc char[128];
            PhraseBuilder phrase = new(buffer);
            phrase.Append("$G gives you {g");
            phrase.Append(silver);
            phrase.Append("{x silver coins for your sacrifice.");
            Act.Write(context, phrase.Text, ActTarget.ToChar);
        }

        actor.Currency += new RotMud.Core.Money.Currency(0, 0, silver);

        // The source hands the coins straight back to do_split before it announces the offering,
        // so a group sees the purse divided instead of the offerer keeping the lot. Its own
        // tally counts a charmed member and the split it calls then does not, which is the
        // source's inconsistency and is kept.
        if (((ulong)actor.Act & (ulong)PlayerFlags.AutoSplit) != 0
            && actor.InRoom is Room burnt
            && silver > 1
            && CountGroup(burnt, actor) > 1)
        {
            SplitCommand.Split(context, silver, 0, 0);
        }

        Act.Write(context, "$n sacrifices $p to $G.", ActTarget.ToRoom, null, item);

        WiznetBroadcast.Send(
            context,
            "$N sends up $p as a burnt offering.",
            actor,
            WiznetFlags.Saccing,
            WiznetFlags.None,
            0,
            item);

        item.Detach();
        context.World.RemoveGameObject(item);
    }

    /// <summary>
    /// Counts the members of the offerer's group who are in the room, the sacrifice's own tally.
    /// </summary>
    /// <param name="room">Room the offering happens in.</param>
    /// <param name="character">Character making the offering.</param>
    /// <returns>How many group members are present, the offerer included.</returns>
    private static int CountGroup(Room room, Character character)
    {
        int members = 0;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (CombatMath.IsSameGroup(other, character))
            {
                members++;
            }
        }

        return members;
    }
}
