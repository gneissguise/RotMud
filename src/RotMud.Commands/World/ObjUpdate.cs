// Ported from RoT 1.4 (rot14-src/src/update.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.World;

/// <summary>
/// The whole <c>obj_update</c> from <c>update.c:1290</c>: object affect durations, the decay
/// timer, and the contents spill that follows a vanishing corpse.
/// </summary>
/// <remarks>
/// <para>
/// Two clocks run here. An affect laid on an object by a spell counts its duration down a
/// level in five as it ages, then announces itself through the skill's object wear-off line and
/// comes off. An object with a decay timer counts that down instead, and at zero says its last
/// line and leaves the world.
/// </para>
/// <para>
/// A corpse of a player and a floating item are the two cases that do not take their contents
/// with them; everything else that decays destroys what was inside it, which is the recursive
/// second half of <c>extract_obj</c>.
/// </para>
/// <para>
/// A shopkeeper's stock does not crumble in front of the player: the keeper silently banks a
/// fifth of the object's cost instead, which is how the source keeps shop inventory from
/// vanishing while the customer watches.
/// </para>
/// </remarks>
public static class ObjUpdate
{
    /// <summary>How many levels an object affect loses per tick, as a one in five chance.</summary>
    public const int AgeRollSides = 4;

    /// <summary>The share of an object's cost a shopkeeper keeps when stock decays.</summary>
    public const int KeeperCostDivisor = 5;

    /// <summary>Advances every object's affects and decay timer by one tick.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="random">Gameplay generator, rolled against the affect age fade.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The world's object list is snapshotted first, because a decay unlinks the object and
    /// sometimes the contents of others, and the source walks its own linked list with the next
    /// pointer saved for the same reason.
    /// </remarks>
    public static void Tick(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);

        using EntitySnapshot<GameObject> objects = EntitySnapshot<GameObject>.FromLiveObjects(world.GameObjects);
        List<GameObject>? destroyed = null;

        foreach (GameObject item in objects.Span)
        {
            // A spilled neighbour may have destroyed this one before the sweep reached it.
            if (destroyed is not null && destroyed.Contains(item))
            {
                continue;
            }

            AgeAffects(world, sink, item, random);

            if (item.Timer <= 0)
            {
                continue;
            }

            item.Timer--;

            if (item.Timer > 0)
            {
                continue;
            }

            destroyed ??= [];
            Decay(world, sink, item, random, destroyed);
        }
    }

    /// <summary>
    /// Counts down an object's affects, the <c>paf</c> loop at the top of <c>obj_update</c>.
    /// </summary>
    /// <param name="world">World the object belongs to.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="item">Object whose affects age.</param>
    /// <param name="random">Gameplay generator, for the age fade.</param>
    /// <remarks>
    /// The carriage path is the announcing one. A wizard's identify on a sword tells the holder
    /// when the bless fades, and the room is told as well, which is what the source's
    /// <c>TO_CHAR</c> plus <c>TO_ALL</c> pair amounts to. An object inside a container has no
    /// anchor and goes quiet.
    /// </remarks>
    public static void AgeAffects(MudWorld world, ICommandSink sink, GameObject item, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(random);

        for (int index = item.Affects.Count - 1; index >= 0; index--)
        {
            Affect affect = item.Affects[index];

            if (affect.Duration > 0)
            {
                affect.Duration--;

                // The spell weakens as it ages, one level in five.
                if (Roll.Range(random, 0, AgeRollSides) == 0 && affect.Level > 0)
                {
                    affect.Level--;
                }

                continue;
            }

            if (affect.Duration < 0)
            {
                continue;
            }

            // Only the last affect of its kind announces itself running out.
            Affect? next = index > 0 ? item.Affects[index - 1] : null;
            bool announce = next is null || next.Type != affect.Type || next.Duration > 0;

            if (announce && affect.Type > 0)
            {
                ReadOnlySpan<char> message = SkillTable.ObjectWearOffMessageOf(affect.Type);

                if (!message.IsEmpty)
                {
                    Announce(world, sink, item, random, message);
                }
            }

            AffectEngine.RemoveFromObject(item, affect);
        }
    }

    /// <summary>
    /// Takes an object out of the world once its timer runs out, the tail of <c>obj_update</c>.
    /// </summary>
    /// <param name="world">World the object leaves.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="item">Object whose timer expired.</param>
    /// <param name="random">Gameplay generator, carried into the recipient's context.</param>
    /// <param name="destroyed">Objects this sweep has removed, so the loop can skip them.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void Decay(
        MudWorld world,
        ICommandSink sink,
        GameObject item,
        Random random,
        List<GameObject> destroyed)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(destroyed);

        ReadOnlySpan<char> message = DecayMessage(item);

        if (item.CarriedBy is Character carrier)
        {
            if (carrier.Prototype is MobileData keeper && world.GetShop(keeper.Vnum) is not null)
            {
                carrier.Currency += new Currency(0, 0, item.Cost / KeeperCostDivisor);
            }
            else
            {
                CommandContext context = new(carrier, world, sink, random);

                Act.Write(context, message, ActTarget.ToChar, item: item);

                // A floating object is visible to the room, a worn one is not.
                if (item.WearLoc == WearSlots.Float)
                {
                    Act.Write(context, message, ActTarget.ToRoom, item: item);
                }
            }
        }
        else if (item.InRoom is Room room && room.People is Character anchor)
        {
            // The source's untakeable-pit guard cannot fire here: an object in a room is in no
            // container, so a pit's contents have neither anchor and stay silent anyway.
            CommandContext context = new(anchor, world, sink, random);

            Act.Write(context, message, ActTarget.ToRoom, item: item);
            Act.Write(context, message, ActTarget.ToChar, item: item);
        }

        Spill(world, item, destroyed);
        Extract(world, item, destroyed);
    }

    /// <summary>
    /// The decay line for an item type, from the switch in the source.
    /// </summary>
    /// <param name="item">Object about to decay.</param>
    /// <returns>An <c>act</c> format naming the object through <c>$p</c>.</returns>
    public static string DecayMessage(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.ItemType switch
        {
            ItemTypes.Fountain => "$p dries up.",
            ItemTypes.CorpseNpc or ItemTypes.CorpsePlayer => "$p decays into dust.",
            ItemTypes.Food => "$p decomposes.",
            ItemTypes.Potion => "$p has evaporated from disuse.",
            ItemTypes.Portal => "$p fades out of existence.",
            ItemTypes.Container or ItemTypes.Pit => ContainerMessage(item),
            _ => "$p crumbles into dust.",
        };
    }

    /// <summary>
    /// Moves the contents out of a player corpse or a floating container before it goes.
    /// </summary>
    /// <param name="world">World the objects belong to.</param>
    /// <param name="item">Object about to be extracted.</param>
    /// <param name="destroyed">Objects removed by this call, so the sweep can skip them.</param>
    /// <remarks>
    /// The destination ladder is the source's: back into the container that held the dead
    /// object, then the holder's room or pack, then the room, and only then the void. Anything
    /// destroyed on the way takes its own contents with it.
    /// </remarks>
    private static void Spill(MudWorld world, GameObject item, List<GameObject> destroyed)
    {
        bool spills = item.ContentsCount > 0
            && (item.ItemType == ItemTypes.CorpsePlayer || item.WearLoc == WearSlots.Float);

        if (!spills)
        {
            return;
        }

        while (item.Contains is GameObject child)
        {
            if (item.InObject is GameObject holder)
            {
                child.MoveInto(holder);
            }
            else if (item.CarriedBy is Character owner)
            {
                if (item.WearLoc == WearSlots.Float)
                {
                    if (owner.InRoom is Room room)
                    {
                        child.MoveToRoom(room);
                    }
                    else
                    {
                        Extract(world, child, destroyed);
                    }
                }
                else
                {
                    child.MoveToCharacter(owner);
                }
            }
            else if (item.InRoom is Room room)
            {
                child.MoveToRoom(room);
            }
            else
            {
                Extract(world, child, destroyed);
            }
        }
    }

    /// <summary>Unlinks an object and destroys everything still inside it, the <c>extract_obj</c> port.</summary>
    /// <param name="world">World the object leaves.</param>
    /// <param name="item">Object to remove.</param>
    /// <param name="destroyed">Objects removed by this call, so the sweep can skip them.</param>
    private static void Extract(MudWorld world, GameObject item, List<GameObject> destroyed)
    {
        // extract_obj reaches unequip_char through obj_from_char, so the slot is freed first.
        if (item.CarriedBy is Character wearer)
        {
            wearer.Unwear(item);
        }

        item.Detach();

        while (item.Contains is GameObject child)
        {
            Extract(world, child, destroyed);
        }

        world.RemoveGameObject(item);
        destroyed.Add(item);
    }

    /// <summary>Writes a wear-off line about a decaying object to whoever holds or sees it.</summary>
    /// <param name="world">World the object belongs to.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="item">Object the line names.</param>
    /// <param name="random">Gameplay generator, carried into the recipient's context.</param>
    /// <param name="message">The line.</param>
    private static void Announce(
        MudWorld world,
        ICommandSink sink,
        GameObject item,
        Random random,
        ReadOnlySpan<char> message)
    {
        if (item.CarriedBy is Character carrier)
        {
            CommandContext context = new(carrier, world, sink, random);

            Act.Write(context, message, ActTarget.ToChar, item: item);

            if (item.WearLoc == WearSlots.Float)
            {
                Act.Write(context, message, ActTarget.ToRoom, item: item);
            }

            return;
        }

        if (item.InRoom is Room room && room.People is Character anchor)
        {
            CommandContext context = new(anchor, world, sink, random);

            Act.Write(context, message, ActTarget.ToRoom, item: item);
            Act.Write(context, message, ActTarget.ToChar, item: item);
        }
    }

    /// <summary>The container and pit branch of the message switch.</summary>
    /// <param name="item">Object about to decay.</param>
    /// <returns>The line, which names a spill only when the object floats and holds something.</returns>
    private static string ContainerMessage(GameObject item)
    {
        if ((item.WearFlags & WearFlags.WearFloat) == 0)
        {
            return "$p crumbles into dust.";
        }

        return item.ContentsCount > 0
            ? "$p flickers and vanishes, spilling its contents on the floor."
            : "$p flickers and vanishes.";
    }
}
