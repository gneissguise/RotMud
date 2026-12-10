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

        AppendValues(text, context.World, item);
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

    /// <summary>Appends the worded value block, the <c>show_obj_values</c> call every dump ends in.</summary>
    /// <param name="text">Builder holding the dump.</param>
    /// <param name="world">World, for the container key's description.</param>
    /// <param name="item">Object being shown.</param>
    private static void AppendValues(StringBuilder text, MudWorld world, ObjectData item) =>
        ObjectValues.Append(text, world, item);
}
