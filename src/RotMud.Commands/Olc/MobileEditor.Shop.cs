// Ported from RoT 1.4 (rot14-src/src/olc_act.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobCmds;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The mobile editor's commands, the <c>medit_table</c> rows of <c>olc_act.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The record being edited is the session's target vnum, not the room the builder stands in,
/// because <c>EDIT_MOB</c> reads <c>ch-&gt;desc-&gt;pEdit</c> where the room editor reads
/// <c>ch-&gt;in_room</c>. A builder can therefore keep editing one mobile while walking around,
/// which is what makes <c>goto</c> from inside the editor safe here and not in <c>redit</c>.
/// </para>
/// <para>
/// Two rows are not registered. <c>addmprog</c> and <c>delmprog</c> bind and unbind a
/// <c>#MOBPROGS</c> program, and binding is the data half of the MobProg engine in Phase 5;
/// the rows land with <c>mpedit</c>, which is what makes a program worth binding.
/// </para>
/// <para>
/// One source function has no row and is deliberately not ported: <c>medit_shield</c> exists in
/// <c>olc_act.c</c> and toggles <c>shielded_by</c>, but <c>medit_table</c> never names it, so a
/// builder can read the shield column in <c>show</c> and cannot edit it. <c>flag mob &lt;x&gt;
/// shd</c> is the row that does.
/// </para>
/// </remarks>
public static partial class MobileEditor
{
    /// <summary>Edits the keeper's shop, the <c>medit_shop</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Subcommand and its arguments.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Shop(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> first = ArgumentReader.Word(rest, out ReadOnlySpan<char> second);

        if (command.IsEmpty)
        {
            WriteShopSyntax(context);
            return false;
        }

        ShopData? shop = context.World.GetShop(mobile.Vnum);

        if (command.Equals("hours", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryNumber(first, out int opening) || !TryNumber(second, out int closing))
            {
                SendToCharacter.WriteLine(context, "Syntax:  shop hours [#xopening] [#xclosing]");
                return false;
            }

            if (shop is null)
            {
                SendToCharacter.WriteLine(context, "MEdit:  You must create a shop first (shop assign).");
                return false;
            }

            shop.OpenHour = opening;
            shop.CloseHour = closing;
            SendToCharacter.WriteLine(context, "Shop hours set.");
            return true;
        }

        if (command.Equals("profit", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryNumber(first, out int buying) || !TryNumber(second, out int selling))
            {
                SendToCharacter.WriteLine(context, "Syntax:  shop profit [#xbuying%] [#xselling%]");
                return false;
            }

            if (shop is null)
            {
                SendToCharacter.WriteLine(context, "MEdit:  You must create a shop first (shop assign).");
                return false;
            }

            shop.ProfitBuy = buying;
            shop.ProfitSell = selling;
            SendToCharacter.WriteLine(context, "Shop profit set.");
            return true;
        }

        if (command.Equals("type", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryNumber(first, out int slot) || second.Trim().IsEmpty)
            {
                SendToCharacter.WriteLine(context, "Syntax:  shop type [#x0-4] [item type]");
                return false;
            }

            if (slot >= ShopData.TradeTypeCount)
            {
                SendToCharacter.WriteLine(
                    context, $"MEdit:  May sell {ShopData.TradeTypeCount} items max.");
                return false;
            }

            if (shop is null)
            {
                SendToCharacter.WriteLine(context, "MEdit:  You must create a shop first (shop assign).");
                return false;
            }

            if (!FlagTables.TryGetBit(FlagTable.ItemType, ArgumentReader.Word(second, out _), out ulong type))
            {
                SendToCharacter.WriteLine(context, "MEdit:  That type of item is not known.");
                return false;
            }

            shop.BuyTypes[slot] = (int)type;
            SendToCharacter.WriteLine(context, "Shop type set.");
            return true;
        }

        if (command.StartsWith("assign", StringComparison.OrdinalIgnoreCase))
        {
            if (shop is not null)
            {
                SendToCharacter.WriteLine(context, "Mob already has a shop assigned to it.");
                return false;
            }

            if (context.World.GetAreaForVnum(mobile.Vnum) is not Area area)
            {
                return false;
            }

            context.World.AddShop(area, new ShopData
            {
                Keeper = mobile.Vnum,
                ProfitBuy = 0,
                ProfitSell = 0,
                OpenHour = 0,
                CloseHour = 0,
            });

            SendToCharacter.WriteLine(context, "New shop assigned to mobile.");
            return true;
        }

        if (command.StartsWith("remove", StringComparison.OrdinalIgnoreCase))
        {
            if (shop is null)
            {
                SendToCharacter.WriteLine(context, "Mobile is no longer a shopkeeper.");
                return false;
            }

            if (context.World.GetAreaForVnum(mobile.Vnum) is Area area)
            {
                context.World.RemoveShop(area, mobile.Vnum);
            }

            SendToCharacter.WriteLine(context, "Mobile is no longer a shopkeeper.");
            return true;
        }

        WriteShopSyntax(context);
        return false;
    }

    /// <summary>Writes the <c>shop</c> syntax block.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteShopSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:  shop hours [#xopening] [#xclosing]");
        SendToCharacter.WriteLine(context, "         shop profit [#xbuying%] [#xselling%]");
        SendToCharacter.WriteLine(context, "         shop type [#x0-4] [item type]");
        SendToCharacter.WriteLine(context, "         shop assign");
        SendToCharacter.WriteLine(context, "         shop remove");
    }
}
