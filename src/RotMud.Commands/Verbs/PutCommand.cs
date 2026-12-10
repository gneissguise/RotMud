// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// <c>do_put</c> from <c>act_obj.c:637</c>: moving a carried object into a container.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The single-object half is a stack of refusals in the source's order: the pouch rules, the
/// quest flag, a container that carries a weight discount, and finally the two fit checks
/// against the container's capacity and its maximum weight. The <c>all</c> half runs the same
/// checks per object and collects one line each instead of a room echo per object.
/// </para>
/// <para>
/// Two pouches have their own loops because they take exactly one kind of thing: the leather
/// pouch takes gems, the silk pouch takes cubic zirconium, and the general <c>all</c> loop skips
/// both so a gem can never end up in a backpack through <c>put all</c>.
/// </para>
/// <para>
/// A pit that cannot be picked up stamps its new contents with a decay timer, which is how the
/// source lets a donation pit clean itself out.
/// </para>
/// </remarks>
public static class PutCommand
{
    /// <summary>Timer a non-takeable pit stamps on what is put in it.</summary>
    private const int PitTimerMinimum = 100;

    /// <summary>Upper bound of that timer.</summary>
    private const int PitTimerMaximum = 200;

    /// <summary>Runs <c>put</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object, an optional <c>in</c> or <c>on</c>, then the container.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        ReadOnlySpan<char> objName = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> containerName = ArgumentReader.Word(rest, out ReadOnlySpan<char> afterContainer);

        if (containerName.Equals("in", StringComparison.OrdinalIgnoreCase)
            || containerName.Equals("on", StringComparison.OrdinalIgnoreCase))
        {
            containerName = ArgumentReader.Word(afterContainer, out _);
        }

        if (objName.IsEmpty || containerName.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Put what in what?");
            return;
        }

        if (ObjectSearch.IsAll(containerName, out _))
        {
            SendToCharacter.WriteLine(context, "You can't do that.");
            return;
        }

        if (ObjectSearch.FindHere(actor, containerName) is not GameObject container)
        {
            Act.Write(context, "I see no $T here.", ActTarget.ToChar, text: containerName);
            return;
        }

        if (container.ItemType is not (ItemTypes.Container or ItemTypes.Pit))
        {
            SendToCharacter.WriteLine(context, "That's not a container.");
            return;
        }

        if (ObjectSearch.IsClosed(container))
        {
            Act.Write(context, "The $d is closed.", ActTarget.ToChar, text: container.Keywords);
            return;
        }

        if (!ObjectSearch.IsAll(objName, out ReadOnlySpan<char> keyword))
        {
            PutOne(context, actor, objName, container);
            return;
        }

        PutAll(context, actor, keyword, container);
    }

    /// <summary>Moves one named object into the container, the <c>put obj container</c> half.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character acting.</param>
    /// <param name="name">Object name.</param>
    /// <param name="container">Container or pit receiving it.</param>
    private static void PutOne(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> name,
        GameObject container)
    {
        if (ObjectSearch.FindCarriedUnworn(actor, name) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, "You do not have that item.");
            return;
        }

        if (ReferenceEquals(item, container))
        {
            SendToCharacter.WriteLine(context, "You can't fold it into itself.");
            return;
        }

        if (!ObjectSearch.CanDrop(actor, item))
        {
            SendToCharacter.WriteLine(context, "You can't let go of it.");
            return;
        }

        if (!AllowedByPouchRules(context, item, container))
        {
            return;
        }

        if ((item.ExtraFlags & ExtraFlags.Quest) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't put a quest item in something.");
            return;
        }

        if (WeightMultiplier(item) != 100)
        {
            SendToCharacter.WriteLine(context, "You have a feeling that would be a bad idea.");
            return;
        }

        if (!Fits(item, container))
        {
            SendToCharacter.WriteLine(context, "It won't fit.");
            return;
        }

        StampPitTimer(context, item, container);
        item.MoveInto(container);

        if ((container.Value[1] & ContainerFlags.PutOn) != 0)
        {
            Act.Write(context, "$n puts $p on $P.", ActTarget.ToRoom, item: item, targetItem: container);
            Act.Write(context, "You put $p on $P.", ActTarget.ToChar, item: item, targetItem: container);
            return;
        }

        Act.Write(context, "$n puts $p in $P.", ActTarget.ToRoom, item: item, targetItem: container);
        Act.Write(context, "You put $p in $P.", ActTarget.ToChar, item: item, targetItem: container);
    }

    /// <summary>Moves every matching object into the container, the <c>put all container</c> half.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character acting.</param>
    /// <param name="keyword">Keyword after <c>all.</c>, or empty for plain <c>all</c>.</param>
    /// <param name="container">Container or pit receiving them.</param>
    private static void PutAll(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> keyword,
        GameObject container)
    {
        if (container.Prototype.Vnum == ObjectVnums.GemPouch)
        {
            PutGems(context, actor, keyword, container);
            return;
        }

        if (container.Prototype.Vnum == ObjectVnums.CubicPouch)
        {
            PutCubic(context, actor, keyword, container);
            return;
        }

        StringBuilder lines = new();
        int count = 0;

        GameObject? cursor = actor.Carrying;

        while (cursor is not null)
        {
            // Putting relinks the object, so the next pointer is read before it moves.
            GameObject? next = cursor.NextContent;

            if (ObjectSearch.MatchesAll(cursor, keyword)
                && AcceptsForAll(actor, cursor, container, allowGems: false))
            {
                StampPitTimer(context, cursor, container);
                cursor.MoveInto(container);
                count++;

                lines.Append("You put ")
                    .Append(cursor.ShortDescription)
                    .Append((container.Value[1] & ContainerFlags.PutOn) != 0 ? " on " : " in ")
                    .Append(container.ShortDescription)
                    .Append(".\n");
            }

            cursor = next;
        }

        if (count == 0)
        {
            SendToCharacter.WriteLine(
                context,
                keyword.IsEmpty ? "You are not carrying anything." : "You are not carrying that.");
            return;
        }

        Act.Write(
            context,
            (container.Value[1] & ContainerFlags.PutOn) != 0
                ? "$n puts some things on $P."
                : "$n puts some things in $P.",
            ActTarget.ToRoom,
            targetItem: container);

        foreach (string line in lines.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            SendToCharacter.WriteLine(context, line);
        }
    }

    /// <summary>The leather pouch loop: gems only, counted and reported as one line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character acting.</param>
    /// <param name="keyword">Keyword after <c>all.</c>.</param>
    /// <param name="container">The leather pouch.</param>
    private static void PutGems(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> keyword,
        GameObject container)
    {
        int count = 0;
        GameObject? cursor = actor.Carrying;

        while (cursor is not null)
        {
            GameObject? next = cursor.NextContent;

            if (ObjectSearch.MatchesAll(cursor, keyword)
                && AcceptsForAll(actor, cursor, container, allowGems: true)
                && cursor.ItemType == ItemTypes.Gem
                && cursor.Prototype.Vnum != ObjectVnums.Cubic)
            {
                cursor.MoveInto(container);
                count++;
            }

            cursor = next;
        }

        if (count == 0)
        {
            SendToCharacter.WriteLine(context, "You are not carrying any gems.");
            return;
        }

        SendToCharacter.WriteLine(context, $"You put {count} gems in {container.ShortDescription}.");
        Act.Write(
            context,
            $"$n puts {count} gems in {container.ShortDescription}.",
            ActTarget.ToRoom);
    }

    /// <summary>The silk pouch loop: cubic zirconium only, counted and reported as one line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character acting.</param>
    /// <param name="keyword">Keyword after <c>all.</c>.</param>
    /// <param name="container">The silk pouch.</param>
    private static void PutCubic(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> keyword,
        GameObject container)
    {
        int count = 0;
        GameObject? cursor = actor.Carrying;

        while (cursor is not null)
        {
            GameObject? next = cursor.NextContent;

            if (ObjectSearch.MatchesAll(cursor, keyword)
                && AcceptsForAll(actor, cursor, container, allowGems: true)
                && cursor.Prototype.Vnum == ObjectVnums.Cubic)
            {
                cursor.MoveInto(container);
                count++;
            }

            cursor = next;
        }

        if (count == 0)
        {
            SendToCharacter.WriteLine(context, "You are not carrying any cubic zirconiums.");
            return;
        }

        SendToCharacter.WriteLine(
            context,
            $"You put {count} cubic zirconiums in {container.ShortDescription}.");
        Act.Write(
            context,
            $"$n puts {count} cubic zirconiums in {container.ShortDescription}.",
            ActTarget.ToRoom);
    }

    /// <summary>
    /// Whether the general <c>all</c> loop may take an object, the source's long condition.
    /// </summary>
    /// <param name="actor">Character acting.</param>
    /// <param name="item">Candidate object.</param>
    /// <param name="container">Container receiving it.</param>
    /// <param name="allowGems">
    /// Whether gems and cubic zirconium are candidates, which only the two pouch loops allow.
    /// </param>
    /// <returns>Whether the object moves.</returns>
    private static bool AcceptsForAll(
        Character actor,
        GameObject item,
        GameObject container,
        bool allowGems)
    {
        if ((item.ExtraFlags & ExtraFlags.Quest) != 0
            || !Visibility.CanSeeObject(actor, item)
            || WeightMultiplier(item) != 100
            || item.WearLoc != WearSlots.None
            || ReferenceEquals(item, container)
            || !ObjectSearch.CanDrop(actor, item))
        {
            return false;
        }

        if (!allowGems
            && (item.ItemType == ItemTypes.Gem || item.Prototype.Vnum == ObjectVnums.Cubic))
        {
            return false;
        }

        return Fits(item, container);
    }

    /// <summary>
    /// The four pouch rules, which run before every other refusal in the single-object case.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object being put away.</param>
    /// <param name="container">Container receiving it.</param>
    /// <returns>Whether the pair is allowed, after writing the refusal when it is not.</returns>
    /// <remarks>
    /// The rules read oddly until all four are seen together: cubic zirconium may only go in the
    /// silk pouch, any other gem may only go in the leather pouch, and each pouch refuses
    /// anything that is not its own kind.
    /// </remarks>
    private static bool AllowedByPouchRules(
        in CommandContext context,
        GameObject item,
        GameObject container)
    {
        int itemVnum = item.Prototype.Vnum;
        int containerVnum = container.Prototype.Vnum;

        if (itemVnum == ObjectVnums.Cubic && containerVnum != ObjectVnums.CubicPouch)
        {
            SendToCharacter.WriteLine(context, "Cubic Zirconium may only be placed in silk gem pouches.");
            return false;
        }

        if (item.ItemType == ItemTypes.Gem
            && itemVnum != ObjectVnums.Cubic
            && containerVnum != ObjectVnums.GemPouch)
        {
            SendToCharacter.WriteLine(context, "Gems may only be placed in leather gem pouches.");
            return false;
        }

        if (containerVnum == ObjectVnums.GemPouch && item.ItemType != ItemTypes.Gem)
        {
            SendToCharacter.WriteLine(context, "Only gems may be placed in leather gem pouches.");
            return false;
        }

        if (containerVnum == ObjectVnums.CubicPouch && itemVnum != ObjectVnums.Cubic)
        {
            SendToCharacter.WriteLine(context, "Only cubic zirconium may be placed in silk gem pouches.");
            return false;
        }

        return true;
    }

    /// <summary>Whether an object fits a container by capacity and by maximum weight.</summary>
    /// <param name="item">Object being put away.</param>
    /// <param name="container">Container receiving it.</param>
    /// <returns>Whether both checks pass.</returns>
    private static bool Fits(GameObject item, GameObject container)
    {
        int weight = item.TotalWeight;

        return weight + container.TrueWeight <= container.Value[0] * 10
            && weight < container.Value[3] * 10;
    }

    /// <summary>The <c>WEIGHT_MULT</c> macro: a container's discount, or a hundred.</summary>
    /// <param name="item">Object to test.</param>
    /// <returns>The multiplier percentage.</returns>
    private static int WeightMultiplier(GameObject item) =>
        item.ItemType == ItemTypes.Container ? item.Value[4] : 100;

    /// <summary>Gives a non-takeable pit's new contents a decay timer, as the source does.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object being put in.</param>
    /// <param name="container">Container receiving it.</param>
    private static void StampPitTimer(in CommandContext context, GameObject item, GameObject container)
    {
        if (container.ItemType != ItemTypes.Pit || container.IsTakeable)
        {
            return;
        }

        if (item.Timer != 0)
        {
            item.ExtraFlags |= ExtraFlags.HadTimer;
            return;
        }

        item.Timer = Roll.Range(context.Generator, PitTimerMinimum, PitTimerMaximum);
    }
}
