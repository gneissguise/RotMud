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
public static partial class RoomEditor
{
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

            Act.Write(context, "$n has created $p!", ActTarget.ToRoom, item: placed);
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

            Act.Write(context, "$n has created $p!", ActTarget.ToRoom, item: nested);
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

        Act.Write(context, "$n has created $p!", ActTarget.ToRoom, item: loaded);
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
}
