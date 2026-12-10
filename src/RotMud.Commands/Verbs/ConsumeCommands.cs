// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using SpellRoutines = RotMud.Commands.Spells.Spells;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The three verbs that consume something: <c>do_eat</c> (1966), <c>do_drink</c> (1761), and
/// <c>do_quaff</c> (2695) from <c>act_obj.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// These are the only verbs that move the four condition counters outside the tick, and they are
/// what makes hunger and thirst reachable in play at all: a character who never eats drains to
/// zero and then regenerates at half rate, which the tick already models.
/// </para>
/// <para>
/// `drink` takes its numbers from the liquid table: a swallow is the row's sip size, and each
/// counter moves by the swallow times that counter's weight. A drink container ends up emptier;
/// a fountain does not, which is why a fountain is how a player refills.
/// </para>
/// <para>
/// The <c>cubic zirconium</c> and quest-item rules the character generator's grocery shelves
/// would suggest are not here because they are not in this file: they live in <c>do_put</c>,
/// which is <see cref="PutCommand"/> and has carried them since 2.47.
/// </para>
/// </remarks>
public static class ConsumeCommands
{
    /// <summary>Fullness above which a character is told they cannot drink more.</summary>
    private const int DrinkFullnessLimit = 45;

    /// <summary>Fullness above which a character is told they cannot eat more.</summary>
    private const int EatFullnessLimit = 40;

    /// <summary>Drunkenness above which reaching the mouth fails.</summary>
    private const int DrunkenStupor = 10;

    /// <summary>Runs <c>eat</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Food or pill name.</param>
    public static void Eat(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Eat what?");
            return;
        }

        if (actor.Vitals.Stun > 0)
        {
            SendToCharacter.WriteLine(context, "You're still a little woozy.");
            return;
        }

        if (ObjectSearch.FindCarriedUnworn(actor, name) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, "You do not have that item.");
            return;
        }

        if (!Visibility.IsImmortal(actor))
        {
            if (item.ItemType is not (ItemTypes.Food or ItemTypes.Pill))
            {
                SendToCharacter.WriteLine(context, "That's not edible.");
                return;
            }

            if (!actor.IsNpc && actor.Conditions[Conditions.Full] > EatFullnessLimit)
            {
                SendToCharacter.WriteLine(context, "You are too full to eat more.");
                return;
            }
        }

        Act.Write(context, "$n eats $p.", ActTarget.ToRoom, item: item);
        Act.Write(context, "You eat $p.", ActTarget.ToChar, item: item);

        switch (item.ItemType)
        {
            case ItemTypes.Food:
                EatFood(context, actor, item);
                break;

            case ItemTypes.Pill:
                for (int slot = 1; slot <= 4; slot++)
                {
                    ObjCast.Cast(Ambient(context), SlotOf(item, slot), item.Value[0], actor, actor, null);
                }

                break;

            default:
                break;
        }

        SpellRoutines.Extract(context.World, actor, item);
    }

    /// <summary>Runs <c>drink</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Drink container or fountain name.</param>
    public static void Drink(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        GameObject? item;

        if (name.IsEmpty)
        {
            item = FindFountain(actor);

            if (item is null)
            {
                SendToCharacter.WriteLine(context, "Drink what?");
                return;
            }
        }
        else if ((item = ObjectSearch.FindHere(actor, name)) is null)
        {
            SendToCharacter.WriteLine(context, "You can't find it.");
            return;
        }

        if (!actor.IsNpc && actor.Conditions[Conditions.Drunk] > DrunkenStupor)
        {
            SendToCharacter.WriteLine(context, "You fail to reach your mouth.  *Hic*");
            return;
        }

        int amount;
        int liquid;

        switch (item.ItemType)
        {
            case ItemTypes.Fountain:
                liquid = item.Value[2] < 0 ? ResetLiquid(context, item) : item.Value[2];
                amount = Liquids.Get(liquid).SipSize * 3;
                break;

            case ItemTypes.DrinkContainer:
                if (item.Value[1] <= 0)
                {
                    SendToCharacter.WriteLine(context, "It is already empty.");
                    return;
                }

                liquid = item.Value[2] < 0 ? ResetLiquid(context, item) : item.Value[2];
                amount = Math.Min(Liquids.Get(liquid).SipSize, item.Value[1]);
                break;

            default:
                SendToCharacter.WriteLine(context, "You can't drink from that.");
                return;
        }

        if (!actor.IsNpc && !Visibility.IsImmortal(actor) && actor.Conditions[Conditions.Full] > DrinkFullnessLimit)
        {
            SendToCharacter.WriteLine(context, "You're too full to drink more.");
            return;
        }

        LiquidData drink = Liquids.Get(liquid);

        Act.Write(context, "$n drinks $T from $p.", ActTarget.ToRoom, item: item, text: drink.Name);
        Act.Write(context, "You drink $T from $p.", ActTarget.ToChar, item: item, text: drink.Name);

        Regeneration.GainCondition(actor, Conditions.Drunk, amount * drink.Proof / 36);
        Regeneration.GainCondition(actor, Conditions.Full, amount * drink.Full / 4);
        Regeneration.GainCondition(actor, Conditions.Thirst, amount * drink.Thirst / 10);
        Regeneration.GainCondition(actor, Conditions.Hunger, amount * drink.Food / 2);

        if (!actor.IsNpc && actor.Conditions[Conditions.Drunk] > DrunkenStupor)
        {
            SendToCharacter.WriteLine(context, "You feel drunk.");
        }

        if (!actor.IsNpc && actor.Conditions[Conditions.Full] > 40)
        {
            SendToCharacter.WriteLine(context, "You are full.");
        }

        if (!actor.IsNpc && actor.Conditions[Conditions.Thirst] > 40)
        {
            SendToCharacter.WriteLine(context, "Your thirst is quenched.");
        }

        if (liquid == Liquids.Blood && DrinksBlood(actor))
        {
            Vitals vitals = actor.Vitals;

            vitals.Hit = (short)Math.Min(vitals.Hit + (vitals.MaxHit / 20), vitals.MaxHit);
            vitals.Mana = (short)Math.Min(vitals.Mana + (vitals.MaxMana / 15), vitals.MaxMana);
            vitals.Move = (short)Math.Min(vitals.Move + (vitals.MaxMove / 15), vitals.MaxMove);
        }

        if (item.Value[3] != 0)
        {
            Act.Write(context, "$n chokes and gags.", ActTarget.ToRoom);
            SendToCharacter.WriteLine(context, "You choke and gag.");

            AffectEngine.Join(actor, new Affect
            {
                Where = AffectWhere.Affects,
                Type = SpellSlots.Poison,
                Level = Roll.Fuzzy(context.Generator, amount),
                Duration = 3 * amount,
                Location = ApplyLocations.None,
                Modifier = 0,
                BitVector = (ulong)AffectedBy.Poison,
            });
        }

        if (item.Value[0] > 0)
        {
            item.Value[1] -= amount;
        }

        if (item.ItemType == ItemTypes.Fountain && liquid == Liquids.Blood)
        {
            SpellRoutines.Extract(context.World, actor, item);
        }
    }

    /// <summary>Runs <c>quaff</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Potion name.</param>
    public static void Quaff(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Quaff what?");
            return;
        }

        if (ObjectSearch.FindCarriedUnworn(actor, name) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, "You do not have that potion.");
            return;
        }

        if (item.ItemType != ItemTypes.Potion)
        {
            SendToCharacter.WriteLine(context, "You can quaff only potions.");
            return;
        }

        if (actor.Vitals.Stun > 0)
        {
            SendToCharacter.WriteLine(context, "You're still a little woozy.");
            return;
        }

        if (actor.Level < item.Level)
        {
            SendToCharacter.WriteLine(context, "This liquid is too powerful for you to drink.");
            return;
        }

        Act.Write(context, "$n quaffs $p.", ActTarget.ToRoom, item: item);
        Act.Write(context, "You quaff $p.", ActTarget.ToChar, item: item);

        for (int slot = 1; slot <= 4; slot++)
        {
            ObjCast.Cast(Ambient(context), SlotOf(item, slot), item.Value[0], actor, actor, null);
        }

        SpellRoutines.Extract(context.World, actor, item);
    }

    /// <summary>The food half of <c>eat</c>: the two counters, the poison, and the two lines.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character eating.</param>
    /// <param name="item">Food being eaten.</param>
    private static void EatFood(in CommandContext context, Character actor, GameObject item)
    {
        if (!actor.IsNpc)
        {
            int hunger = actor.Conditions[Conditions.Hunger];

            Regeneration.GainCondition(actor, Conditions.Full, item.Value[0]);
            Regeneration.GainCondition(actor, Conditions.Hunger, item.Value[1]);

            if (hunger == 0 && actor.Conditions[Conditions.Hunger] > 0)
            {
                SendToCharacter.WriteLine(context, "You are no longer hungry.");
            }
            else if (actor.Conditions[Conditions.Full] > 40)
            {
                SendToCharacter.WriteLine(context, "You are full.");
            }
        }

        if (item.Value[3] == 0)
        {
            return;
        }

        Act.Write(context, "$n chokes and gags.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context, "You choke and gag.");

        AffectEngine.Join(actor, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = Roll.Fuzzy(context.Generator, item.Value[0]),
            Duration = 2 * item.Value[0],
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)AffectedBy.Poison,
        });
    }

    /// <summary>The first fountain in the room, which a bare <c>drink</c> reaches for.</summary>
    /// <param name="actor">Character drinking.</param>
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

    /// <summary>
    /// Clamps a negative liquid index back to water, the <c>bug()</c> call the source makes
    /// before reading the table.
    /// </summary>
    /// <param name="context">Command context, unused beyond documenting the reset.</param>
    /// <param name="item">Drink container or fountain.</param>
    /// <returns>Water's index.</returns>
    private static int ResetLiquid(in CommandContext context, GameObject item)
    {
        _ = context;
        item.Value[2] = Liquids.Water;

        return Liquids.Water;
    }

    /// <summary>Whether the drinker is one of the two classes that gain from blood.</summary>
    /// <param name="actor">Character drinking.</param>
    /// <returns>Whether the class is a vampire or a lich.</returns>
    private static bool DrinksBlood(Character actor)
    {
        ReadOnlySpan<char> name = ClassTable.NameOf(actor.Class);

        return name.SequenceEqual("vampire") || name.SequenceEqual("lich");
    }

    /// <summary>Reads one of the four spell slots, or -1 when the array is short.</summary>
    /// <param name="item">Item being consumed.</param>
    /// <param name="slot">Slot index.</param>
    /// <returns>The skill slot, or -1.</returns>
    private static int SlotOf(GameObject item, int slot) =>
        (uint)slot < (uint)item.Value.Length ? item.Value[slot] : -1;

    /// <summary>Builds the ambient spell state out of a command context.</summary>
    /// <param name="context">Command context.</param>
    /// <returns>The state the spell routines need.</returns>
    private static SpellContext Ambient(in CommandContext context) =>
        new(context.World, context.Sink, context.Generator, new Fight(context.World, context.Sink, context.Generator));
}
