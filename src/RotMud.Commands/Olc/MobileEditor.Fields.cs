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

    /// <summary>Writes the <c>armor</c> syntax block.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteArmorSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:  ac [ac-pierce [ac-bash [ac-slash [ac-exotic]]]]");
        SendToCharacter.WriteLine(context, "help MOB_AC  gives a list of reasonable ac-values.");
    }
}
