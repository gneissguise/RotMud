// Ported from RoT 1.4 (rot14-src/src/olc_act.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The room editor's commands, the <c>redit_table</c> rows of <c>olc_act.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The room being edited is always the one the builder stands in, because <c>EDIT_ROOM</c>
/// reads <c>ch-&gt;in_room</c> and ignores <c>pEdit</c>. That is why <c>goto</c> from inside
/// the editor changes the room being edited, and why every handler here starts from
/// <see cref="CommandContext.Character"/>'s room rather than from the session's target vnum.
/// </para>
/// <para>
/// <c>oreset</c> has the source's three branches: into the room an <c>O</c> record, into a
/// container a <c>P</c> record, and into a mobile's inventory or body a <c>G</c> or <c>E</c>
/// record with the shopkeeper stock ladder behind it. All three end with the room's
/// <c>$n has created $p!</c> line, which the two shorter branches used to omit.
/// </para>
/// </remarks>
public static class RoomEditor
{
    /// <summary>Width of a vnum column in the listings, the source's <c>[%5d]</c>.</summary>
    private const int VnumColumn = 5;

    /// <summary>Width of a name cell in the listings, the source's <c>%-17.16s</c>.</summary>
    private const int NameColumn = 17;

    /// <summary>Characters kept in a listing's name cell.</summary>
    private const int NameLimit = 16;

    /// <summary>Columns per row in the listings.</summary>
    private const int ListingColumns = 3;

    /// <summary>Default reset ceiling for <c>mreset</c>, the source's <c>MAX_MOB</c>.</summary>
    private const int MaxMob = 1;

    /// <summary>Sets the room title, the <c>redit_name</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New title.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Name(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  name [name]");
            return false;
        }

        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        room.Name = argument.ToString();
        SendToCharacter.WriteLine(context, "Name set.");
        return true;
    }

    /// <summary>Captures the long description, the <c>redit_desc</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Must be empty.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Description(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        if (!argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  desc");
            return false;
        }

        StringEditorCommands.Append(session, context, room.Description, text => room.Description = text);
        return true;
    }

    /// <summary>Rewraps the description, the <c>redit_format</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Format(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        room.Description = OlcText.Format(room.Description);
        SendToCharacter.WriteLine(context, "String formatted.");
        return true;
    }

    /// <summary>Edits the extra descriptions, the <c>redit_ed</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Verb and keyword.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// <c>ed add</c> puts the new description at the head of the list, which is where the
    /// source's linked insert puts it, so the newest keyword prints first in <c>show</c>.
    /// </remarks>
    public static bool Edit(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> keyword = ArgumentReader.Word(rest, out _);

        if (command.IsEmpty || keyword.IsEmpty)
        {
            WriteEditSyntax(context);
            return false;
        }

        if (command.Equals("add", StringComparison.OrdinalIgnoreCase))
        {
            ExtraDescription entry = new() { Keywords = keyword.ToString(), Description = "" };
            room.ExtraDescriptions.Insert(0, entry);
            StringEditorCommands.Append(session, context, "", text => entry.Description = text);
            return true;
        }

        if (command.Equals("edit", StringComparison.OrdinalIgnoreCase))
        {
            if (FindExtra(room, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "REdit:  Extra description keyword not found.");
                return false;
            }

            StringEditorCommands.Append(session, context, entry.Description, text => entry.Description = text);
            return true;
        }

        if (command.Equals("delete", StringComparison.OrdinalIgnoreCase))
        {
            if (FindExtra(room, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "REdit:  Extra description keyword not found.");
                return false;
            }

            room.ExtraDescriptions.Remove(entry);
            SendToCharacter.WriteLine(context, "Extra description deleted.");
            return true;
        }

        if (command.Equals("format", StringComparison.OrdinalIgnoreCase))
        {
            if (FindExtra(room, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "REdit:  Extra description keyword not found.");
                return false;
            }

            entry.Description = OlcText.Format(entry.Description);
            SendToCharacter.WriteLine(context, "Extra description formatted.");
            return true;
        }

        WriteEditSyntax(context);
        return false;
    }

    /// <summary>Prints the room record, the <c>redit_show</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool Show(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (context.Character.InRoom is not Room live)
        {
            return false;
        }

        RoomData room = live.Prototype;
        StringBuilder text = new();

        text.Append("Description:\n\r").Append(room.Description);
        text.Append("Name:       [").Append(room.Name).Append("]\n\r");
        text.Append("Area:       [").Append(Pad(live.Area?.Vnum ?? 0, VnumColumn))
            .Append("] ").Append(live.Area?.Name ?? "").Append('\n').Append('\r');
        text.Append("Vnum:       [").Append(Pad(room.Vnum, VnumColumn)).Append("]\n\r");
        text.Append("Sector:     [").Append(FlagTables.Format(FlagTable.Sector, (ulong)room.SectorType))
            .Append("]\n\r");
        text.Append("Room flags: [").Append(FlagTables.Format(FlagTable.Room, (ulong)room.Flags))
            .Append("]\n\r");
        text.Append("Health recovery:[").Append(room.HealRate).Append("]\n\r");
        text.Append("Mana recovery  :[").Append(room.ManaRate).Append("]\n\r");
        text.Append("Clan : [").Append(room.Clan).Append("] ")
            .Append(room.Clan > 0 ? ClanTable.NameOf(room.Clan).ToString() : "none")
            .Append('\n').Append('\r');
        text.Append("Owner     : [").Append(room.Owner).Append("]\n\r");

        if (room.ExtraDescriptions.Count > 0)
        {
            text.Append("Desc Kwds:  [");

            for (int index = 0; index < room.ExtraDescriptions.Count; index++)
            {
                text.Append(room.ExtraDescriptions[index].Keywords);

                if (index < room.ExtraDescriptions.Count - 1)
                {
                    text.Append(' ');
                }
            }

            text.Append("]\n\r");
        }

        AppendOccupants(text, live);
        AppendContents(text, live);
        AppendExits(text, live);

        SendToCharacter.Write(context, text.ToString());
        return false;
    }

    /// <summary>Sets the healing rate, the <c>redit_heal</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New rate.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Heal(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        if (!TryNumber(argument, out int rate))
        {
            SendToCharacter.WriteLine(context, "Syntax : heal <#xnumber>");
            return false;
        }

        room.HealRate = rate;
        SendToCharacter.WriteLine(context, "Heal rate set.");
        return true;
    }

    /// <summary>Sets the mana rate, the <c>redit_mana</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New rate.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Mana(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        if (!TryNumber(argument, out int rate))
        {
            SendToCharacter.WriteLine(context, "Syntax : mana <#xnumber>");
            return false;
        }

        room.ManaRate = rate;
        SendToCharacter.WriteLine(context, "Mana rate set.");
        return true;
    }

    /// <summary>Sets the clan, the <c>redit_clan</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Clan name.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// <c>clan_lookup</c> answers zero for a name it does not know, so a typo clears the
    /// clan rather than refusing, which is the source's own behaviour.
    /// </remarks>
    public static bool Clan(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        room.Clan = ClanTable.Lookup(argument.Trim());
        SendToCharacter.WriteLine(context, "Clan set.");
        return true;
    }

    /// <summary>Sets the owner, the <c>redit_owner</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Owner name.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Owner(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        room.Owner = OlcText.Proper(OlcText.Unpad(argument.ToString()));
        SendToCharacter.WriteLine(context, "Owner set.");
        return true;
    }

    /// <summary>Creates a room, the <c>redit_create</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Create(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        CreateRoom(context, argument) is not null;

    /// <summary>Creates an empty room, the <c>redit_create</c> body.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>The new room, or null when the vnum was refused.</returns>
    /// <remarks>
    /// This mirrors <c>redit_create</c>, which only builds the record. Moving the builder into
    /// the new room belongs to <c>do_redit</c>'s own <c>create</c> branch, so the caller does it.
    /// </remarks>
    private static Room? CreateRoom(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (!TryNumber(argument, out int vnum) || vnum <= 0)
        {
            SendToCharacter.WriteLine(context, "Syntax:  create [vnum > 0]");
            return null;
        }

        if (context.World.GetAreaForVnum(vnum) is not Area area)
        {
            SendToCharacter.WriteLine(context, "REdit:  That vnum is not assigned an area.");
            return null;
        }

        if (!OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, "REdit:  Vnum in an area you cannot build in.");
            return null;
        }

        if (context.World.GetRoom(vnum) is not null)
        {
            SendToCharacter.WriteLine(context, "Redit:  Room vnum already exists.");
            return null;
        }

        RoomData prototype = new()
        {
            Vnum = vnum,
            Name = "New Room",
            Description = "",
        };

        if (context.World.AddRoom(area, prototype) is not Room created)
        {
            SendToCharacter.WriteLine(context, "Redit:  Room vnum already exists.");
            return null;
        }

        SendToCharacter.WriteLine(context, "Room created.");
        return created;
    }

    /// <summary>Adds a mobile reset, the <c>redit_mreset</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Vnum, then an optional maximum and start count.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool ResetMobile(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (context.Character.InRoom is not Room live)
        {
            return false;
        }

        RoomData room = live.Prototype;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> second = ArgumentReader.Word(rest, out ReadOnlySpan<char> third);

        if (!TryNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax:  mreset <vnum> <max #x> <mix #x>");
            return false;
        }

        if (context.World.GetMobilePrototype(vnum) is not MobileData mobile)
        {
            SendToCharacter.WriteLine(context, "REdit: No mobile has that vnum.");
            return false;
        }

        if (context.World.GetAreaForVnum(vnum) != live.Area)
        {
            SendToCharacter.WriteLine(context, "REdit: No such mobile in this area.");
            return false;
        }

        int maximum = TryNumber(second, out int max) ? max : MaxMob;
        int count = TryNumber(third, out int start) ? start : 1;

        room.Resets.Add(new ResetData('M', vnum, maximum, room.Vnum, count));

        // The source loads a live copy straight away so the builder can look at it.
        Character loaded = Character.FromPrototype(mobile, context.World.NewCharacterId(), context.Generator);
        context.World.AddCharacter(loaded);
        live.AddCharacter(loaded);

        SendToCharacter.WriteLine(
            context,
            $"{Capitalise(mobile.ShortDescription)} ({vnum}) has been loaded and added to resets.");
        SendToCharacter.WriteLine(
            context,
            $"There will be a maximum of {maximum} loaded to this room.");

        Act.Write(context, "$n has created $N!", ActTarget.ToRoom, loaded);
        return true;
    }

    /// <summary>Adds an object reset, the <c>redit_oreset</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Object vnum, then an optional container or mobile keyword, then a
    /// wear location for the mobile branch.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool ResetObject(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (context.Character.InRoom is not Room live)
        {
            return false;
        }

        RoomData room = live.Prototype;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> container = ArgumentReader.Word(rest, out ReadOnlySpan<char> third);

        if (!TryNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax:  oreset <vnum> <args>");
            SendToCharacter.WriteLine(context, "        -no_args               = into room");
            SendToCharacter.WriteLine(context, "        -<obj_name>            = into obj");
            SendToCharacter.WriteLine(context, "        -<mob_name> <wear_loc> = into mob");
            return false;
        }

        if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(context, "REdit: No object has that vnum.");
            return false;
        }

        if (context.World.GetAreaForVnum(vnum) != live.Area)
        {
            SendToCharacter.WriteLine(context, "REdit: No such object in this area.");
            return false;
        }

        if (container.IsEmpty)
        {
            room.Resets.Add(new ResetData('O', vnum, 0, room.Vnum, 0));
            GameObject placed = GameObject.FromPrototype(prototype);
            live.AddObject(placed);

            SendToCharacter.WriteLine(
                context,
                $"{Capitalise(prototype.ShortDescription)} ({vnum}) has been loaded and added to resets.");

            Act.Write(context, "$n has created $p!", ActTarget.ToRoom, obj: placed);
            return true;
        }

        if (third.IsEmpty && ObjectSearch.FindHere(context.Character, container) is GameObject target)
        {
            room.Resets.Add(new ResetData('P', vnum, 0, target.Prototype.Vnum, 1));

            GameObject nested = GameObject.FromPrototype(prototype);
            nested.Cost = 0;
            target.AddContent(nested);
            SendToCharacter.WriteLine(
                context,
                $"{Capitalise(prototype.ShortDescription)} ({vnum}) has been loaded into "
                + $"{target.ShortDescription} ({target.Prototype.Vnum}) and added to resets.");

            Act.Write(context, "$n has created $p!", ActTarget.ToRoom, obj: nested);
            return true;
        }

        // A player has no prototype, and the source dereferences pIndexData without testing it,
        // so a player named here answers the line the source prints for a mobile that is absent
        // rather than crashing.
        if (RoomSearch.FindCharacter(context, live, container) is not Character { Prototype: MobileData source } mobile)
        {
            SendToCharacter.WriteLine(context, "REdit:  That mobile isn't here.");
            return false;
        }

        // flag_value on a stat table is an exact, settable lookup, so the word is one whole name.
        ReadOnlySpan<char> slotWord = ArgumentReader.Word(third, out _);

        if (!FlagTables.TryGetBit(FlagTable.WearLocationFlag, slotWord, out ulong slotBits))
        {
            SendToCharacter.WriteLine(context, "REdit: Invalid wear_loc.  '? wear-loc'");
            return false;
        }

        int slot = (int)(long)slotBits;

        if ((prototype.WearFlags & WearSlots.RequiredFlag(slot)) == 0)
        {
            SendToCharacter.WriteLine(
                context,
                $"{Capitalise(prototype.ShortDescription)} ({vnum}) has wear flags: "
                + $"[{FlagTables.Format(FlagTable.ObjectWear, (ulong)prototype.WearFlags)}]");
            return false;
        }

        if (mobile.GetEquipment(slot) is not null)
        {
            SendToCharacter.WriteLine(context, "REdit:  Object already equipped.");
            return false;
        }

        char command = slot == WearSlots.None ? 'G' : 'E';
        room.Resets.Add(new ResetData(command, vnum, slot, slot, 0));

        int level = Math.Clamp(mobile.Level - 2, 0, Levels.Hero);

        // create_object runs twice in the source, once with a throwaway level and once with the
        // real one, so the first roll is drawn and dropped to keep the generator in step.
        _ = Roll.Fuzzy(context.Generator, level);

        bool shopkeeper = context.World.GetShop(source.Vnum) is not null;

        if (shopkeeper)
        {
            level = StockLevel(prototype.ItemType, command, level, context.Generator);
        }
        else
        {
            level = Roll.Fuzzy(context.Generator, level);
        }

        GameObject loaded = GameObject.FromPrototype(prototype);
        loaded.Level = level;
        context.World.AddGameObject(loaded);

        if (shopkeeper && slot == WearSlots.None)
        {
            // The keeper vouches for the display copy instead of selling it.
            loaded.ExtraFlags |= ExtraFlags.Inventory;
        }

        mobile.AddCarried(loaded);

        if (command == 'E')
        {
            mobile.Wear(loaded, slot);
        }

        SendToCharacter.WriteLine(
            context,
            $"{Capitalise(prototype.ShortDescription)} ({vnum}) has been loaded "
            + $"{FlagTables.Format(FlagTable.WearLocation, (ulong)(long)slot)} of "
            + $"{mobile.ShortDescription} ({source.Vnum}) and added to resets.");

        Act.Write(context, "$n has created $p!", ActTarget.ToRoom, obj: loaded);
        return true;
    }

    /// <summary>
    /// The level a shopkeeper's stock is created at, the ladder at the end of
    /// <c>redit_oreset</c>.
    /// </summary>
    /// <param name="itemType">Prototype's item type.</param>
    /// <param name="command">Reset letter, <c>G</c> or <c>E</c>.</param>
    /// <param name="fallback">Fuzzy level a wielded weapon keeps.</param>
    /// <param name="random">Generator to draw from.</param>
    /// <returns>The level the piece is created at.</returns>
    /// <remarks>
    /// Only a weapon asks which record it belongs to: a <c>G</c> weapon is shelf stock and gets a
    /// range, while an <c>E</c> one keeps the fuzzy level the mobile's own level produced. Every
    /// other type ignores the record.
    /// </remarks>
    private static int StockLevel(int itemType, char command, int fallback, Random random) => itemType switch
    {
        ItemTypes.Pill => Roll.Range(random, 0, 10),
        ItemTypes.Potion => Roll.Range(random, 0, 10),
        ItemTypes.Scroll => Roll.Range(random, 5, 15),
        ItemTypes.Wand => Roll.Range(random, 10, 20),
        ItemTypes.Staff => Roll.Range(random, 15, 25),
        ItemTypes.Armor => Roll.Range(random, 5, 15),
        ItemTypes.Weapon => command == 'G' ? Roll.Range(random, 5, 15) : Roll.Fuzzy(random, fallback),
        _ => 0,
    };

    /// <summary>Lists the area's rooms, the <c>redit_rlist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool ListRooms(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (AreaOf(context) is not Area area)
        {
            return false;
        }

        StringBuilder text = new();
        int column = 0;

        for (int vnum = area.MinVnum; vnum <= area.MaxVnum; vnum++)
        {
            if (context.World.GetRoom(vnum) is Room room)
            {
                Cell(text, vnum, Capitalise(room.Prototype.Name), ref column);
            }
        }

        if (column == 0)
        {
            SendToCharacter.WriteLine(context, "Room(s) not found in this area.");
            return false;
        }

        Finish(text, column);
        context.Sink.Page(context.Character, text.ToString());
        return false;
    }

    /// <summary>Lists the area's mobiles, the <c>redit_mlist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">A name to match, or <c>all</c>.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool ListMobiles(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (AreaOf(context) is not Area area)
        {
            return false;
        }

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  mlist <all/name>");
            return false;
        }

        bool all = argument.Equals("all", StringComparison.OrdinalIgnoreCase);
        StringBuilder text = new();
        int column = 0;

        for (int vnum = area.MinVnum; vnum <= area.MaxVnum; vnum++)
        {
            if (context.World.GetMobilePrototype(vnum) is not MobileData mobile)
            {
                continue;
            }

            if (all || KeywordResolver.IsName(argument, mobile.PlayerName))
            {
                Cell(text, mobile.Vnum, Capitalise(mobile.ShortDescription), ref column);
            }
        }

        if (column == 0)
        {
            SendToCharacter.WriteLine(context, "Mobile(s) not found in this area.");
            return false;
        }

        Finish(text, column);
        context.Sink.Page(context.Character, text.ToString());
        return false;
    }

    /// <summary>Lists the area's objects, the <c>redit_olist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">A name, an item type word, or <c>all</c>.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool ListObjects(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (AreaOf(context) is not Area area)
        {
            return false;
        }

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  olist <all/name/item_type>");
            return false;
        }

        bool all = argument.Equals("all", StringComparison.OrdinalIgnoreCase);
        bool byType = FlagTables.TryGetBit(FlagTable.ItemType, argument.Trim(), out ulong type);
        StringBuilder text = new();
        int column = 0;

        for (int vnum = area.MinVnum; vnum <= area.MaxVnum; vnum++)
        {
            if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype)
            {
                continue;
            }

            if (all
                || KeywordResolver.IsName(argument, prototype.Name)
                || (byType && (ulong)prototype.ItemType == type))
            {
                Cell(text, prototype.Vnum, Capitalise(prototype.ShortDescription), ref column);
            }
        }

        if (column == 0)
        {
            SendToCharacter.WriteLine(context, "Object(s) not found in this area.");
            return false;
        }

        Finish(text, column);
        context.Sink.Page(context.Character, text.ToString());
        return false;
    }

    /// <summary>Runs one of the six direction rows, the <c>redit_north</c> family.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Door subcommand and its argument.</param>
    /// <param name="door">Standard direction slot, zero through five.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool ChangeExit(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        int door) =>
        ChangeExitCore(context, session, argument, door);

    /// <summary>Writes the <c>ed</c> syntax block.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteEditSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:  ed add [keyword]");
        SendToCharacter.WriteLine(context, "         ed edit [keyword]");
        SendToCharacter.WriteLine(context, "         ed delete [keyword]");
        SendToCharacter.WriteLine(context, "         ed format [keyword]");
    }

    /// <summary>The <c>change_exit</c> port, which every direction row funnels into.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Door subcommand and its argument.</param>
    /// <param name="door">Standard direction slot.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool ChangeExitCore(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        int door)
    {
        if (context.Character.InRoom is not Room live)
        {
            return false;
        }

        // A bare flag word toggles that bit on both sides of the door.
        if (FlagTables.TryGetBit(FlagTable.Exit, argument.Trim(), out ulong bit))
        {
            if (live.Exits[door] is not Exit exit)
            {
                SendToCharacter.WriteLine(context, "That exit does not exist.");
                return false;
            }

            // This room: toggle the reset baseline, then re-derive the live state from it,
            // because players can move exit_info away from rs_flags by picking locks.
            exit.Prototype.ExitInfo ^= (ExitFlags)bit;
            exit.Flags = exit.Prototype.ExitInfo;

            int reverse = Directions.Reverse(door);

            // The far room: the source toggles both halves there instead.
            if (exit.ToRoom?.Exits[reverse] is Exit far)
            {
                far.Prototype.ExitInfo ^= (ExitFlags)bit;
                far.Flags ^= (ExitFlags)bit;
            }

            SendToCharacter.WriteLine(context, "Exit flag toggled.");
            return true;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> word = ArgumentReader.Word(rest, out _);

        if (command.IsEmpty && rest.IsEmpty)
        {
            MovementCommands.Move(context, door, quiet: true, echoes: false);
            return false;
        }

        if (!command.IsEmpty && command[0] == '?')
        {
            HelpCommand.Execute(context, "EXIT");
            return false;
        }

        if (command.Equals("delete", StringComparison.OrdinalIgnoreCase))
        {
            return Unlink(context, live, door);
        }

        if (command.Equals("link", StringComparison.OrdinalIgnoreCase))
        {
            return Link(context, live, door, word);
        }

        if (command.Equals("dig", StringComparison.OrdinalIgnoreCase))
        {
            return Dig(context, live, door, word);
        }

        if (command.Equals("room", StringComparison.OrdinalIgnoreCase))
        {
            return OneWayLink(context, live, door, word);
        }

        if (command.Equals("key", StringComparison.OrdinalIgnoreCase))
        {
            return SetKey(context, live, door, word);
        }

        if (command.Equals("name", StringComparison.OrdinalIgnoreCase))
        {
            return SetKeywords(context, live, door, word);
        }

        if (command.StartsWith("description", StringComparison.OrdinalIgnoreCase))
        {
            if (!word.IsEmpty)
            {
                SendToCharacter.WriteLine(context, "Syntax:  [direction] desc");
                return false;
            }

            if (live.Exits[door] is not Exit exit)
            {
                SendToCharacter.WriteLine(context, "That exit does not exist.");
                return false;
            }

            StringEditorCommands.Append(
                session, context, exit.Prototype.Description,
                text => exit.Prototype.Description = text);
            return true;
        }

        return false;
    }

    /// <summary>Removes a door and the one facing it, the <c>delete</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool Unlink(in CommandContext context, Room live, int door)
    {
        if (live.Exits[door] is not Exit exit)
        {
            SendToCharacter.WriteLine(context, "REdit:  Cannot delete a null exit.");
            return false;
        }

        int reverse = Directions.Reverse(door);

        if (exit.ToRoom is Room far)
        {
            far.Exits[reverse] = null;
            far.Prototype.Exits[reverse] = null;
        }

        live.Exits[door] = null;
        live.Prototype.Exits[door] = null;

        SendToCharacter.WriteLine(context, "Exit unlinked.");
        return true;
    }

    /// <summary>Links two rooms to each other, the <c>link</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">Destination vnum.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool Link(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (!TryNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax:  [direction] link [vnum]");
            return false;
        }

        if (context.World.GetRoom(vnum) is not Room target)
        {
            SendToCharacter.WriteLine(context, "REdit:  Cannot link to non-existant room.");
            return false;
        }

        if (target.Area is not Area area || !OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, "REdit:  Cannot link to that area.");
            return false;
        }

        int reverse = Directions.Reverse(door);

        if (target.Exits[reverse] is not null)
        {
            SendToCharacter.WriteLine(context, "REdit:  Remote side's exit already exists.");
            return false;
        }

        Connect(live, door, target);
        Connect(target, reverse, live);

        SendToCharacter.WriteLine(context, "Two-way link established.");
        return true;
    }

    /// <summary>Creates a room and links to it, the <c>dig</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">Vnum to create.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool Dig(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (!TryNumber(word, out _))
        {
            SendToCharacter.WriteLine(context, "Syntax: [direction] dig <vnum>");
            return false;
        }

        if (CreateRoom(context, word) is not Room created)
        {
            return false;
        }

        if (created.Exits[Directions.Reverse(door)] is not null)
        {
            return true;
        }

        Connect(live, door, created);
        Connect(created, Directions.Reverse(door), live);

        SendToCharacter.WriteLine(context, "Two-way link established.");
        return true;
    }

    /// <summary>Links one way only, the <c>room</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">Destination vnum.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool OneWayLink(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (!TryNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax:  [direction] room [vnum]");
            return false;
        }

        if (context.World.GetRoom(vnum) is not Room target)
        {
            SendToCharacter.WriteLine(context, "REdit:  Cannot link to non-existant room.");
            return false;
        }

        Connect(live, door, target);
        SendToCharacter.WriteLine(context, "One-way link established.");
        return true;
    }

    /// <summary>Sets the door's key object, the <c>key</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">Key vnum.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool SetKey(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (!TryNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax:  [direction] key [vnum]");
            return false;
        }

        if (live.Exits[door] is not Exit exit)
        {
            SendToCharacter.WriteLine(context, "That exit does not exist.");
            return false;
        }

        if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(context, "REdit:  Item doesn't exist.");
            return false;
        }

        if (prototype.ItemType != ItemTypes.Key)
        {
            SendToCharacter.WriteLine(context, "REdit:  Key doesn't exist.");
            return false;
        }

        exit.Prototype.Key = vnum;
        SendToCharacter.WriteLine(context, "Exit key set.");
        return true;
    }

    /// <summary>Sets the door's keywords, the <c>name</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">New keywords, or <c>none</c> to clear them.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool SetKeywords(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  [direction] name [string]");
            SendToCharacter.WriteLine(context, "         [direction] name none");
            return false;
        }

        if (live.Exits[door] is not Exit exit)
        {
            SendToCharacter.WriteLine(context, "That exit does not exist.");
            return false;
        }

        exit.Prototype.Keywords = word.Equals("none", StringComparison.OrdinalIgnoreCase)
            ? ""
            : word.ToString();
        SendToCharacter.WriteLine(context, "Exit name set.");
        return true;
    }

    /// <summary>Points a door at a room, creating the exit when it is missing.</summary>
    /// <param name="from">Room the door belongs to.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="to">Destination room.</param>
    private static void Connect(Room from, int door, Room to)
    {
        DoorData? prototype = from.Prototype.Exits[door];

        if (prototype is null)
        {
            prototype = new DoorData
            {
                Direction = door,
                Keywords = "",
                Description = "",
            };

            from.Prototype.Exits[door] = prototype;
        }

        prototype.ToVnum = to.Vnum;
        from.Exits[door] = new Exit(prototype) { ToRoom = to };
    }

    /// <summary>Finds an extra description by keyword, the source's <c>is_name</c> loop.</summary>
    /// <param name="room">Room to search.</param>
    /// <param name="keyword">Keyword list typed by the builder.</param>
    /// <returns>The first matching entry, or null.</returns>
    private static ExtraDescription? FindExtra(RoomData room, ReadOnlySpan<char> keyword)
    {
        foreach (ExtraDescription entry in room.ExtraDescriptions)
        {
            if (KeywordResolver.IsName(keyword, entry.Keywords))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Appends the <c>Characters:</c> line, the source's first <c>fcnt</c> block.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="live">Room being shown.</param>
    private static void AppendOccupants(StringBuilder text, Room live)
    {
        text.Append("Characters: [");
        bool found = false;

        for (Character? occupant = live.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            text.Append(FirstWord(occupant.Name)).Append(' ');
            found = true;
        }

        CloseKeywordList(text, found);
    }

    /// <summary>Appends the <c>Objects:</c> line, the source's second <c>fcnt</c> block.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="live">Room being shown.</param>
    private static void AppendContents(StringBuilder text, Room live)
    {
        text.Append("Objects:    [");
        bool found = false;

        for (GameObject? item = live.Contents; item is not null; item = item.NextContent)
        {
            text.Append(FirstWord(item.Prototype.Name)).Append(' ');
            found = true;
        }

        CloseKeywordList(text, found);
    }

    /// <summary>Appends one block per door, the source's <c>pexit</c> loop.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="live">Room being shown.</param>
    /// <remarks>
    /// A door whose live flags drifted from its reset baseline prints the extra bits in
    /// upper case, which is how the source shows a door a player has picked or forced open.
    /// </remarks>
    private static void AppendExits(StringBuilder text, Room live)
    {
        for (int door = 0; door < Directions.Count; door++)
        {
            if (live.Exits[door] is not Exit exit)
            {
                continue;
            }

            text.Append('-').Append(PadRight(Capitalise(Directions.Name(door)), 5));
            text.Append(" to [").Append(Pad(exit.ToRoom?.Vnum ?? 0, VnumColumn)).Append(']');
            text.Append(" Key: [").Append(Pad(exit.Key, VnumColumn)).Append("] ");

            string baseline = FlagTables.Format(FlagTable.Exit, (ulong)exit.Prototype.ExitInfo);
            ReadOnlySpan<char> remaining = FlagTables.Format(FlagTable.Exit, (ulong)exit.Flags);

            text.Append(" Exit flags: [");

            while (true)
            {
                ReadOnlySpan<char> word = ArgumentReader.Word(remaining, out remaining);

                if (word.IsEmpty)
                {
                    break;
                }

                if (!baseline.Contains(word, StringComparison.OrdinalIgnoreCase))
                {
                    text.Append(word.ToString().ToUpperInvariant()).Append(' ');
                    continue;
                }

                text.Append(word).Append(' ');
            }

            // The source appends a space after every word and then overwrites the last one
            // with the closing bracket.
            text.Length--;
            text.Append("]\n\r");

            if (exit.Prototype.Keywords.Length > 0)
            {
                text.Append("Kwds: [").Append(exit.Prototype.Keywords).Append("]\n\r");
            }

            if (exit.Prototype.Description.Length > 0)
            {
                text.Append(exit.Prototype.Description);
            }
        }
    }

    /// <summary>Closes a name list, collapsing the trailing space into the bracket.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="found">Whether any name was written.</param>
    private static void CloseKeywordList(StringBuilder text, bool found)
    {
        if (!found)
        {
            text.Append("none]\n\r");
            return;
        }

        text.Length--;
        text.Append("]\n\r");
    }

    /// <summary>Returns the first keyword of a name list, the source's <c>one_argument</c>.</summary>
    /// <param name="name">Keyword list.</param>
    /// <returns>The first keyword, or an empty string.</returns>
    private static ReadOnlySpan<char> FirstWord(string name) =>
        ArgumentReader.Word(name.AsSpan(), out _);

    /// <summary>Left-aligns text to a column, the source's <c>%-5s</c>.</summary>
    /// <param name="word">Text to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded text.</returns>
    private static string PadRight(string word, int width) =>
        word.Length >= width ? word : word + new string(' ', width - word.Length);

    /// <summary>The room prototype the builder is editing, the <c>EDIT_ROOM</c> macro.</summary>
    /// <param name="context">Command context.</param>
    /// <returns>The prototype, or null when the builder is nowhere.</returns>
    private static RoomData? RoomOf(in CommandContext context) => context.Character.InRoom?.Prototype;

    /// <summary>The area the builder's room belongs to.</summary>
    /// <param name="context">Command context.</param>
    /// <returns>The area, or null when the builder is nowhere.</returns>
    private static Area? AreaOf(in CommandContext context) => context.Character.InRoom?.Area;

    /// <summary>Appends one vnum and name cell, breaking the row when it is full.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="vnum">Vnum to print.</param>
    /// <param name="name">Name to print.</param>
    /// <param name="column">Cells written so far, advanced by this call.</param>
    private static void Cell(StringBuilder text, int vnum, string name, ref int column)
    {
        text.Append('[').Append(Pad(vnum, VnumColumn)).Append("] ");
        text.Append(name.Length > NameLimit ? name.AsSpan(0, NameLimit) : name);

        if (name.Length < NameColumn)
        {
            text.Append(' ', NameColumn - name.Length);
        }

        if (++column % ListingColumns == 0)
        {
            text.Append('\n').Append('\r');
        }
    }

    /// <summary>Closes the last listing row, the source's trailing <c>if (col % 3)</c>.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="column">Cells written.</param>
    private static void Finish(StringBuilder text, int column)
    {
        if (column % ListingColumns != 0)
        {
            text.Append('\n').Append('\r');
        }
    }

    /// <summary>Right-aligns a number to a column, the source's <c>%5d</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string Pad(int value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Upper-cases the first letter of a word, the <c>capitalize</c> port.</summary>
    /// <param name="word">Word to capitalise.</param>
    /// <returns>The word with its first letter upper-cased.</returns>
    private static string Capitalise(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Reads a whole argument as a number, the <c>is_number</c> plus <c>atoi</c> pair.</summary>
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
