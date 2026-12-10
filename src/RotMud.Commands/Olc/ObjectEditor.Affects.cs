// Ported from RoT 1.4 (rot14-src/src/olc_act.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The object editor's commands, the <c>oedit_table</c> rows of <c>olc_act.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The record is the session's target vnum, the <c>EDIT_OBJ</c> macro, so a builder can keep
/// editing one object while walking around, the same way <c>medit</c> works.
/// </para>
/// <para>
/// The five <c>v0</c> to <c>v4</c> rows speak each item type's own vocabulary through
/// <see cref="ObjectValues"/>: a light's hours, a wand's charges and spell, a weapon's class and
/// dice and damage type, a container's capacity and key, a liquid's name, and so on. A row the
/// type does not use answers its help entry, and the record dump ends with the same worded block
/// a set prints afterwards.
/// </para>
/// </remarks>
public static partial class ObjectEditor
{
    /// <summary>Adds a typed affect, the <c>oedit_addaffect</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Location word and modifier.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool AddAffect(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        ReadOnlySpan<char> location = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> modifier = ArgumentReader.Word(rest, out _);

        if (location.IsEmpty || !TryNumber(modifier, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  addaffect [location] [#xmod]");
            return false;
        }

        if (!TryApplyLocation(location, out int where))
        {
            SendToCharacter.WriteLine(context, "Valid affects are:");
            ShowApplyHelp(context);
            return false;
        }

        item.Affects.Insert(0, new AffectData
        {
            Where = AffectWhere.Object,
            Location = where,
            Modifier = value,
            Level = item.Level,
        });

        SendToCharacter.WriteLine(context, "Affect added.");
        return true;
    }

    /// <summary>Adds an affect with a bit vector, the <c>oedit_addapply</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Apply type, location, modifier, and bit vector word.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// The type word chooses the vector the affect lands in, and the bit vector is read from the
    /// table <c>bitvector_type</c> pairs with that type, which is why <c>object</c> reads the
    /// <c>apply</c> table rather than a flag table of its own.
    /// </remarks>
    public static bool AddApply(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        ReadOnlySpan<char> type = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> location = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> modifier = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> vector = ArgumentReader.Word(rest, out _);

        if (!TryApplyType(type, out AffectWhere where, out FlagTable table, out string hint))
        {
            SendToCharacter.WriteLine(context, "Invalid apply type. Valid apply types are:");
            ShowApplyTypeHelp(context);
            return false;
        }

        if (!TryApplyLocation(location, out int locationValue))
        {
            SendToCharacter.WriteLine(context, "Valid applys are:");
            ShowApplyHelp(context);
            return false;
        }

        if (!FlagTables.TryGetBit(table, vector, out ulong bits))
        {
            SendToCharacter.WriteLine(context, "Invalid bitvector type.");
            SendToCharacter.WriteLine(context, "Valid bitvector types are:");
            SendToCharacter.WriteLine(context, $"help {hint} gives a list of flags.");
            return false;
        }

        if (!TryNumber(modifier, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  addapply [type] [location] [#xmod] [bitvector]");
            return false;
        }

        item.Affects.Insert(0, new AffectData
        {
            Where = where,
            Location = locationValue,
            Modifier = value,
            Level = item.Level,
            BitVector = bits,
        });

        SendToCharacter.WriteLine(context, "Apply added.");
        return true;
    }

    /// <summary>Removes an affect by number, the <c>oedit_delaffect</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Affect number.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool DeleteAffect(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (!TryNumber(argument, out int index))
        {
            SendToCharacter.WriteLine(context, "Syntax:  delaffect [#xaffect]");
            return false;
        }

        if (index < 0)
        {
            SendToCharacter.WriteLine(context, "Only non-negative affect-numbers allowed.");
            return false;
        }

        if (item.Affects.Count == 0)
        {
            SendToCharacter.WriteLine(context, "OEdit:  Non-existant affect.");
            return false;
        }

        if (index >= item.Affects.Count)
        {
            SendToCharacter.WriteLine(context, "No such affect.");
            return false;
        }

        item.Affects.RemoveAt(index);
        SendToCharacter.WriteLine(context, "Affect removed.");
        return true;
    }

    /// <summary>Reads an apply location word, the <c>apply_flags</c> lookup.</summary>
    /// <param name="word">Word typed by a builder.</param>
    /// <param name="location">Apply location index.</param>
    /// <returns>Whether the word named a location.</returns>
    private static bool TryApplyLocation(ReadOnlySpan<char> word, out int location)
    {
        location = 0;

        if (word.IsEmpty || !FlagTables.TryGetBit(FlagTable.Apply, word, out ulong value))
        {
            return false;
        }

        location = (int)value;
        return true;
    }

    /// <summary>Reads an apply type word, the <c>apply_types</c> lookup.</summary>
    /// <param name="word">Word typed by a builder.</param>
    /// <param name="where">Vector the affect lands in.</param>
    /// <param name="table">Flag table the bit vector is read from.</param>
    /// <param name="hint">Help word the source prints for that table.</param>
    /// <returns>Whether the word named a type.</returns>
    private static bool TryApplyType(
        ReadOnlySpan<char> word,
        out AffectWhere where,
        out FlagTable table,
        out string hint)
    {
        where = AffectWhere.Object;
        table = FlagTable.Apply;
        hint = "apply";

        if (word.Equals("affects", StringComparison.OrdinalIgnoreCase))
        {
            where = AffectWhere.Affects;
            table = FlagTable.Affect;
            hint = "affect";
            return true;
        }

        if (word.Equals("object", StringComparison.OrdinalIgnoreCase))
        {
            where = AffectWhere.Object;
            table = FlagTable.Apply;
            hint = "apply";
            return true;
        }

        if (word.Equals("immune", StringComparison.OrdinalIgnoreCase))
        {
            where = AffectWhere.Immune;
            table = FlagTable.Immunity;
            hint = "imm";
            return true;
        }

        if (word.Equals("resist", StringComparison.OrdinalIgnoreCase))
        {
            where = AffectWhere.Resist;
            table = FlagTable.Resistance;
            hint = "res";
            return true;
        }

        if (word.Equals("vuln", StringComparison.OrdinalIgnoreCase))
        {
            where = AffectWhere.Vulnerable;
            table = FlagTable.Vulnerability;
            hint = "vuln";
            return true;
        }

        if (word.Equals("weapon", StringComparison.OrdinalIgnoreCase))
        {
            where = AffectWhere.Weapon;
            table = FlagTable.WeaponFlag;
            hint = "weapon";
            return true;
        }

        return false;
    }

    /// <summary>Lists the apply locations, the source's <c>show_help "apply"</c>.</summary>
    /// <param name="context">Command context.</param>
    private static void ShowApplyHelp(in CommandContext context)
    {
        StringBuilder text = new();
        int column = 0;

        foreach (FlagEntry entry in FlagTables.EntriesOf(FlagTable.Apply))
        {
            if (entry.Name == FlagTables.None)
            {
                continue;
            }

            if (column > 0)
            {
                text.Append(' ');
            }

            text.Append(entry.Name);
            column++;
        }

        text.Append('\n').Append('\r');
        SendToCharacter.Write(context, text.ToString());
    }

    /// <summary>Lists the apply types, the source's <c>show_help "apptype"</c>.</summary>
    /// <param name="context">Command context.</param>
    private static void ShowApplyTypeHelp(in CommandContext context) =>
        SendToCharacter.WriteLine(context, "affects object immune resist vuln weapon");
}
