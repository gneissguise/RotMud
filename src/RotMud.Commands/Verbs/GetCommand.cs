using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Money;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_get</c> port from <c>act_obj.c:258</c>, with its <c>get_obj</c> helper.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Kept: the <c>get &lt;obj&gt;</c>, <c>get all</c>, <c>get all.&lt;obj&gt;</c>,
/// <c>get &lt;obj&gt; &lt;container&gt;</c>, and <c>get all &lt;container&gt;</c> forms, the
/// optional <c>from</c> keyword, the take and capacity refusals with their source wording,
/// the closed-container refusal, the pit refusal, and the "I see no ..." replies.
/// </para>
/// <para>
/// The tails are all here. A money object banks its value and disappears through
/// <see cref="CollectMoney"/>, which also runs the auto-split the source puts at the end of
/// <c>do_get</c>; <see cref="LootRights"/> answers the corpse, quest, and pit rules; a forced
/// piece puts itself on the taker for anybody up to hero; and a voodoo doll that names its new
/// holder, or that a character under twenty picks up, is given a timer of one so the decay pass
/// takes it.
/// </para>
/// </remarks>
public static class GetCommand
{
    /// <summary>The level below which picking a voodoo doll up starts its decay timer.</summary>
    private const int VoodooDollLevel = 20;

    /// <summary>Runs <c>get</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object, optionally followed by a container.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> where = ArgumentReader.Word(rest, out ReadOnlySpan<char> afterWhere);

        if (where.Equals("from", StringComparison.OrdinalIgnoreCase))
        {
            where = ArgumentReader.Word(afterWhere, out _);
        }

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Get what?");
            return;
        }

        if (where.IsEmpty)
        {
            GetFromRoom(context, character, name);
            return;
        }

        GetFromContainer(context, character, name, where);
    }

    private static void GetFromRoom(in CommandContext context, Character character, ReadOnlySpan<char> name)
    {
        Room? room = character.InRoom;

        if (room is null)
        {
            return;
        }

        if (!ObjectSearch.IsAll(name, out ReadOnlySpan<char> keyword))
        {
            GameObject? item = ObjectSearch.FindInList(character, room.Contents, name);

            if (item is null)
            {
                SendToCharacter.WriteLine(context, "I see no " + name.ToString() + " here.");
                return;
            }

            Take(context, character, item, null);
            return;
        }

        bool found = false;
        GameObject? cursor = room.Contents;

        while (cursor is not null)
        {
            // Taking re-links the object, so the next pointer is read before it moves.
            GameObject? next = cursor.NextContent;

            if (ObjectSearch.MatchesAll(cursor, keyword) && Visibility.CanSeeObject(character, cursor))
            {
                found = true;
                Take(context, character, cursor, null);
            }

            cursor = next;
        }

        if (!found)
        {
            SendToCharacter.WriteLine(
                context,
                keyword.IsEmpty ? "I see nothing here." : "I see no " + keyword.ToString() + " here.");
        }
    }

    private static void GetFromContainer(
        in CommandContext context,
        Character character,
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> where)
    {
        if (ObjectSearch.IsAll(where, out _))
        {
            SendToCharacter.WriteLine(context, "You can't do that.");
            return;
        }

        GameObject? container = ObjectSearch.FindHere(character, where);

        if (container is null)
        {
            SendToCharacter.WriteLine(context, "I see no " + where.ToString() + " here.");
            return;
        }

        if (!ItemTypes.IsContainer(container.ItemType))
        {
            SendToCharacter.WriteLine(context, "That's not a container.");
            return;
        }

        if (ObjectSearch.IsClosed(container))
        {
            SendToCharacter.WriteLine(context, "The " + container.Keywords + " is closed.");
            return;
        }

        if (!ObjectSearch.IsAll(name, out ReadOnlySpan<char> keyword))
        {
            GameObject? item = ObjectSearch.FindInList(character, container.Contains, name);

            if (item is null)
            {
                SendToCharacter.WriteLine(
                    context,
                    "I see nothing like that in the " + where.ToString() + ".");
                return;
            }

            Take(context, character, item, container);
            return;
        }

        bool found = false;
        GameObject? cursor = container.Contains;

        while (cursor is not null)
        {
            // Taking re-links the object, so the next pointer is read before it moves.
            GameObject? next = cursor.NextContent;

            if (ObjectSearch.MatchesAll(cursor, keyword) && Visibility.CanSeeObject(character, cursor))
            {
                // A pit is a one-at-a-time container. The source refuses the whole bulk take
                // rather than taking what fits (act_obj.c:398), and immortals are exempt.
                if (container.ItemType == ItemTypes.Pit && !character.IsImmortal)
                {
                    SendToCharacter.WriteLine(context, "Don't be so greedy!");
                    return;
                }

                found = true;
                Take(context, character, cursor, container);
            }

            cursor = next;
        }

        if (!found)
        {
            SendToCharacter.WriteLine(
                context,
                keyword.IsEmpty
                    ? "I see nothing in the " + where.ToString() + "."
                    : "I see nothing like that in the " + where.ToString() + ".");
        }
    }

    /// <summary>
    /// Moves one object into the character's hands, with the source's refusals.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character taking the object.</param>
    /// <param name="item">Object to take.</param>
    /// <param name="container">Container it came from, or null when it was on the floor.</param>
    private static void Take(
        in CommandContext context,
        Character character,
        GameObject item,
        GameObject? container)
    {
        if (!item.IsTakeable)
        {
            SendToCharacter.WriteLine(context, "You can't take that.");
            return;
        }

        if (character.CarryNumber + item.TotalNumber > character.CarryCapacityNumber)
        {
            SendToCharacter.WriteLine(context, item.ShortDescription + ": you can't carry that many items.");
            return;
        }

        if (character.CarryWeight + item.TotalWeight > character.CarryCapacityWeight)
        {
            SendToCharacter.WriteLine(context, item.ShortDescription + ": you can't carry that much weight.");
            return;
        }

        if (!LootRights.CanLoot(character, container ?? item, context.World))
        {
            SendToCharacter.WriteLine(context, "Corpse looting is not permitted.");
            return;
        }

        // One quest item at a time, which is the source's own guard against collecting a whole
        // quest's fetch list at once.
        if ((item.ExtraFlags & ExtraFlags.Quest) != 0
            && character.Level <= Levels.Hero
            && !LootRights.CanQuest(character))
        {
            SendToCharacter.WriteLine(context, item.ShortDescription + ": You already have a quest item.");
            return;
        }

        if (container is null)
        {
            SendToCharacter.WriteLine(context, "You get " + item.ShortDescription + ".");
            Act.Write(context, "$n gets $p.", ActTarget.ToRoom, null, item);
        }
        else
        {
            SendToCharacter.WriteLine(
                context,
                "You get " + item.ShortDescription + " from " + container.ShortDescription + ".");
            Act.Write(context, "$n gets $p from $P.", ActTarget.ToRoom, null, item, container);
        }

        character.AddCarried(item);

        if (item.ItemType == ItemTypes.Money)
        {
            CollectMoney(context, character, item);
            return;
        }

        // A forced piece puts itself on the taker, which is how a quest hands over armour. The
        // direct entry point is used rather than the verb: re-parsing the object's keyword list
        // as a command line could resolve to a different piece, or to "all" when that happens to
        // be the first keyword.
        if ((item.ExtraFlags & ExtraFlags.Forced) != 0 && character.Level <= Levels.Hero)
        {
            WearCommand.Wear(context, item);
        }

        // A doll that names its own holder, or that a low character picks up, is marked for
        // decay on the next object update rather than being refused.
        if (item.Vnum == ObjectVnums.Voodoo && !character.IsNpc)
        {
            ReadOnlySpan<char> keyword = ArgumentReader.Word(item.Keywords, out _);

            if (keyword.Equals(character.Name, StringComparison.OrdinalIgnoreCase)
                || character.Level < VoodooDollLevel)
            {
                item.Timer = 1;
            }
        }
    }

    /// <summary>
    /// Turns a picked-up money object into a purse, with the auto-split tail from
    /// <c>do_get</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character collecting the coins.</param>
    /// <param name="item">Money object already carried.</param>
    /// <remarks>
    /// The object is destroyed once its value is banked, because the purse is the character's
    /// three currency fields rather than the object. Auto-split hands the group a share when
    /// the flag is on and more than one member is in the room.
    /// </remarks>
    private static void CollectMoney(in CommandContext context, Character character, GameObject item)
    {
        Currency purse = MoneyFactory.ValueOf(item);

        character.Currency += purse;
        character.RemoveCarried(item);
        context.World.RemoveGameObject(item);

        if (((ulong)character.Act & (ulong)PlayerFlags.AutoSplit) == 0 || character.InRoom is not Room room)
        {
            return;
        }

        int members = 0;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if ((other.AffectedBy & AffectedBy.Charm) == 0 && CombatMath.IsSameGroup(other, character))
            {
                members++;
            }
        }

        if (members <= 1 || (purse.Silver <= 1 && purse.Gold == 0 && purse.Platinum == 0))
        {
            return;
        }

        SplitCommand.Split(
            context,
            (int)Math.Min(int.MaxValue, purse.Silver),
            (int)Math.Min(int.MaxValue, purse.Gold),
            (int)Math.Min(int.MaxValue, purse.Platinum));
    }
}
