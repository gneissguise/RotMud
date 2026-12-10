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
    /// <summary>Prints the mobile record, the <c>medit_show</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool Show(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        WriteRecord(context, mobile);
        return false;
    }

    /// <summary>Prints a mobile record, the body both <c>medit show</c> and <c>redis mshow</c> use.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="mobile">Prototype to dump.</param>
    public static void WriteRecord(in CommandContext context, MobileData mobile)
    {
        ArgumentNullException.ThrowIfNull(mobile);

        Area? area = context.World.GetAreaForVnum(mobile.Vnum);
        StringBuilder text = new();

        text.Append("Name:        [").Append(mobile.PlayerName).Append("]\n\r");
        text.Append("Area:        [").Append(Pad(area?.Vnum ?? -1, VnumColumn)).Append("] ")
            .Append(area?.Name ?? "No Area").Append('\n').Append('\r');
        text.Append("Act:         [").Append(FlagTables.Format(FlagTable.Act, (ulong)mobile.Act))
            .Append("]\n\r");
        text.Append("Vnum:        [").Append(Pad(mobile.Vnum, VnumColumn)).Append("]\n\r");
        text.Append("Sex:         [").Append(SexName(mobile.Sex)).Append("]\n\r");
        text.Append("Group:       [").Append(Pad(mobile.Group, VnumColumn)).Append("]\n\r");
        text.Append("Race:        [").Append(Races.NameOf(mobile.Race)).Append("]\n\r");
        text.Append("Level:       [").Append(PadSpace(mobile.Level, 2)).Append("]\n\r");
        text.Append("Align:       [").Append(PadSpace(mobile.Alignment, 4)).Append("]\n\r");
        text.Append("Hitroll:     [").Append(mobile.HitRoll).Append("]\n\r");
        text.Append("Dam Type:    [").Append(AttackTable.NameOf(mobile.DamageType)).Append("]\n\r");
        AppendDice(text, "Hit dice:    ", mobile.Hit);
        AppendDice(text, "Damage dice: ", mobile.Damage);
        AppendDice(text, "Mana dice:   ", mobile.Mana);
        text.Append("Affected by: [")
            .Append(FlagTables.Format(FlagTable.Affect, (ulong)mobile.AffectedBy)).Append("]\n\r");
        text.Append("Shields    : [")
            .Append(FlagTables.Format(FlagTable.Shield, (ulong)mobile.ShieldedBy)).Append("]\n\r");
        text.Append("Armor:       [pierce: ").Append(mobile.ArmorClass[0])
            .Append("  bash: ").Append(mobile.ArmorClass[1])
            .Append("  slash: ").Append(mobile.ArmorClass[2])
            .Append("  magic: ").Append(mobile.ArmorClass[3]).Append("]\n\r");
        text.Append("Form:        [").Append(FlagTables.Format(FlagTable.Form, (ulong)mobile.Form))
            .Append("]\n\r");
        text.Append("Parts:       [").Append(FlagTables.Format(FlagTable.Part, (ulong)mobile.Parts))
            .Append("]\n\r");
        text.Append("Imm:         [")
            .Append(FlagTables.Format(FlagTable.Immunity, (ulong)mobile.Immunity)).Append("]\n\r");
        text.Append("Res:         [")
            .Append(FlagTables.Format(FlagTable.Resistance, (ulong)mobile.Resistance))
            .Append("]\n\r");
        text.Append("Vuln:        [")
            .Append(FlagTables.Format(FlagTable.Vulnerability, (ulong)mobile.Vulnerability))
            .Append("]\n\r");
        text.Append("Off:         [")
            .Append(FlagTables.Format(FlagTable.Offense, (ulong)mobile.Offense)).Append("]\n\r");
        text.Append("Size:        [").Append(FlagTables.Format(FlagTable.Size, (ulong)mobile.Size))
            .Append("]\n\r");
        text.Append("Material:    [").Append(mobile.Material).Append("]\n\r");
        text.Append("Start pos.   [")
            .Append(FlagTables.Format(FlagTable.Position, (ulong)mobile.StartPosition))
            .Append("]\n\r");
        text.Append("Default pos  [")
            .Append(FlagTables.Format(FlagTable.Position, (ulong)mobile.DefaultPosition))
            .Append("]\n\r");
        text.Append("Wealth:      [").Append(PadLong(mobile.Wealth, VnumColumn)).Append("]\n\r");

        if (mobile.SpecFun != SpecFun.None)
        {
            text.Append("Spec fun:    [").Append(SpecFuns.NameOf(mobile.SpecFun)).Append("]\n\r");
        }

        text.Append("Short descr: ").Append(mobile.ShortDescription).Append('\n').Append('\r');
        text.Append("Long descr:\n\r").Append(mobile.LongDescription);
        text.Append("Description:\n\r").Append(mobile.Description);

        AppendShop(context, text, mobile);
        AppendMobProgs(text, mobile);

        SendToCharacter.Write(context, text.ToString());
    }

    /// <summary>
    /// Dumps a mobile by vnum without opening its editor, the <c>redit_mshow</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state, which this row does not touch.</param>
    /// <param name="argument">Vnum to dump.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool Inspect(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument)
    {
        if (argument.Trim().IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  mshow <vnum>");
            return false;
        }

        if (!TryNumber(argument, out int vnum))
        {
            SendToCharacter.WriteLine(context, "REdit: Enter a number.");
            return false;
        }

        if (context.World.GetMobilePrototype(vnum) is not MobileData mobile)
        {
            SendToCharacter.WriteLine(context, "REdit:  That mobile does not exist.");
            return false;
        }

        WriteRecord(context, mobile);
        return false;
    }

    /// <summary>Creates a mobile prototype, the <c>medit_create</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Create(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        CreateMobile(context, session, argument) is not null;

    /// <summary>Appends one dice line, the source's <c>%2dd%-3d+%4d</c>.</summary>
    /// <param name="text">Builder holding the dump.</param>
    /// <param name="label">Column label, already padded.</param>
    /// <param name="dice">Dice to print.</param>
    private static void AppendDice(StringBuilder text, string label, DiceRoll dice)
    {
        text.Append(label).Append('[').Append(PadSpace(dice.Count, 2)).Append('d')
            .Append(PadRight(dice.Sides.ToString(), 3)).Append('+')
            .Append(PadSpace(dice.Bonus, 4)).Append("]\n\r");
    }

    /// <summary>Appends the shop block, the source's <c>pShop</c> section.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="text">Builder holding the dump.</param>
    /// <param name="mobile">Mobile being shown.</param>
    private static void AppendShop(in CommandContext context, StringBuilder text, MobileData mobile)
    {
        if (context.World.GetShop(mobile.Vnum) is not ShopData shop)
        {
            return;
        }

        text.Append("Shop data for [").Append(Pad(shop.Keeper, VnumColumn)).Append("]:\n\r");
        text.Append("  Markup for purchaser: ").Append(shop.ProfitBuy).Append("%\n\r");
        text.Append("  Markdown for seller:  ").Append(shop.ProfitSell).Append("%\n\r");
        text.Append("  Hours: ").Append(shop.OpenHour).Append(" to ").Append(shop.CloseHour)
            .Append(".\n\r");

        bool header = false;

        for (int slot = 0; slot < shop.BuyTypes.Length; slot++)
        {
            if (shop.BuyTypes[slot] == 0)
            {
                continue;
            }

            if (!header)
            {
                text.Append("  Number Trades Type\n\r");
                text.Append("  ------ -----------\n\r");
                header = true;
            }

            text.Append("  [").Append(PadSpace(slot, 4)).Append("] ")
                .Append(FlagTables.Format(FlagTable.ItemType, (ulong)shop.BuyTypes[slot]))
                .Append('\n').Append('\r');
        }
    }

    /// <summary>Appends the MobProg block, the source's <c>mprogs</c> section.</summary>
    /// <param name="text">Builder holding the dump.</param>
    /// <param name="mobile">Mobile being shown.</param>
    private static void AppendMobProgs(StringBuilder text, MobileData mobile)
    {
        if (mobile.MobProgs.Count == 0)
        {
            return;
        }

        text.Append("\n\rMOBPrograms for [").Append(Pad(mobile.Vnum, VnumColumn)).Append("]:\n\r");
        text.Append(" Number Vnum Trigger Phrase\n\r");
        text.Append(" ------ ---- ------- ------\n\r");

        for (int index = 0; index < mobile.MobProgs.Count; index++)
        {
            MobProgBinding binding = mobile.MobProgs[index];

            text.Append('[').Append(Pad(index, VnumColumn)).Append("] ")
                .Append(PadSpace(binding.Vnum, 4)).Append(' ')
                .Append(PadLeft(MobProgTriggers.NameOf(binding.Trigger), 7)).Append(' ')
                .Append(binding.Phrase).Append('\n').Append('\r');
        }
    }
}
