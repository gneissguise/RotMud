// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Core.Domain;
using SpellRoutines = RotMud.Commands.Spells.Spells;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The two verbs that move liquid between containers: <c>do_fill</c> (1552) and
/// <c>do_pour</c> (1634) from <c>act_obj.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// `fill` takes everything a fountain holds and tops the container right up in one go, which is
/// the source's shortcut for a tap; a fountain of blood is the exception, where the character
/// takes a single swallow and the fountain is destroyed, so the last drink of a kill is the one
/// that empties it.
/// </para>
/// <para>
/// `pour` is the only verb that moves liquid between two containers, and it moves as much as
/// fits rather than everything: the amount is the smaller of what the source holds and what the
/// destination can still take. Aimed at a character rather than an object, it pours into whatever
/// that character holds, which is how one player hands another a drink.
/// </para>
/// <para>
/// A drink container carries its whole contract in four values: <c>value[0]</c> capacity,
/// <c>value[1]</c> amount, <c>value[2]</c> liquid index, and <c>value[3]</c> the poison flag that
/// `drink` reads. A fountain keeps the liquid in <c>value[2]</c> with no amount at all.
/// </para>
/// </remarks>
public static class LiquidCommands
{
    /// <summary>Runs <c>fill</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Container to fill, which must be carried.</param>
    public static void Fill(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Fill what?");
            return;
        }

        if (ObjectSearch.FindCarriedUnworn(actor, name) is not GameObject container)
        {
            SendToCharacter.WriteLine(context, "You do not have that item.");
            return;
        }

        GameObject? fountain = FindFountain(actor);

        if (fountain is null)
        {
            SendToCharacter.WriteLine(context, "There is no fountain here!");
            return;
        }

        if (container.ItemType != ItemTypes.DrinkContainer)
        {
            SendToCharacter.WriteLine(context, "You can't fill that.");
            return;
        }

        if (container.Value[1] != 0 && container.Value[2] != fountain.Value[2])
        {
            SendToCharacter.WriteLine(context, "There is already another liquid in it.");
            return;
        }

        if (container.Value[1] >= container.Value[0])
        {
            SendToCharacter.WriteLine(context, "Your container is full.");
            return;
        }

        int liquid = fountain.Value[2];
        string liquidName = Liquids.NameOf(liquid);

        if (liquid == Liquids.Blood)
        {
            Act.Write(
                context,
                $"You get some {liquidName} from $P.",
                ActTarget.ToChar,
                item: container,
                targetItem: fountain);
            Act.Write(
                context,
                $"$n gets some {liquidName} from $P.",
                ActTarget.ToRoom,
                item: container,
                targetItem: fountain);

            container.Value[2] = liquid;
            container.Value[1]++;
            SpellRoutines.Extract(context.World, actor, fountain);
            return;
        }

        Act.Write(
            context,
            $"You fill $p with {liquidName} from $P.",
            ActTarget.ToChar,
            item: container,
            targetItem: fountain);
        Act.Write(
            context,
            $"$n fills $p with {liquidName} from $P.",
            ActTarget.ToRoom,
            item: container,
            targetItem: fountain);

        container.Value[2] = liquid;
        container.Value[1] = container.Value[0];
    }

    /// <summary>Runs <c>pour</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Source container, then <c>out</c>, a container, or a character.</param>
    public static void Pour(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> sourceName = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> destinationName = rest.Trim();

        if (sourceName.IsEmpty || destinationName.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Pour what into what?");
            return;
        }

        if (ObjectSearch.FindCarriedUnworn(actor, sourceName) is not GameObject source)
        {
            SendToCharacter.WriteLine(context, "You don't have that item.");
            return;
        }

        if (source.ItemType != ItemTypes.DrinkContainer)
        {
            SendToCharacter.WriteLine(context, "That's not a drink container.");
            return;
        }

        if (destinationName.Equals("out", StringComparison.OrdinalIgnoreCase))
        {
            if (source.Value[1] == 0)
            {
                SendToCharacter.WriteLine(context, "It's already empty.");
                return;
            }

            string spilled = Liquids.NameOf(source.Value[2]);

            source.Value[1] = 0;
            source.Value[3] = 0;

            Act.Write(context, $"You invert $p, spilling {spilled} all over the ground.", ActTarget.ToChar, item: source);
            Act.Write(context, $"$n inverts $p, spilling {spilled} all over the ground.", ActTarget.ToRoom, item: source);
            return;
        }

        Character? recipient = null;
        GameObject? destination = ObjectSearch.FindHere(actor, destinationName);

        if (destination is null)
        {
            recipient = RoomSearch.FindCharacter(context, actor.InRoom, destinationName);

            if (recipient is null)
            {
                SendToCharacter.WriteLine(context, "Pour into what?");
                return;
            }

            destination = recipient.GetEquipment(WearSlots.Hold);

            if (destination is null)
            {
                SendToCharacter.WriteLine(context, "They aren't holding anything.");
                return;
            }
        }

        if (destination.ItemType != ItemTypes.DrinkContainer)
        {
            SendToCharacter.WriteLine(context, "You can only pour into other drink containers.");
            return;
        }

        if (ReferenceEquals(destination, source))
        {
            SendToCharacter.WriteLine(context, "You cannot change the laws of physics!");
            return;
        }

        if (destination.Value[1] != 0 && destination.Value[2] != source.Value[2])
        {
            SendToCharacter.WriteLine(context, "They don't hold the same liquid.");
            return;
        }

        if (source.Value[1] == 0)
        {
            Act.Write(context, "There's nothing in $p to pour.", ActTarget.ToChar, item: source);
            return;
        }

        if (destination.Value[1] >= destination.Value[0])
        {
            Act.Write(context, "$p is already filled to the top.", ActTarget.ToChar, item: destination);
            return;
        }

        int amount = Math.Min(source.Value[1], destination.Value[0] - destination.Value[1]);

        destination.Value[1] += amount;
        source.Value[1] -= amount;
        destination.Value[2] = source.Value[2];

        string liquidName = Liquids.NameOf(source.Value[2]);

        if (recipient is null)
        {
            Act.Write(
                context,
                $"You pour {liquidName} from $p into $P.",
                ActTarget.ToChar,
                item: source,
                targetItem: destination);
            Act.Write(
                context,
                $"$n pours {liquidName} from $p into $P.",
                ActTarget.ToRoom,
                item: source,
                targetItem: destination);
            return;
        }

        Act.Write(context, $"You pour some {liquidName} for $N.", ActTarget.ToChar, recipient);
        Act.Write(context, $"$n pours you some {liquidName}.", ActTarget.ToVictim, recipient);
        Act.Write(context, $"$n pours some {liquidName} for $N.", ActTarget.ToNotVictim, recipient);
    }

    /// <summary>The first fountain in the room.</summary>
    /// <param name="actor">Character filling.</param>
    /// <returns>The fountain, or null when the room has none.</returns>
    private static GameObject? FindFountain(Character actor)
    {
        for (GameObject? item = actor.InRoom?.Contents; item is not null; item = item.NextContent)
        {
            if (item.ItemType == ItemTypes.Fountain)
            {
                return item;
            }
        }

        return null;
    }
}
