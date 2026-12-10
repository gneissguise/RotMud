// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobProg;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Money;

/// <summary>
/// The <c>do_give</c> port from <c>act_obj.c:1141</c>: hand coins or an object to someone in
/// the room.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Two shapes share one verb. A number in front of the word <c>coins</c>, <c>gold</c>,
/// <c>silver</c>, or <c>platinum</c> moves currency, and everything else is an object, which
/// has to be unworn first and has to fit in the receiver's hands. The fifty thousand ceiling
/// on a single gift is the source's anti-laundering limit.
/// </para>
/// <para>
/// The tails are all here: a shopkeeper hands the gift back with a line about selling instead, a
/// mortal may not hand over a quest item or a voodoo doll, the bribe trigger prices the gift in
/// silver, and the money changer is reached only to refuse and refund, which is what ROT 1.4
/// left of it.
/// </para>
/// </remarks>
public static class GiveCommand
{
    /// <summary>Most coins a single gift may move.</summary>
    private const int MaximumCoins = 50_000;

    /// <summary>Runs <c>give</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">What to give, and to whom.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        ReadOnlySpan<char> first = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> second = ArgumentReader.Word(rest, out ReadOnlySpan<char> remainder);

        if (first.IsEmpty || second.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Give what to whom?");
            return;
        }

        if (int.TryParse(first, out int amount))
        {
            GiveCoins(context, actor, amount, second, remainder);
            return;
        }

        GiveObject(context, actor, first, second);
    }

    private static void GiveCoins(
        in CommandContext context,
        Character actor,
        int amount,
        ReadOnlySpan<char> kind,
        ReadOnlySpan<char> rest)
    {
        bool isSilver = kind.Equals("silver", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("coins", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("coin", StringComparison.OrdinalIgnoreCase);
        bool isGold = kind.Equals("gold", StringComparison.OrdinalIgnoreCase);
        bool isPlatinum = kind.Equals("platinum", StringComparison.OrdinalIgnoreCase);

        if (amount <= 0 || (!isSilver && !isGold && !isPlatinum))
        {
            SendToCharacter.WriteLine(context, "Sorry, you can't do that.");
            return;
        }

        ReadOnlySpan<char> targetName = ArgumentReader.Word(rest, out _);

        if (targetName.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Give what to whom?");
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, actor.InRoom, targetName);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        Currency gift = isPlatinum
            ? new Currency(amount, 0, 0)
            : isGold
                ? new Currency(0, amount, 0)
                : new Currency(0, 0, amount);

        if (actor.Currency.TotalSilver < gift.TotalSilver)
        {
            SendToCharacter.WriteLine(context, "You haven't got that much.");
            return;
        }

        if (amount > MaximumCoins)
        {
            SendToCharacter.WriteLine(context, "You can't give that much all at once.");
            return;
        }

        actor.Currency -= gift;
        victim.Currency += gift;

        Act.Write(context, "$n gives $N some money.", ActTarget.ToNotVictim, victim);

        Span<char> buffer = stackalloc char[96];
        PhraseBuilder phrase = new(buffer);

        phrase.Append("$n gives you ");
        phrase.Append(amount);
        phrase.Append(isPlatinum ? " platinum." : isGold ? " gold." : " silver.");
        Act.Write(context, phrase.Text, ActTarget.ToVictim, victim);

        phrase.Clear();
        phrase.Append("You give $N ");
        phrase.Append(amount);
        phrase.Append(isPlatinum ? " platinum." : isGold ? " gold." : " silver.");
        Act.Write(context, phrase.Text, ActTarget.ToChar, victim);

        // The bribe trigger sees the gift converted to silver, which is what the source's
        // `silver ? amount : amount * 100` does; platinum is converted at the gold rate, exactly
        // as the source converts it.
        if (victim.IsNpc && Triggers.Has(victim, MobProgTrigger.Bribe))
        {
            Triggers.Bribe(context, victim, actor, isSilver ? amount : amount * 100);
        }

        // ROT 1.4 disabled the changer: the reachable branch refuses and hands the coins
        // back, which is why the refund is here rather than an exchange rate.
        if (victim.IsNpc && (victim.Act & ActFlags.IsChanger) != 0 && !actor.IsNpc)
        {
            CommandContext keeperContext = new(victim, context.World, context.Sink, context.Generator);

            Act.Write(
                keeperContext,
                "$n tells you '{aI'm sorry, I no longer provide this service.{x'.",
                ActTarget.ToVictim,
                actor);

            actor.Reply = victim;

            victim.Currency -= gift;
            actor.Currency += gift;

            phrase.Clear();
            phrase.Append("$n gives you ");
            phrase.Append(amount);
            phrase.Append(isPlatinum ? " platinum." : isGold ? " gold." : " silver.");
            Act.Write(keeperContext, phrase.Text, ActTarget.ToVictim, actor);

            phrase.Clear();
            phrase.Append("You give $N ");
            phrase.Append(amount);
            phrase.Append(isPlatinum ? " platinum." : isGold ? " gold." : " silver.");
            Act.Write(keeperContext, phrase.Text, ActTarget.ToChar, actor);
        }
    }

    private static void GiveObject(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> targetName)
    {
        GameObject? item = ObjectSearch.FindCarriedUnworn(actor, name);

        if (item is null)
        {
            SendToCharacter.WriteLine(context, "You do not have that item.");
            return;
        }

        if (item.WearLoc != WearSlots.None)
        {
            SendToCharacter.WriteLine(context, "You must remove it first.");
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, actor.InRoom, targetName);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        // A shopkeeper will not take a gift: the trade verbs are the way to their stock.
        if (victim.IsNpc
            && victim.Prototype is MobileData prototype
            && context.World.GetShop(prototype.Vnum) is not null)
        {
            Act.Write(
                context,
                "$N tells you '{aSorry, you'll have to sell that{x'.",
                ActTarget.ToChar,
                victim);

            actor.Reply = victim;
            return;
        }

        if (!ObjectSearch.CanDrop(actor, item))
        {
            SendToCharacter.WriteLine(context, "You can't let go of it.");
            return;
        }

        // The two object families a mortal may not hand over, because either one would let a
        // player pass a quest marker or a doll to somebody else and take it back clean.
        if (actor.Level <= Levels.Hero
            && (item.ExtraFlags & ExtraFlags.Quest) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't give quest items.");
            return;
        }

        if (actor.Level <= Levels.Hero && item.Vnum == ObjectVnums.Voodoo)
        {
            SendToCharacter.WriteLine(context, "You can't give voodoo dolls.");
            return;
        }

        switch (victim.CheckCarry(item))
        {
            case CarryLimit.Count:
                Act.Write(context, "$N has $S hands full.", ActTarget.ToChar, victim);
                return;

            case CarryLimit.Weight:
                Act.Write(context, "$N can't carry that much weight.", ActTarget.ToChar, victim);
                return;
        }

        if (!Visibility.CanSeeObject(victim, item))
        {
            Act.Write(context, "$N can't see it.", ActTarget.ToChar, victim);
            return;
        }

        victim.AddCarried(item);

        Act.Write(context, "$n gives $p to $N.", ActTarget.ToNotVictim, victim, item);
        Act.Write(context, "$n gives you $p.", ActTarget.ToVictim, victim, item);
        Act.Write(context, "You give $p to $N.", ActTarget.ToChar, victim, item);

        if (victim.IsNpc && Triggers.Has(victim, MobProgTrigger.Give))
        {
            Triggers.Give(context, victim, actor, item);
        }
    }
}
