using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Money;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_drop</c> port from <c>act_obj.c:925</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Kept: <c>drop &lt;obj&gt;</c>, <c>drop all</c>, and <c>drop all.&lt;obj&gt;</c>, the
/// <c>ITEM_NODROP</c> refusal, and the room echo. An object is unequipped on the way down,
/// because dropping what you wear is a normal way to free a slot.
/// </para>
/// <para>
/// The coin form, <c>drop &lt;n&gt; coins</c> or <c>gold</c> or <c>silver</c>, takes the sum out of
/// the purse and leaves a money object in the room through <see cref="MoneyFactory.Create"/>, so
/// the pile can be picked up again. The source's fifty thousand ceiling is kept, and so is its
/// single refusal line for a word that names no metal.
/// </para>
/// </remarks>
public static class DropCommand
{
    /// <summary>Runs <c>drop</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object name, or an <c>all</c> form.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Drop what?");
            return;
        }

        if (character.InRoom is null)
        {
            return;
        }

        if (int.TryParse(word, out int amount))
        {
            DropCoins(context, character, amount, rest);
            return;
        }

        if (!ObjectSearch.IsAll(word, out ReadOnlySpan<char> keyword))
        {
            DropOne(context, character, word);
            return;
        }

        DropAll(context, character, keyword);
    }

    private static void DropOne(in CommandContext context, Character character, ReadOnlySpan<char> word)
    {
        GameObject? item = ObjectSearch.FindCarriedUnworn(character, word);

        if (item is null)
        {
            SendToCharacter.WriteLine(context, "You do not have that item.");
            return;
        }

        if (!ObjectSearch.CanDrop(character, item))
        {
            SendToCharacter.WriteLine(context, "You can't let go of it.");
            return;
        }

        Release(character, item);

        Act.Write(context, "$n drops $p.", ActTarget.ToRoom, null, item);
        Act.Write(context, "You drop $p.", ActTarget.ToChar, null, item);
    }

    private static void DropAll(in CommandContext context, Character character, ReadOnlySpan<char> keyword)
    {
        bool found = false;
        GameObject? item = character.Carrying;

        while (item is not null)
        {
            // Dropping re-links the object, so the next pointer is read before it moves.
            GameObject? next = item.NextContent;

            if (ObjectSearch.MatchesAll(item, keyword)
                && Visibility.CanSeeObject(character, item)
                && item.WearLoc == WearSlots.None
                && ObjectSearch.CanDrop(character, item))
            {
                found = true;
                Release(character, item);
                SendToCharacter.WriteLine(context, "You drop " + item.ShortDescription + ".");
            }

            item = next;
        }

        if (!found)
        {
            SendToCharacter.WriteLine(
                context,
                keyword.IsEmpty
                    ? "You are not carrying anything."
                    : "You are not carrying any " + keyword.ToString() + ".");
            return;
        }

        Act.Write(context, "$n drops some things.", ActTarget.ToRoom);
    }

    /// <summary>
    /// The coin form of <c>do_drop</c>: a number, then the metal or the word <c>coins</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character dropping the coins.</param>
    /// <param name="amount">Coins to drop.</param>
    /// <param name="rest">The word after the number.</param>
    private static void DropCoins(
        in CommandContext context,
        Character character,
        int amount,
        ReadOnlySpan<char> rest)
    {
        ReadOnlySpan<char> kind = ArgumentReader.Word(rest, out _);

        bool isSilver = kind.Equals("coins", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("coin", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("silver", StringComparison.OrdinalIgnoreCase);
        bool isGold = kind.Equals("gold", StringComparison.OrdinalIgnoreCase);
        bool isPlatinum = kind.Equals("platinum", StringComparison.OrdinalIgnoreCase);

        if (amount <= 0 || (!isSilver && !isGold && !isPlatinum))
        {
            SendToCharacter.WriteLine(context, "Sorry, you can't do that.");
            return;
        }

        if (amount > 50_000)
        {
            SendToCharacter.WriteLine(context, "You can't drop that much at once.");
            return;
        }

        Currency purse = isPlatinum
            ? new Currency(amount, 0, 0)
            : isGold
                ? new Currency(0, amount, 0)
                : new Currency(0, 0, amount);

        if (character.Currency.TotalSilver < purse.TotalSilver)
        {
            SendToCharacter.WriteLine(
                context,
                isPlatinum
                    ? "You don't have that much platinum."
                    : isGold ? "You don't have that much gold." : "You don't have that much silver.");

            return;
        }

        if (character.InRoom is not Room room || MoneyFactory.Create(context.World, purse) is not GameObject coins)
        {
            return;
        }

        character.Currency -= purse;
        context.World.AddGameObject(coins);
        room.AddObject(coins);

        Act.Write(context, "$n drops some coins.", ActTarget.ToRoom);

        Span<char> buffer = stackalloc char[96];
        PhraseBuilder phrase = new(buffer);
        phrase.Append("You drop ");
        phrase.Append(amount);
        phrase.Append(isPlatinum ? " platinum." : isGold ? " gold." : " silver.");
        SendToCharacter.WriteLine(context, phrase.Text);
    }

    private static void Release(Character character, GameObject item)
    {
        character.Unwear(item);
        character.InRoom?.AddObject(item);
    }
}
