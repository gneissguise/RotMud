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

        ReadOnlySpan<char> text = argument.Trim();

        // A bare row asks for the type's help entry, which is set_value's empty-argument
        // branch: it reaches set_obj_values with a slot of -1, and every inner switch sends
        // that to do_help. A type with no vocabulary answers nothing at all.
        if (text.IsEmpty)
        {
            if (ObjectValues.TryHelpTopic(item.ItemType, out string topic))
            {
                HelpCommand.Execute(context, topic);
            }

            return false;
        }

        return ObjectValues.TrySet(context, item, slot, text);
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

    /// <summary>Writes the <c>ed</c> syntax block.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteEditSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:  ed add [keyword]");
        SendToCharacter.WriteLine(context, "         ed delete [keyword]");
        SendToCharacter.WriteLine(context, "         ed edit [keyword]");
        SendToCharacter.WriteLine(context, "         ed format [keyword]");
    }
}
