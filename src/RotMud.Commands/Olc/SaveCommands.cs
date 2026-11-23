// Ported from RoT 1.4 (ROT1_4Src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The three OLC save and listing rows that need no editor open: <c>asave</c>, <c>alist</c>,
/// and <c>resets</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>asave</c> reaches the file writer through <see cref="IAreaSaver"/> rather than touching
/// the disk, so a context with no area directory behind it answers that the files are not
/// available instead of writing nothing.
/// </para>
/// </remarks>
public static class SaveCommands
{
    /// <summary>Lists every loaded area, the <c>do_alist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Unused.</param>
    /// <remarks>
    /// The column widths are the source's own, including the truncations, so a long area name is
    /// cut at twenty-nine characters rather than wrapped. The trailing column is a port addition:
    /// it says whether the area came from the corpus file or from a stored document, which is the
    /// one thing a builder needs to know before saving over it.
    /// </remarks>
    public static void ListAreas(in CommandContext context, ReadOnlySpan<char> argument)
    {
        StringBuilder text = new();

        text.Append(string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "[{0,3}] [{1,-27}] ({2,-5}-{3,5}) [{4,-10}] {5,3} [{6,-10}] [{7,-8}]\n\r",
            "Num",
            "Area Name",
            "lvnum",
            "uvnum",
            "Filename",
            "Sec",
            "Builders",
            "Source"));

        foreach (Area area in context.World.Areas)
        {
            text.Append(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "[{0,3}] {1,-29} ({2,-5}-{3,5}) {4,-12} [{5}] [{6,-10}] [{7,-8}]\n\r",
                area.Vnum,
                Truncate(area.Name, 29),
                area.MinVnum,
                area.MaxVnum,
                Truncate(area.Header.FileName, 12),
                area.Header.Security,
                Truncate(area.Header.Builders, 10),
                area.FromDatabase ? "database" : "corpus"));
        }

        SendToCharacter.Write(context, text.ToString());
    }

    /// <summary>
    /// Writes an area, the whole world, or the startup listing, the <c>do_asave</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Area vnum, or one of the four words.</param>
    /// <remarks>
    /// The word forms are the source's own: <c>list</c>, <c>area</c>, <c>changed</c>, and
    /// <c>world</c>. A numeric argument saves that area. Each form writes the listing first, as
    /// <c>save_area_list</c> is called before the area itself, and the success line is printed
    /// only when the writer reported no failure.
    /// </remarks>
    public static void Save(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:");
            SendToCharacter.WriteLine(context, "  asave <vnum>   - saves a particular area");
            SendToCharacter.WriteLine(context, "  asave list     - saves the area.lst file");
            SendToCharacter.WriteLine(context, "  asave area     - saves the area being edited");
            SendToCharacter.WriteLine(context, "  asave changed  - saves all changed zones");
            SendToCharacter.WriteLine(context, "  asave world    - saves the world! (db dump)");
            SendToCharacter.WriteLine(context, "");
            return;
        }

        if (context.Areas is not IAreaSaver saver)
        {
            SendToCharacter.WriteLine(context, "Area files are not available here.");
            return;
        }

        if (TryNumber(word, out int vnum))
        {
            if (FindArea(context, vnum) is not Area numbered)
            {
                SendToCharacter.WriteLine(context, "That area does not exist.");
                return;
            }

            if (!OlcEditors.IsBuilder(context.Character, numbered))
            {
                SendToCharacter.WriteLine(context, "You are not a builder for this area.");
                return;
            }

            if (!Report(context, saver.SaveList(context.World.Areas), null))
            {
                return;
            }

            Report(context, saver.Save(numbered), "Area saved.");
            return;
        }

        if (word.Equals("world", StringComparison.OrdinalIgnoreCase))
        {
            if (!Report(context, saver.SaveList(context.World.Areas), null))
            {
                return;
            }

            foreach (Area area in context.World.Areas)
            {
                if (OlcEditors.IsBuilder(context.Character, area))
                {
                    Report(context, saver.Save(area), null);
                }
            }

            SendToCharacter.WriteLine(context, "You saved the world.");
            return;
        }

        if (word.Equals("changed", StringComparison.OrdinalIgnoreCase))
        {
            if (!Report(context, saver.SaveList(context.World.Areas), null))
            {
                return;
            }

            SendToCharacter.WriteLine(context, "Saved zones:");

            bool saved = false;

            foreach (Area area in context.World.Areas)
            {
                if (!OlcEditors.IsBuilder(context.Character, area) || !area.Changed)
                {
                    continue;
                }

                Report(context, saver.Save(area), null);
                SendToCharacter.WriteLine(
                    context,
                    string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "{0,24} - '{1}'",
                        area.Name,
                        area.Header.FileName));
                saved = true;
            }

            if (!saved)
            {
                SendToCharacter.WriteLine(context, "None.");
            }

            return;
        }

        if (word.Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            Report(context, saver.SaveList(context.World.Areas), null);
            return;
        }

        if (word.Equals("area", StringComparison.OrdinalIgnoreCase))
        {
            if (context.Editor is not OlcSession session || !session.IsEditing)
            {
                SendToCharacter.WriteLine(
                    context,
                    "You are not editing an area, therefore an area vnum is required.");
                return;
            }

            Area? edited = session.State switch
            {
                OlcState.Area => FindArea(context, session.TargetVnum),
                OlcState.Object or OlcState.Mobile => context.World.GetAreaForVnum(session.TargetVnum),
                _ => context.Character.InRoom?.Area,
            };

            if (edited is not Area target)
            {
                SendToCharacter.WriteLine(
                    context,
                    "You are not editing an area, therefore an area vnum is required.");
                return;
            }

            if (!OlcEditors.IsBuilder(context.Character, target))
            {
                SendToCharacter.WriteLine(context, "You are not a builder for this area.");
                return;
            }

            if (!Report(context, saver.SaveList(context.World.Areas), null))
            {
                return;
            }

            Report(context, saver.Save(target), "Area saved.");
            return;
        }

        Save(context, default);
    }

    /// <summary>Prints a writer failure when one came back, otherwise the success line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="failure">Message the writer returned, or null.</param>
    /// <param name="success">Line to print on success, or null for none.</param>
    private static bool Report(in CommandContext context, string? failure, string? success)
    {
        if (failure is not null)
        {
            SendToCharacter.WriteLine(context, failure);
            return false;
        }

        if (success is not null)
        {
            SendToCharacter.WriteLine(context, success);
        }

        return true;
    }

    /// <summary>Finds the loaded area whose number matches, the <c>get_area_data</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="vnum">Area number.</param>
    /// <returns>The area, or null when no area carries that number.</returns>
    private static Area? FindArea(in CommandContext context, int vnum)
    {
        foreach (Area area in context.World.Areas)
        {
            if (area.Vnum == vnum)
            {
                return area;
            }
        }

        return null;
    }

    /// <summary>
    /// Lists, adds, or removes a room's resets, the <c>do_resets</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Reset number, verb, and arguments.</param>
    public static void Resets(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (context.Character.InRoom is not Room room)
        {
            return;
        }

        if (room.Area is not Area area || !OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, "Resets: Invalid security for editing this area.");
            return;
        }

        ReadOnlySpan<char> number = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> command = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> first = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> second = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> third = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> fourth = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> fifth = ArgumentReader.Word(rest, out _);

        if (number.IsEmpty)
        {
            if (room.Prototype.Resets.Count > 0)
            {
                SendToCharacter.WriteLine(
                    context,
                    "Resets: M = mobile, R = room, O = object, P = pet, S = shopkeeper");
                DisplayResets(context, room);
            }
            else
            {
                SendToCharacter.WriteLine(context, "No resets in this room.");
            }

            return;
        }

        if (!TryNumber(number, out int slot))
        {
            WriteSyntax(context);
            return;
        }

        if (command.Equals("delete", StringComparison.OrdinalIgnoreCase))
        {
            Delete(context, room, slot);
            return;
        }

        if (command.Equals("random", StringComparison.Ordinal)
            && TryNumber(first, out int exits))
        {
            if (exits is < 1 or > 6)
            {
                SendToCharacter.WriteLine(context, "Invalid argument.");
                return;
            }

            Insert(room, slot, new ResetData('R', room.Vnum, exits, 0, 0));
            area.Changed = true;
            SendToCharacter.WriteLine(context, "Random exits reset added.");
            return;
        }

        if (command.Equals("mob", StringComparison.OrdinalIgnoreCase)
            && TryNumber(first, out int mobileVnum))
        {
            if (context.World.GetMobilePrototype(mobileVnum) is null)
            {
                SendToCharacter.WriteLine(context, "That mobile does not exist.");
                return;
            }

            int maximum = TryNumber(second, out int max) ? max : 1;
            int count = TryNumber(third, out int minimum) ? minimum : 1;

            Insert(room, slot, new ResetData('M', mobileVnum, maximum, room.Vnum, count));
            area.Changed = true;
            SendToCharacter.WriteLine(context, "Reset added.");
            return;
        }

        if (command.Equals("obj", StringComparison.OrdinalIgnoreCase)
            && TryNumber(first, out int objectVnum))
        {
            AddObject(context, room, area, slot, objectVnum, second, third, fourth, fifth);
            return;
        }

        WriteSyntax(context);
    }

    /// <summary>Prints the reset table, the <c>display_resets</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="room">Room whose resets are listed.</param>
    /// <remarks>
    /// A reset whose vnums no longer resolve is silently skipped, because every error branch in
    /// the source jumps past the line it had just built, so a broken reset simply never appears.
    /// That is a source bug and the port keeps it.
    /// </remarks>
    private static void DisplayResets(in CommandContext context, Room room)
    {
        StringBuilder text = new();

        text.Append(" No.  Loads    Description       Location         Vnum   Mx Mn Description\n\r");
        text.Append("==== ======== ============= =================== ======== ===== ===========\n\r");

        MobileData? previous = null;
        int number = 0;

        foreach (ResetData reset in room.Prototype.Resets)
        {
            number++;
            string prefix = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "[{0,2}] ",
                number);

            switch (reset.Command)
            {
                case 'M':
                    {
                        if (context.World.GetMobilePrototype(reset.Arg1) is not MobileData mobile
                            || context.World.GetRoom(reset.Arg3) is not Room destination)
                        {
                            continue;
                        }

                        previous = mobile;
                        text.Append(prefix).Append(string.Format(
                            System.Globalization.CultureInfo.InvariantCulture,
                            "M[{0,5}] {1,-13} in room             R[{2,5}] {3,2}-{4,2} {5,-15}\n\r",
                            reset.Arg1,
                            Truncate(mobile.ShortDescription, 13),
                            reset.Arg3,
                            reset.Arg2,
                            reset.Arg4,
                            Truncate(destination.Name, 15)));
                        break;
                    }

                case 'O':
                    {
                        if (context.World.GetObjectPrototype(reset.Arg1) is not ObjectData item
                            || context.World.GetRoom(reset.Arg3) is not Room destination)
                        {
                            continue;
                        }

                        text.Append(prefix).Append(string.Format(
                            System.Globalization.CultureInfo.InvariantCulture,
                            "O[{0,5}] {1,-13} in room             R[{2,5}]       {3,-15}\n\r",
                            reset.Arg1,
                            Truncate(item.ShortDescription, 13),
                            reset.Arg3,
                            Truncate(destination.Name, 15)));
                        break;
                    }

                case 'P':
                    {
                        if (context.World.GetObjectPrototype(reset.Arg1) is not ObjectData item
                            || context.World.GetObjectPrototype(reset.Arg3) is not ObjectData container)
                        {
                            continue;
                        }

                        text.Append(prefix).Append(string.Format(
                            System.Globalization.CultureInfo.InvariantCulture,
                            "O[{0,5}] {1,-13} inside              O[{2,5}] {3,2}-{4,2} {5,-15}\n\r",
                            reset.Arg1,
                            Truncate(item.ShortDescription, 13),
                            reset.Arg3,
                            reset.Arg2,
                            reset.Arg4,
                            Truncate(container.ShortDescription, 15)));
                        break;
                    }

                case 'G':
                case 'E':
                    {
                        if (context.World.GetObjectPrototype(reset.Arg1) is not ObjectData item)
                        {
                            continue;
                        }

                        if (previous is null)
                        {
                            text.Append(prefix).Append("Give/Equip Object - No Previous Mobile\n\r");
                            break;
                        }

                        if (context.World.GetShop(previous.Vnum) is not null)
                        {
                            text.Append(prefix).Append(string.Format(
                                System.Globalization.CultureInfo.InvariantCulture,
                                "O[{0,5}] {1,-13} in the inventory of S[{2,5}]       {3,-15}\n\r",
                                reset.Arg1,
                                Truncate(item.ShortDescription, 13),
                                previous.Vnum,
                                Truncate(previous.ShortDescription, 15)));
                            break;
                        }

                        string slotWord = reset.Command == 'G'
                            ? FlagTables.Format(FlagTable.WearLocation, 0)
                            : FlagTables.Format(FlagTable.WearLocation, (ulong)reset.Arg3);

                        text.Append(prefix).Append(string.Format(
                            System.Globalization.CultureInfo.InvariantCulture,
                            "O[{0,5}] {1,-13} {2,-19} M[{3,5}]       {4,-15}\n\r",
                            reset.Arg1,
                            Truncate(item.ShortDescription, 13),
                            Truncate(slotWord, 19),
                            previous.Vnum,
                            Truncate(previous.ShortDescription, 15)));
                        break;
                    }

                case 'D':
                    {
                        if (context.World.GetRoom(reset.Arg1) is not Room door)
                        {
                            continue;
                        }

                        text.Append(prefix).Append(string.Format(
                            System.Globalization.CultureInfo.InvariantCulture,
                            "R[{0,5}] {1} door of {2,-19} reset to {3}\n\r",
                            reset.Arg1,
                            Capitalise(Directions.Name(reset.Arg2)),
                            Truncate(door.Name, 19),
                            FlagTables.Format(FlagTable.DoorReset, (ulong)reset.Arg3)));
                        break;
                    }

                case 'R':
                    {
                        if (context.World.GetRoom(reset.Arg1) is not Room randomized)
                        {
                            continue;
                        }

                        text.Append(prefix).Append("R[").Append(reset.Arg1.ToString(
                            System.Globalization.CultureInfo.InvariantCulture).PadLeft(5))
                            .Append("] Exits are randomized in ").Append(randomized.Name)
                            .Append('\n').Append('\r');
                        break;
                    }

                default:
                    text.Append(prefix).Append("Bad reset command: ").Append(reset.Command)
                        .Append(".\n\r");
                    break;
            }
        }

        SendToCharacter.Write(context, text.ToString());
    }

    /// <summary>Deletes one reset by number, the <c>delete</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="room">Room being edited.</param>
    /// <param name="slot">One-based reset number.</param>
    private static void Delete(in CommandContext context, Room room, int slot)
    {
        List<ResetData> resets = room.Prototype.Resets;

        if (resets.Count == 0)
        {
            SendToCharacter.WriteLine(context, "No resets in this area.");
            return;
        }

        int index = slot - 1;

        if (index < 0)
        {
            index = 0;
        }

        if (index >= resets.Count)
        {
            SendToCharacter.WriteLine(context, "Reset not found.");
            return;
        }

        resets.RemoveAt(index);

        if (room.Area is Area area)
        {
            area.Changed = true;
        }

        SendToCharacter.WriteLine(context, "Reset deleted.");
    }

    /// <summary>Adds an object reset, the three <c>obj</c> branches.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="room">Room being edited.</param>
    /// <param name="area">Its area.</param>
    /// <param name="slot">One-based insertion slot.</param>
    /// <param name="objectVnum">Object to load.</param>
    /// <param name="target">Where it goes: a wear slot, <c>room</c>, or <c>inside</c>.</param>
    /// <param name="first">First argument after the target.</param>
    /// <param name="second">Second argument after the target.</param>
    /// <param name="third">Third argument after the target.</param>
    private static void AddObject(
        in CommandContext context,
        Room room,
        Area area,
        int slot,
        int objectVnum,
        ReadOnlySpan<char> target,
        ReadOnlySpan<char> first,
        ReadOnlySpan<char> second,
        ReadOnlySpan<char> third)
    {
        if (target.StartsWith("inside", StringComparison.OrdinalIgnoreCase))
        {
            int containerVnum = TryNumber(first, out int inside) ? inside : 1;

            if (context.World.GetObjectPrototype(containerVnum) is not ObjectData container)
            {
                SendToCharacter.WriteLine(context, "That vnum does not exist.");
                return;
            }

            if (container.ItemType != ItemTypes.Container
                && container.ItemType != ItemTypes.CorpseNpc)
            {
                SendToCharacter.WriteLine(context, "The second object is not a container.");
                return;
            }

            int limit = TryNumber(second, out int max) ? max : 1;
            int count = TryNumber(third, out int minimum) ? minimum : 1;

            Insert(room, slot, new ResetData('P', objectVnum, limit, containerVnum, count));
            area.Changed = true;
            SendToCharacter.WriteLine(context, "Reset added.");
            return;
        }

        if (target.Equals("room", StringComparison.OrdinalIgnoreCase))
        {
            if (context.World.GetObjectPrototype(objectVnum) is null)
            {
                SendToCharacter.WriteLine(context, "That vnum does not exist.");
                return;
            }

            Insert(room, slot, new ResetData('O', objectVnum, 0, room.Vnum, 0));
            area.Changed = true;
            SendToCharacter.WriteLine(context, "Reset added.");
            return;
        }

        if (!FlagTables.TryGetBit(FlagTable.WearLocationFlag, target, out ulong wear))
        {
            SendToCharacter.WriteLine(context, "Resets: '? wear-loc'");
            return;
        }

        if (context.World.GetObjectPrototype(objectVnum) is null)
        {
            SendToCharacter.WriteLine(context, "That vnum does not exist.");
            return;
        }

        // WEAR_NONE is -1 in merc.h, and the table's "none" row carries that mask, so it is the
        // bit pattern that chooses "give" over "equip" rather than the slot number.
        char kind = (long)wear == -1 ? 'G' : 'E';

        Insert(room, slot, new ResetData(kind, objectVnum, 0, (int)(long)wear, 0));
        area.Changed = true;
        SendToCharacter.WriteLine(context, "Reset added.");
    }

    /// <summary>Inserts a reset at a one-based slot, the <c>add_reset</c> port.</summary>
    /// <param name="room">Room whose list is edited.</param>
    /// <param name="slot">One-based insertion slot; anything out of range appends.</param>
    /// <param name="reset">Reset to insert.</param>
    private static void Insert(Room room, int slot, ResetData reset)
    {
        List<ResetData> resets = room.Prototype.Resets;
        int index = slot - 1;

        if (index < 0)
        {
            index = 0;
        }

        if (index >= resets.Count)
        {
            resets.Add(reset);
            return;
        }

        resets.Insert(index, reset);
    }

    /// <summary>Writes the <c>resets</c> syntax block.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax: RESET <number> OBJ <vnum> <wear_loc>");
        SendToCharacter.WriteLine(context, "        RESET <number> OBJ <vnum> inside <vnum> [limit] [count]");
        SendToCharacter.WriteLine(context, "        RESET <number> OBJ <vnum> room");
        SendToCharacter.WriteLine(context, "        RESET <number> MOB <vnum> [max #x area] [max #x room]");
        SendToCharacter.WriteLine(context, "        RESET <number> DELETE");
        SendToCharacter.WriteLine(context, "        RESET <number> RANDOM [#x exits]");
    }

    /// <summary>Cuts text to a column, the source's <c>%-13.13s</c> style specifier.</summary>
    /// <param name="text">Text to cut.</param>
    /// <param name="limit">Maximum characters.</param>
    /// <returns>The cut text.</returns>
    private static string Truncate(string text, int limit) =>
        text.Length <= limit ? text : text[..limit];

    /// <summary>Upper-cases the first character of a string, the <c>capitalize</c> port.</summary>
    /// <param name="word">Text to capitalise.</param>
    /// <returns>The text with its first character upper-cased.</returns>
    private static string Capitalise(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));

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
