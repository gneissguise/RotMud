// Ported from RoT 1.4 (ROT1_4Src/src/olc_act.c and ROT1_4Src/src/olc.c).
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
/// One piece of the source is deliberately not ported: <c>set_obj_values</c>, the three hundred
/// line table that gives each item type its own value words (<c>total</c>, <c>left</c>,
/// <c>liquid</c>, and so on) and its per-type help text. The five <c>v0</c> to <c>v4</c> rows take
/// a plain number instead, and a bare row prints the five stored slots. A builder therefore edits
/// the same slots the area file carries, in the same order, without the type-specific vocabulary.
/// </para>
/// </remarks>
public static class ObjectEditor
{
    /// <summary>Width of a vnum column in the record dump, the source's <c>%5d</c>.</summary>
    private const int VnumColumn = 5;

    /// <summary>Width of the affect number column, the source's <c>%4d</c>.</summary>
    private const int AffectColumn = 4;

    /// <summary>Width of the affect modifier column, the source's <c>%-8d</c>.</summary>
    private const int ModifierColumn = 8;

    /// <summary>Prints the object record, the <c>oedit_show</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool Show(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        WriteRecord(context, item);
        return false;
    }

    /// <summary>Prints an object record, the body both <c>oedit show</c> and <c>redit oshow</c> use.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Prototype to dump.</param>
    public static void WriteRecord(in CommandContext context, ObjectData item)
    {
        ArgumentNullException.ThrowIfNull(item);

        Area? area = context.World.GetAreaForVnum(item.Vnum);
        StringBuilder text = new();

        text.Append("Name:        [").Append(item.Name).Append("]\n\r");
        text.Append("Area:        [").Append(Pad(area?.Vnum ?? -1, VnumColumn)).Append("] ")
            .Append(area?.Name ?? "No Area").Append('\n').Append('\r');
        text.Append("Vnum:        [").Append(Pad(item.Vnum, VnumColumn)).Append("]\n\r");
        text.Append("Type:        [")
            .Append(FlagTables.Format(FlagTable.ItemType, (ulong)item.ItemType)).Append("]\n\r");
        text.Append("Level:       [").Append(Pad(item.Level, VnumColumn)).Append("]\n\r");
        text.Append("Wear flags:  [")
            .Append(FlagTables.Format(FlagTable.ObjectWear, (ulong)item.WearFlags)).Append("]\n\r");
        text.Append("Extra flags: [")
            .Append(FlagTables.Format(FlagTable.ObjectExtra, (ulong)item.ExtraFlags)).Append("]\n\r");
        text.Append("Material:    [").Append(item.Material).Append("]\n\r");
        text.Append("Condition:   [").Append(Pad(item.Condition, VnumColumn)).Append("]\n\r");
        text.Append("Weight:      [").Append(Pad(item.Weight, VnumColumn)).Append("]\n\r");
        text.Append("Cost:        [").Append(Pad(item.Cost, VnumColumn)).Append("]\n\r");

        if (item.ExtraDescriptions.Count > 0)
        {
            text.Append("Ex desc kwd: ");

            foreach (ExtraDescription entry in item.ExtraDescriptions)
            {
                text.Append('[').Append(entry.Keywords).Append(']');
            }

            text.Append('\n').Append('\r');
        }

        text.Append("Short desc:  ").Append(item.ShortDescription).Append('\n').Append('\r');
        text.Append("Long desc:\n\r     ").Append(item.Description).Append('\n').Append('\r');

        if (item.Affects.Count > 0)
        {
            text.Append("Number Modifier Affects\n\r");
            text.Append("------ -------- -------\n\r");
        }

        for (int index = 0; index < item.Affects.Count; index++)
        {
            AffectData affect = item.Affects[index];

            text.Append('[').Append(Pad(index, AffectColumn)).Append("] ")
                .Append(PadRight(affect.Modifier.ToString(System.Globalization.CultureInfo.InvariantCulture), ModifierColumn))
                .Append(' ')
                .Append(FlagTables.Format(FlagTable.Apply, (ulong)affect.Location))
                .Append('\n').Append('\r');
        }

        AppendValues(text, item);
        SendToCharacter.Write(context, text.ToString());
    }

    /// <summary>
    /// Dumps an object by vnum without opening its editor, the <c>redit_oshow</c> port.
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
            SendToCharacter.WriteLine(context, "Syntax:  oshow <vnum>");
            return false;
        }

        if (!TryNumber(argument, out int vnum))
        {
            SendToCharacter.WriteLine(context, "REdit: Enter a number.");
            return false;
        }

        if (context.World.GetObjectPrototype(vnum) is not ObjectData item)
        {
            SendToCharacter.WriteLine(context, "REdit:  That object does not exist.");
            return false;
        }

        WriteRecord(context, item);
        return false;
    }

    /// <summary>Creates an object prototype, the <c>oedit_create</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Create(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        CreateObject(context, session, argument) is not null;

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

    /// <summary>Sets the keyword list, the <c>oedit_name</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New keywords.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Name(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  name [string]");
            return false;
        }

        item.Name = word.ToString();
        SendToCharacter.WriteLine(context, "Name set.");
        return true;
    }

    /// <summary>Sets the short description, the <c>oedit_short</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New short description.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// The source lower-cases the first character, so a builder can type `Sword` and read back
    /// `sword`, which is how the rest of the game writes a short description.
    /// </remarks>
    public static bool Short(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  short [string]");
            return false;
        }

        item.ShortDescription = Lower(word.ToString());
        SendToCharacter.WriteLine(context, "Short description set.");
        return true;
    }

    /// <summary>Sets the room line, the <c>oedit_long</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New room line.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Long(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  long [string]");
            return false;
        }

        item.Description = Capitalise(word.ToString());
        SendToCharacter.WriteLine(context, "Long description set.");
        return true;
    }

    /// <summary>Sets one value slot, the <c>oedit_value0</c> family.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New value, or empty to print the slots.</param>
    /// <param name="slot">Slot index, zero through four.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Value(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        int slot)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (argument.Trim().IsEmpty)
        {
            WriteValues(context, item);
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, $"Syntax:  v{slot} [#xvalue]");
            return false;
        }

        item.Value[slot] = value;
        SendToCharacter.WriteLine(context, $"Value {slot} set.");
        return true;
    }

    /// <summary>Sets the weight, the <c>oedit_weight</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New weight.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Weight(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  weight [number]");
            return false;
        }

        item.Weight = value;
        SendToCharacter.WriteLine(context, "Weight set.");
        return true;
    }

    /// <summary>Sets the cost, the <c>oedit_cost</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New cost.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Cost(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  cost [number]");
            return false;
        }

        item.Cost = value;
        SendToCharacter.WriteLine(context, "Cost set.");
        return true;
    }

    /// <summary>Edits the extra descriptions, the <c>oedit_ed</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Verb and keyword.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Edit(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> keyword = ArgumentReader.Word(rest, out _);

        if (command.IsEmpty)
        {
            WriteEditSyntax(context);
            return false;
        }

        if (command.Equals("add", StringComparison.OrdinalIgnoreCase))
        {
            if (keyword.IsEmpty)
            {
                SendToCharacter.WriteLine(context, "Syntax:  ed add [keyword]");
                return false;
            }

            ExtraDescription entry = new() { Keywords = keyword.ToString(), Description = "" };
            item.ExtraDescriptions.Insert(0, entry);
            StringEditorCommands.Append(session, context, "", text => entry.Description = text);
            return true;
        }

        if (command.Equals("edit", StringComparison.OrdinalIgnoreCase))
        {
            if (keyword.IsEmpty)
            {
                SendToCharacter.WriteLine(context, "Syntax:  ed edit [keyword]");
                return false;
            }

            if (FindExtra(item, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "OEdit:  Extra description keyword not found.");
                return false;
            }

            StringEditorCommands.Append(session, context, entry.Description, text => entry.Description = text);
            return true;
        }

        if (command.Equals("delete", StringComparison.OrdinalIgnoreCase))
        {
            if (keyword.IsEmpty)
            {
                SendToCharacter.WriteLine(context, "Syntax:  ed delete [keyword]");
                return false;
            }

            if (FindExtra(item, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "OEdit:  Extra description keyword not found.");
                return false;
            }

            item.ExtraDescriptions.Remove(entry);
            SendToCharacter.WriteLine(context, "Extra description deleted.");
            return true;
        }

        if (command.Equals("format", StringComparison.OrdinalIgnoreCase))
        {
            if (keyword.IsEmpty)
            {
                SendToCharacter.WriteLine(context, "Syntax:  ed format [keyword]");
                return false;
            }

            if (FindExtra(item, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "OEdit:  Extra description keyword not found.");
                return false;
            }

            entry.Description = OlcText.Format(entry.Description);
            SendToCharacter.WriteLine(context, "Extra description formatted.");
            return true;
        }

        WriteEditSyntax(context);
        return false;
    }

    /// <summary>Toggles <c>ITEM_*</c> bits, the <c>oedit_extra</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool ExtraFlags(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (!argument.Trim().IsEmpty
            && FlagTables.TryParse(FlagTable.ObjectExtra, argument, out ulong bits)
            && bits != 0)
        {
            item.ExtraFlags = (ExtraFlags)((ulong)item.ExtraFlags ^ bits);
            SendToCharacter.WriteLine(context, "Extra flag toggled.");
            return true;
        }

        SendToCharacter.WriteLine(context, "Syntax:  extra [flag]");
        SendToCharacter.WriteLine(context, "Type '? extra' for a list of flags.");
        return false;
    }

    /// <summary>Toggles <c>ITEM_WEAR_*</c> bits, the <c>oedit_wear</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool WearFlags(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (!argument.Trim().IsEmpty
            && FlagTables.TryParse(FlagTable.ObjectWear, argument, out ulong bits)
            && bits != 0)
        {
            item.WearFlags = (WearFlags)((ulong)item.WearFlags ^ bits);
            SendToCharacter.WriteLine(context, "Wear flag toggled.");
            return true;
        }

        SendToCharacter.WriteLine(context, "Syntax:  wear [flag]");
        SendToCharacter.WriteLine(context, "Type '? wear' for a list of flags.");
        return false;
    }

    /// <summary>Sets the item type and clears the value slots, the <c>oedit_type</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Item type word.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Type(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (!argument.Trim().IsEmpty
            && FlagTables.TryGetBit(FlagTable.ItemType, argument.Trim(), out ulong type))
        {
            item.ItemType = (int)type;
            item.Value.AsSpan().Clear();
            SendToCharacter.WriteLine(context, "Type set.");
            return true;
        }

        SendToCharacter.WriteLine(context, "Syntax:  type [flag]");
        SendToCharacter.WriteLine(context, "Type '? type' for a list of flags.");
        return false;
    }

    /// <summary>Sets the material, the <c>oedit_material</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New material.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Material(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  material [string]");
            return false;
        }

        item.Material = word.ToString();
        SendToCharacter.WriteLine(context, "Material set.");
        return true;
    }

    /// <summary>Sets the level, the <c>oedit_level</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New level.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Level(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  level [number]");
            return false;
        }

        item.Level = value;
        SendToCharacter.WriteLine(context, "Level set.");
        return true;
    }

    /// <summary>Sets the condition, the <c>oedit_condition</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New condition, 0 to 100.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Condition(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not ObjectData item)
        {
            return false;
        }

        if (TryNumber(argument, out int value) && value is >= 0 and <= 100)
        {
            item.Condition = value;
            SendToCharacter.WriteLine(context, "Condition set.");
            return true;
        }

        SendToCharacter.WriteLine(context, "Syntax:  condition [#xcondition]");
        return false;
    }

    /// <summary>Creates an empty prototype, the <c>oedit_create</c> body.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>The new prototype, or null when the vnum was refused.</returns>
    private static ObjectData? CreateObject(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument)
    {
        if (!TryNumber(argument, out int vnum) || vnum == 0)
        {
            SendToCharacter.WriteLine(context, "Syntax:  oedit create [vnum]");
            return null;
        }

        if (context.World.GetAreaForVnum(vnum) is not Area area)
        {
            SendToCharacter.WriteLine(context, "OEdit:  That vnum is not assigned an area.");
            return null;
        }

        if (!OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, "OEdit:  Vnum in an area you cannot build in.");
            return null;
        }

        if (context.World.GetObjectPrototype(vnum) is not null)
        {
            SendToCharacter.WriteLine(context, "OEdit:  Object vnum already exists.");
            return null;
        }

        ObjectData prototype = new()
        {
            Vnum = vnum,
            Name = "new object",
            ShortDescription = "a new object",
            Description = "A new object lies here.\n\r",
            Material = "none",
            Condition = 100,
        };

        if (context.World.AddObject(area, prototype) is not ObjectData created)
        {
            SendToCharacter.WriteLine(context, "OEdit:  Object vnum already exists.");
            return null;
        }

        session.Open(OlcState.Object, created.Vnum);
        SendToCharacter.WriteLine(context, "Object Created.");
        return created;
    }

    /// <summary>Finds an extra description by keyword, the source's <c>is_name</c> loop.</summary>
    /// <param name="item">Object to search.</param>
    /// <param name="keyword">Keyword list typed by the builder.</param>
    /// <returns>The first matching entry, or null.</returns>
    private static ExtraDescription? FindExtra(ObjectData item, ReadOnlySpan<char> keyword)
    {
        foreach (ExtraDescription entry in item.ExtraDescriptions)
        {
            if (KeywordResolver.IsName(keyword, entry.Keywords))
            {
                return entry;
            }
        }

        return null;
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

    /// <summary>Appends the five value slots, the <c>show_obj_values</c> stand-in.</summary>
    /// <param name="text">Builder holding the dump.</param>
    /// <param name="item">Object being shown.</param>
    private static void AppendValues(StringBuilder text, ObjectData item)
    {
        text.Append("Values:      [");

        for (int slot = 0; slot < item.Value.Length; slot++)
        {
            if (slot > 0)
            {
                text.Append(' ');
            }

            text.Append(item.Value[slot]);
        }

        text.Append("]\n\r");
    }

    /// <summary>Writes the five value slots, a bare <c>v0</c> to <c>v4</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object being edited.</param>
    private static void WriteValues(in CommandContext context, ObjectData item)
    {
        StringBuilder text = new();
        AppendValues(text, item);
        SendToCharacter.Write(context, text.ToString());
    }

    /// <summary>Writes the <c>ed</c> syntax block.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteEditSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:  ed add [keyword]");
        SendToCharacter.WriteLine(context, "         ed delete [keyword]");
        SendToCharacter.WriteLine(context, "         ed edit [keyword]");
        SendToCharacter.WriteLine(context, "         ed format [keyword]");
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

    /// <summary>The prototype the session is editing, the <c>EDIT_OBJ</c> macro.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <returns>The prototype, or null when the target is gone.</returns>
    private static ObjectData? Editing(in CommandContext context, OlcSession session) =>
        session.State == OlcState.Object
            ? context.World.GetObjectPrototype(session.TargetVnum)
            : null;

    /// <summary>Upper-cases the first character of a string, the <c>capitalize</c> port.</summary>
    /// <param name="word">Text to capitalise.</param>
    /// <returns>The text with its first character upper-cased.</returns>
    private static string Capitalise(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Lower-cases the first character of a string, the <c>LOWER</c> macro.</summary>
    /// <param name="word">Text to lower.</param>
    /// <returns>The text with its first character lower-cased.</returns>
    private static string Lower(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToLowerInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Right-aligns a number to a column, the source's <c>%5d</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string Pad(int value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Left-aligns text to a column, the source's <c>%-8d</c>.</summary>
    /// <param name="text">Text to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded text.</returns>
    private static string PadRight(string text, int width) =>
        text.Length >= width ? text : text + new string(' ', width - text.Length);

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
