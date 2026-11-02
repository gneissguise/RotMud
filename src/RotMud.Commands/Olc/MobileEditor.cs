// Ported from RoT 1.4 (ROT1_4Src/src/olc_act.c and ROT1_4Src/src/olc.c).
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
public static class MobileEditor
{
    /// <summary>Width of a vnum column in the record dump, the source's <c>%5d</c>.</summary>
    private const int VnumColumn = 5;

    /// <summary>
    /// Columns per row in the race list, the source's <c>race % 3</c>.
    /// </summary>
    private const int RaceColumns = 3;

    /// <summary>Width of a race cell, the source's <c>%-15s</c>.</summary>
    private const int RaceColumn = 15;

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

    /// <summary>Sets the special procedure, the <c>medit_spec</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Procedure name, or <c>none</c>.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Spec(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.Trim();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  spec [special function]");
            return false;
        }

        if (word.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            mobile.SpecFun = SpecFun.None;
            SendToCharacter.WriteLine(context, "Spec removed.");
            return true;
        }

        if (SpecFuns.TryLookup(word, out SpecFun function))
        {
            mobile.SpecFun = function;
            SendToCharacter.WriteLine(context, "Spec set.");
            return true;
        }

        SendToCharacter.WriteLine(context, "MEdit: No such special function.");
        return false;
    }

    /// <summary>Binds a program to the mobile, the <c>medit_addmprog</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Program vnum, trigger word, and phrase.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// The binding goes to the head of the list and the trigger bit is set on the prototype, which
    /// is what <c>list-&gt;next = pMob-&gt;mprogs; pMob-&gt;mprogs = list</c> and
    /// <c>SET_BIT</c> do. A phrase is required even for a trigger that ignores it, because the
    /// source demands one before it looks the program up.
    /// </remarks>
    public static bool AddMobProg(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> triggerWord = ArgumentReader.Word(rest, out ReadOnlySpan<char> rest2);
        ReadOnlySpan<char> phrase = ArgumentReader.Word(rest2, out _);

        if (!MobProgRuntime.IsNumber(word) || triggerWord.IsEmpty || phrase.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:   addmprog [vnum] [trigger] [phrase]");
            return false;
        }

        if (!FlagTables.TryMatch(FlagTable.MobProg, triggerWord, out ulong bit))
        {
            SendToCharacter.WriteLine(context, "Valid flags are:");

            foreach (FlagEntry entry in FlagTables.EntriesOf(FlagTable.MobProg))
            {
                SendToCharacter.WriteLine(context, entry.Name);
            }

            return false;
        }

        int vnum = (int)MobProgRuntime.ParseNumber(word);

        if (MobStatements.FindProgram(context.World, vnum) is not MobProgData program)
        {
            SendToCharacter.WriteLine(context, "No such MOBProgram.");
            return false;
        }

        MobProgTrigger trigger = (MobProgTrigger)bit;

        mobile.MobProgs.Insert(0, new MobProgBinding
        {
            Trigger = trigger,
            Vnum = vnum,
            Phrase = phrase.ToString(),
            Code = program,
        });

        mobile.MobProgFlags |= trigger;

        SendToCharacter.WriteLine(context, "Mprog Added.");
        return true;
    }

    /// <summary>Unbinds a program, the <c>medit_delmprog</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">One-based position in the binding list, or zero for the head.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// The walk keeps the source's shape, which stops one node short: <c>0</c> means the head, and
    /// any other number removes the node before that many steps rather than that many steps in.
    /// </remarks>
    public static bool DeleteMobProg(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty || !MobProgRuntime.IsNumber(word))
        {
            SendToCharacter.WriteLine(context, "Syntax:  delmprog [#mprog]");
            return false;
        }

        int value = (int)MobProgRuntime.ParseNumber(word);

        if (value < 0)
        {
            SendToCharacter.WriteLine(context, "Only non-negative mprog-numbers allowed.");
            return false;
        }

        if (mobile.MobProgs.Count == 0)
        {
            SendToCharacter.WriteLine(context, "MEdit:  Non existant mprog.");
            return false;
        }

        if (value == 0)
        {
            mobile.MobProgFlags &= ~mobile.MobProgs[0].Trigger;
            mobile.MobProgs.RemoveAt(0);
            SendToCharacter.WriteLine(context, "Mprog removed.");
            return true;
        }

        int index = 0;

        while (index + 1 < mobile.MobProgs.Count && ++index < value)
        {
            // The walk advances one node at a time, exactly as the source's loop does.
        }

        if (index + 1 < mobile.MobProgs.Count)
        {
            MobProgBinding removed = mobile.MobProgs[index + 1];
            mobile.MobProgFlags &= ~removed.Trigger;
            mobile.MobProgs.RemoveAt(index + 1);
            SendToCharacter.WriteLine(context, "Mprog removed.");
            return true;
        }

        SendToCharacter.WriteLine(context, "No such mprog.");
        return false;
    }

    /// <summary>Sets the damage type, the <c>medit_damtype</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Attack word.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// <c>attack_lookup</c> answers zero for a word it does not know, and row zero is
    /// <c>none</c>, so a typo stores <c>none</c> rather than refusing. The source does the same.
    /// </remarks>
    public static bool DamageType(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.Trim();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  damtype [damage message]");
            SendToCharacter.WriteLine(
                context, "For a list of message types, type '? weapon'.");
            return false;
        }

        mobile.DamageType = AttackTable.Lookup(word);
        SendToCharacter.WriteLine(context, "Damage type set.");
        return true;
    }

    /// <summary>Sets the alignment, the <c>medit_align</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New alignment.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Alignment(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  alignment [number]");
            return false;
        }

        mobile.Alignment = value;
        SendToCharacter.WriteLine(context, "Alignment set.");
        return true;
    }

    /// <summary>Sets the level, the <c>medit_level</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New level.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Level(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  level [number]");
            return false;
        }

        mobile.Level = value;
        SendToCharacter.WriteLine(context, "Level set.");
        return true;
    }

    /// <summary>Captures the long description, the <c>medit_desc</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Must be empty.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Description(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!argument.Trim().IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  desc    - line edit");
            return false;
        }

        StringEditorCommands.Append(session, context, mobile.Description, text => mobile.Description = text);
        return true;
    }

    /// <summary>Sets the room line, the <c>medit_long</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New room line.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Long(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  long [string]");
            return false;
        }

        // The source appends the break and then upper-cases whatever landed in slot zero, which
        // is the same character it just read.
        mobile.LongDescription = string.Concat(Capitalise(word.ToString()), "\n\r");
        SendToCharacter.WriteLine(context, "Long description set.");
        return true;
    }

    /// <summary>Sets the short description, the <c>medit_short</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New short description.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Short(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  short [string]");
            return false;
        }

        mobile.ShortDescription = word.ToString();
        SendToCharacter.WriteLine(context, "Short description set.");
        return true;
    }

    /// <summary>Sets the keyword list, the <c>medit_name</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New keywords.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Name(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  name [string]");
            return false;
        }

        mobile.PlayerName = word.ToString();
        SendToCharacter.WriteLine(context, "Name set.");
        return true;
    }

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

    /// <summary>Sets the sex column, the <c>medit_sex</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Sex word.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Sex(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!argument.Trim().IsEmpty
            && FlagTables.TryGetBit(FlagTable.Sex, argument.Trim(), out ulong value))
        {
            mobile.Sex = (int)value;
            SendToCharacter.WriteLine(context, "Sex set.");
            return true;
        }

        SendToCharacter.WriteLine(context, "Syntax: sex [sex]");
        SendToCharacter.WriteLine(context, "Type '? sex' for a list of flags.");
        return false;
    }

    /// <summary>Toggles an <c>ACT_*</c> bit, the <c>medit_act</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Act(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (argument.Trim().IsEmpty
            || !FlagTables.TryParse(FlagTable.Act, argument, out ulong bits)
            || bits == 0)
        {
            SendToCharacter.WriteLine(context, "Syntax: act [flag]");
            SendToCharacter.WriteLine(context, "Type '? act' for a list of flags.");
            return false;
        }

        // A mobile that lost ACT_IS_NPC would stop being a mobile, so the source puts it back.
        mobile.Act = (ActFlags)((ulong)mobile.Act ^ bits) | ActFlags.IsNpc;
        SendToCharacter.WriteLine(context, "Act flag toggled.");
        return true;
    }

    /// <summary>Toggles an <c>AFF_*</c> bit, the <c>medit_affect</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Affect(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (argument.Trim().IsEmpty
            || !FlagTables.TryParse(FlagTable.Affect, argument, out ulong bits)
            || bits == 0)
        {
            SendToCharacter.WriteLine(context, "Syntax: affect [flag]");
            SendToCharacter.WriteLine(context, "Type '? affect' for a list of flags.");
            return false;
        }

        mobile.AffectedBy = (AffectedBy)((ulong)mobile.AffectedBy ^ bits);
        SendToCharacter.WriteLine(context, "Affect flag toggled.");
        return true;
    }

    /// <summary>Sets the four armour classes, the <c>medit_ac</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">One to four numbers.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool ArmorClass(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        Span<int> values = stackalloc int[MobileData.ArmorClassCount];
        ReadOnlySpan<char> rest = argument;
        int count = 0;

        while (count < MobileData.ArmorClassCount)
        {
            ReadOnlySpan<char> word = ArgumentReader.Word(rest, out rest);

            if (word.IsEmpty)
            {
                break;
            }

            if (!TryNumber(word, out values[count]))
            {
                WriteArmorSyntax(context);
                return false;
            }

            count++;
        }

        if (count == 0)
        {
            WriteArmorSyntax(context);
            return false;
        }

        for (int slot = count; slot < MobileData.ArmorClassCount; slot++)
        {
            values[slot] = mobile.ArmorClass[slot];
        }

        values.CopyTo(mobile.ArmorClass);
        SendToCharacter.WriteLine(context, "Ac set.");
        return true;
    }

    /// <summary>Toggles <c>FORM_*</c> bits, the <c>medit_form</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Form(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        Toggle(context, session, argument, FlagTable.Form, "Form toggled.", "form");

    /// <summary>Toggles <c>PART_*</c> bits, the <c>medit_part</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Part(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        Toggle(context, session, argument, FlagTable.Part, "Parts toggled.", "part");

    /// <summary>Toggles <c>IMM_*</c> bits, the <c>medit_imm</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Immunity(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        Toggle(context, session, argument, FlagTable.Immunity, "Immunity toggled.", "imm");

    /// <summary>Toggles <c>RES_*</c> bits, the <c>medit_res</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Resistance(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        Toggle(context, session, argument, FlagTable.Resistance, "Resistance toggled.", "res");

    /// <summary>Toggles <c>VULN_*</c> bits, the <c>medit_vuln</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Vulnerability(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        Toggle(context, session, argument, FlagTable.Vulnerability, "Vulnerability toggled.", "vuln");

    /// <summary>Toggles <c>OFF_*</c> bits, the <c>medit_off</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Offense(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        Toggle(
            context,
            session,
            argument,
            FlagTable.Offense,
            "Offensive behaviour toggled.",
            "off");

    /// <summary>Sets the material, the <c>medit_material</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New material.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Material(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  material [string]");
            return false;
        }

        mobile.Material = word.ToString();
        SendToCharacter.WriteLine(context, "Material set.");
        return true;
    }

    /// <summary>Sets the size, the <c>medit_size</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Size word.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Size(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!argument.Trim().IsEmpty
            && FlagTables.TryGetBit(FlagTable.Size, argument.Trim(), out ulong value))
        {
            mobile.Size = (int)value;
            SendToCharacter.WriteLine(context, "Size set.");
            return true;
        }

        SendToCharacter.WriteLine(context, "Syntax: size [size]");
        SendToCharacter.WriteLine(context, "Type '? size' for a list of sizes.");
        return false;
    }

    /// <summary>Sets the hit dice, the <c>medit_hitdice</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Dice expression.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool HitDice(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        SetDice(context, session, argument, "hitdice", "Hitdice set.", (mobile, dice) => mobile.Hit = dice);

    /// <summary>Sets the mana dice, the <c>medit_manadice</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Dice expression.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool ManaDice(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        SetDice(context, session, argument, "manadice", "Manadice set.", (mobile, dice) => mobile.Mana = dice);

    /// <summary>Sets the damage dice, the <c>medit_damdice</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Dice expression.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool DamageDice(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        SetDice(context, session, argument, "damdice", "Damdice set.", (mobile, dice) => mobile.Damage = dice);

    /// <summary>Sets the race and folds in its flags, the <c>medit_race</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Race name, or <c>?</c> for the list.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Race(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.Trim();

        if (!word.IsEmpty)
        {
            int index = Races.Lookup(word);

            if (index != Races.Unique)
            {
                RaceEntry entry = Races.At(index);

                mobile.Race = index;
                mobile.Act |= entry.Act;
                mobile.AffectedBy |= entry.Affected;
                mobile.ShieldedBy |= entry.Shielded;
                mobile.Offense |= entry.Offense;
                mobile.Immunity |= entry.Immunity;
                mobile.Resistance |= entry.Resistance;
                mobile.Vulnerability |= entry.Vulnerability;
                mobile.Form |= entry.Form;
                mobile.Parts |= entry.Parts;

                SendToCharacter.WriteLine(context, "Race set.");
                return true;
            }
        }

        if (word.Length == 1 && word[0] == '?')
        {
            SendToCharacter.Write(context, "Available races are:");

            for (int index = 0; index < Races.Count; index++)
            {
                if (index % RaceColumns == 0)
                {
                    SendToCharacter.Write(context, "\n\r");
                }

                SendToCharacter.Write(context, " " + PadRight(Races.NameOf(index), RaceColumn));
            }

            SendToCharacter.Write(context, "\n\r");
            return false;
        }

        SendToCharacter.WriteLine(context, "Syntax:  race [race]");
        SendToCharacter.WriteLine(context, "Type 'race ?' for a list of races.");
        return false;
    }

    /// <summary>Sets the start or default position, the <c>medit_position</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Slot word and position word.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Position(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> word = ArgumentReader.Word(rest, out _);

        if ("start".StartsWith(command, StringComparison.OrdinalIgnoreCase)
            && !command.IsEmpty
            && FlagTables.TryGetBit(FlagTable.Position, word, out ulong start))
        {
            mobile.StartPosition = (int)start;
            SendToCharacter.WriteLine(context, "Start position set.");
            return true;
        }

        if ("default".StartsWith(command, StringComparison.OrdinalIgnoreCase)
            && !command.IsEmpty
            && FlagTables.TryGetBit(FlagTable.Position, word, out ulong fallback))
        {
            mobile.DefaultPosition = (int)fallback;
            SendToCharacter.WriteLine(context, "Default position set.");
            return true;
        }

        SendToCharacter.WriteLine(context, "Syntax:  position [start/default] [position]");
        SendToCharacter.WriteLine(context, "Type '? position' for a list of positions.");
        return false;
    }

    /// <summary>Sets the carried wealth, the <c>medit_gold</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New wealth.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Wealth(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  wealth [number]");
            return false;
        }

        mobile.Wealth = value;
        SendToCharacter.WriteLine(context, "Wealth set.");
        return true;
    }

    /// <summary>Sets the hit roll, the <c>medit_hitroll</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New hit roll.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool HitRoll(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  hitroll [number]");
            return false;
        }

        mobile.HitRoll = value;
        SendToCharacter.WriteLine(context, "Hitroll set.");
        return true;
    }

    /// <summary>Sets or lists the group, the <c>medit_group</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Number, or <c>show</c> and a number.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Group(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (argument.Trim().IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax: group [number]");
            SendToCharacter.WriteLine(context, "        group show [number]");
            return false;
        }

        if (TryNumber(argument, out int value))
        {
            mobile.Group = value;
            SendToCharacter.WriteLine(context, "Group set.");
            return true;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (command.Equals("show", StringComparison.Ordinal)
            && TryNumber(rest, out int wanted))
        {
            if (wanted == 0)
            {
                SendToCharacter.WriteLine(context, "Are you crazy?");
                return false;
            }

            StringBuilder text = new();
            int found = 0;

            foreach (Area area in context.World.Areas)
            {
                foreach (MobileData peer in area.Mobiles)
                {
                    if (peer.Group == wanted)
                    {
                        text.Append('[').Append(Pad(peer.Vnum, VnumColumn)).Append("] ")
                            .Append(peer.PlayerName).Append('\n').Append('\r');
                        found++;
                    }
                }
            }

            if (found == 0)
            {
                SendToCharacter.WriteLine(context, "No mobs in that group.");
                return false;
            }

            context.Sink.Page(context.Character, text.ToString());
            return false;
        }

        return false;
    }

    /// <summary>Creates an empty prototype, the <c>medit_create</c> body.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>The new prototype, or null when the vnum was refused.</returns>
    private static MobileData? CreateMobile(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument)
    {
        if (!TryNumber(argument, out int vnum) || vnum == 0)
        {
            SendToCharacter.WriteLine(context, "Syntax:  medit create [vnum]");
            return null;
        }

        if (context.World.GetAreaForVnum(vnum) is not Area area)
        {
            SendToCharacter.WriteLine(context, "MEdit:  That vnum is not assigned an area.");
            return null;
        }

        if (!OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, "MEdit:  Vnum in an area you cannot build in.");
            return null;
        }

        if (context.World.GetMobilePrototype(vnum) is not null)
        {
            SendToCharacter.WriteLine(context, "MEdit:  Mobile vnum already exists.");
            return null;
        }

        MobileData prototype = new()
        {
            Vnum = vnum,
            PlayerName = "new mobile",
            ShortDescription = "a new mobile",
            LongDescription = "A new mobile stands here.\n\r",
            Description = "A new mobile.\n\r",
            Act = ActFlags.IsNpc,
        };

        if (context.World.AddMobile(area, prototype) is not MobileData created)
        {
            SendToCharacter.WriteLine(context, "MEdit:  Mobile vnum already exists.");
            return null;
        }

        session.Open(OlcState.Mobile, created.Vnum);
        SendToCharacter.WriteLine(context, "Mobile Created.");
        return created;
    }

    /// <summary>Shared body of the three flag togglers that own one vector each.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <param name="table">Flag table to read the words from.</param>
    /// <param name="message">Line printed on success.</param>
    /// <param name="name">Row word, used in both the syntax line and the hint.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool Toggle(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        FlagTable table,
        string message,
        string name)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (argument.Trim().IsEmpty
            || !FlagTables.TryParse(table, argument, out ulong bits)
            || bits == 0)
        {
            SendToCharacter.WriteLine(context, $"Syntax: {name} [flags]");
            SendToCharacter.WriteLine(context, $"Type '? {name}' for a list of flags.");
            return false;
        }

        switch (table)
        {
            case FlagTable.Form:
                mobile.Form = (FormFlags)((ulong)mobile.Form ^ bits);
                break;
            case FlagTable.Part:
                mobile.Parts = (PartFlags)((ulong)mobile.Parts ^ bits);
                break;
            case FlagTable.Immunity:
                mobile.Immunity = (ImmunityFlags)((ulong)mobile.Immunity ^ bits);
                break;
            case FlagTable.Resistance:
                mobile.Resistance = (ResistanceFlags)((ulong)mobile.Resistance ^ bits);
                break;
            case FlagTable.Vulnerability:
                mobile.Vulnerability = (VulnerabilityFlags)((ulong)mobile.Vulnerability ^ bits);
                break;
            case FlagTable.Offense:
                mobile.Offense = (OffenseFlags)((ulong)mobile.Offense ^ bits);
                break;
            default:
                return false;
        }

        SendToCharacter.WriteLine(context, message);
        return true;
    }

    /// <summary>Shared body of the three dice setters.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Dice expression.</param>
    /// <param name="word">Row word, used in the syntax line.</param>
    /// <param name="message">Line printed on success.</param>
    /// <param name="store">Setter for the chosen pool.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool SetDice(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        string word,
        string message,
        Action<MobileData, DiceRoll> store)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!TryDice(argument, out DiceRoll dice))
        {
            SendToCharacter.WriteLine(context, $"Syntax:  {word} <number> d <type> + <bonus>");
            return false;
        }

        store(mobile, dice);
        SendToCharacter.WriteLine(context, message);
        return true;
    }

    /// <summary>
    /// Reads <c>&lt;number&gt; d &lt;type&gt; + &lt;bonus&gt;</c> the way the source's digit
    /// scanner does: three runs of digits with anything between them ignored.
    /// </summary>
    /// <param name="argument">Text to read.</param>
    /// <param name="dice">Parsed dice.</param>
    /// <returns>Whether three usable numbers were found.</returns>
    private static bool TryDice(ReadOnlySpan<char> argument, out DiceRoll dice)
    {
        dice = default;

        if (!TryRun(argument, out int count, out ReadOnlySpan<char> rest)
            || !TryRun(rest, out int sides, out rest)
            || !TryRun(rest, out int bonus, out _))
        {
            return false;
        }

        if (count < 1 || sides < 1 || bonus < 0)
        {
            return false;
        }

        dice = new DiceRoll(count, sides, bonus);
        return true;
    }

    /// <summary>Reads one run of digits, skipping whatever precedes it.</summary>
    /// <param name="text">Text to read.</param>
    /// <param name="value">The number found.</param>
    /// <param name="rest">Text after the run.</param>
    /// <returns>Whether a run of digits was found.</returns>
    private static bool TryRun(ReadOnlySpan<char> text, out int value, out ReadOnlySpan<char> rest)
    {
        value = 0;
        int index = 0;

        while (index < text.Length && !char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        int start = index;

        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        rest = text[index..];

        if (index == start)
        {
            return false;
        }

        return int.TryParse(text[start..index], out value);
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

    /// <summary>Writes the <c>armor</c> syntax block.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteArmorSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:  ac [ac-pierce [ac-bash [ac-slash [ac-exotic]]]]");
        SendToCharacter.WriteLine(context, "help MOB_AC  gives a list of reasonable ac-values.");
    }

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

    /// <summary>The prototype the session is editing, the <c>EDIT_MOB</c> macro.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <returns>The prototype, or null when the target is gone.</returns>
    private static MobileData? Editing(in CommandContext context, OlcSession session) =>
        session.State == OlcState.Mobile
            ? context.World.GetMobilePrototype(session.TargetVnum)
            : null;

    /// <summary>Prints a sex index, the source's four-way choice.</summary>
    /// <param name="sex">Sex index.</param>
    /// <returns>The word.</returns>
    private static ReadOnlySpan<char> SexName(int sex) => sex switch
    {
        1 => "male",
        2 => "female",
        3 => "random",
        _ => "neutral",
    };

    /// <summary>Upper-cases the first character of a string, the <c>capitalize</c> port.</summary>
    /// <param name="word">Text to capitalise.</param>
    /// <returns>The text with its first character upper-cased.</returns>
    private static string Capitalise(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Right-aligns a number to a column, the source's <c>%5d</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string Pad(int value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Right-aligns a long to a column, the source's <c>%5ld</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string PadLong(long value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Right-aligns a number, the source's <c>%2d</c> style columns.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string PadSpace(int value, int width) => Pad(value, width);

    /// <summary>Left-aligns text to a column, the source's <c>%-3d</c> and <c>%-15s</c>.</summary>
    /// <param name="text">Text to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded text.</returns>
    private static string PadRight(string text, int width) =>
        text.Length >= width ? text : text + new string(' ', width - text.Length);

    /// <summary>Right-aligns text to a column, the source's <c>%7s</c>.</summary>
    /// <param name="text">Text to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded text.</returns>
    private static string PadLeft(ReadOnlySpan<char> text, int width) =>
        text.Length >= width ? text.ToString() : new string(' ', width - text.Length) + text.ToString();

    /// <summary>Parses a whole argument as a number, the <c>is_number</c> plus <c>atoi</c> pair.</summary>
    /// <param name="word">Argument to read.</param>
    /// <param name="value">Parsed value.</param>
    /// <returns>Whether the argument is a number.</returns>
    private static bool TryNumber(ReadOnlySpan<char> word, out int value)
    {
        word = word.Trim();

        if (word.IsEmpty)
        {
            value = 0;
            return false;
        }

        return int.TryParse(word, out value);
    }
}
