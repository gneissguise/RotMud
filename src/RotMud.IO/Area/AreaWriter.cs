// Ported from RoT 1.4 (rot14-src/src/olc_save.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using System.Text;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

using DomainArea = RotMud.Core.Domain.Area;

namespace RotMud.IO.Area;

/// <summary>
/// Writes one area back out in the <c>.are</c> format, the <c>save_area</c> port.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The text this produces is what <see cref="AreaLoader"/> reads, so the two halves agree on
/// every column: each name below comes from the same table the loader resolves it against, which
/// is why the reverse lookups sit in <c>AreaLookups</c> rather than here. The section order is
/// the source's own, <c>#AREADATA</c> then mobiles, objects, rooms, specials, resets, shops, and
/// MobProgs, closed by <c>#$</c>.
/// </para>
/// <para>
/// Deliberate departures from <c>olc_save.c</c>, each because the source loses data:
/// </para>
/// <list type="bullet">
/// <item>
/// <description>
/// <c>fwrite_flag</c> walks a 32-bit <c>long</c> in the source, so bit 32 and above are dropped
/// on every save. This writer covers the whole alphabet, bits 0 to 51, which is every bit the
/// letters can express, so <c>PLR_LONER</c> and its neighbours survive a round trip.
/// </description>
/// </item>
/// <item>
/// <description>
/// A light whose duration is below one is written as <c>999</c> by the source, which turns an
/// eternal light into one that burns out. The raw slot is written instead.
/// </description>
/// </item>
/// <item>
/// <description>
/// The clan and class blocks the loader reads on objects are written back, because the source
/// writer has no column for them and a save under ROM OLC would erase them.
/// </description>
/// </item>
/// <item>
/// <description>
/// Record order is the loaded order rather than a vnum sweep. The source sweeps vnums and walks
/// its hash bucket lists, which reorders rooms on every save for no gain.
/// </description>
/// </item>
/// <item>
/// <description>
/// Object, give, and equip resets retain their second argument instead of replacing it with zero.
/// </description>
/// </item>
/// </list>
/// <para>
/// One source quirk is kept. MobProg bindings are written in list order and the loader prepends
/// each one, so a save and load reverses them, exactly as <c>db2.c</c> does.
/// </para>
/// </remarks>
public static class AreaWriter
{
    /// <summary>Renders one area as <c>.are</c> text.</summary>
    /// <param name="area">Area to write.</param>
    /// <returns>The whole file, ending with the <c>#$</c> terminator.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="area"/> is null.</exception>
    public static string Write(DomainArea area)
    {
        ArgumentNullException.ThrowIfNull(area);

        StringBuilder text = new(4096);

        AppendHeader(text, area);
        AppendMobiles(text, area);
        AppendObjects(text, area);
        AppendRooms(text, area);
        AppendSpecials(text, area);
        AppendResets(text, area);
        AppendShops(text, area);
        AppendMobProgs(text, area);

        text.Append("#$\n");

        return text.ToString();
    }

    /// <summary>Renders the startup listing, the <c>save_area_list</c> port.</summary>
    /// <param name="areas">Loaded areas, in load order.</param>
    /// <returns>The text of <c>area.lst</c>.</returns>
    /// <remarks>
    /// The five fixed entries are the source's: the help, social, rotation, and group files this
    /// project ships from <c>content/area/</c>.
    /// </remarks>
    public static string WriteAreaList(IEnumerable<DomainArea> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);

        StringBuilder text = new(256);

        text.Append("help.are\n");
        text.Append("social.are\n");
        text.Append("rot.are\n");
        text.Append("group.are\n");
        text.Append("olc.hlp\n");

        foreach (DomainArea area in areas)
        {
            text.Append(area.Header.FileName).Append('\n');
        }

        text.Append("$\n");

        return text.ToString();
    }

    private static void AppendHeader(StringBuilder text, DomainArea area)
    {
        text.Append("#AREADATA\n");
        text.Append("Name ").Append(Fix(area.Header.Name)).Append("~\n");
        text.Append("Builders ").Append(Fix(area.Header.Builders)).Append("~\n");
        text.Append("VNUMs ").Append(area.MinVnum).Append(' ').Append(area.MaxVnum).Append('\n');
        text.Append("Credits ").Append(Fix(area.Header.Credits)).Append("~\n");
        text.Append("Security ").Append(area.Header.Security).Append('\n');
        text.Append("End\n\n\n\n");
    }

    private static void AppendMobiles(StringBuilder text, DomainArea area)
    {
        text.Append("#MOBILES\n");

        foreach (MobileData mob in area.Mobiles)
        {
            AppendMobile(text, mob);
        }

        text.Append("#0\n\n\n\n");
    }

    private static void AppendMobile(StringBuilder text, MobileData mob)
    {
        int race = mob.Race >= 0 && mob.Race < Races.Count ? mob.Race : 0;
        RaceEntry entry = Races.At(race);

        text.Append('#').Append(mob.Vnum).Append('\n');
        AppendString(text, mob.PlayerName);
        AppendString(text, mob.ShortDescription);
        AppendString(text, mob.LongDescription);
        AppendString(text, mob.Description);
        AppendString(text, entry.Name);

        // The loader ORs the race's vectors into every mobile, so the record carries the full
        // vector and the F lines below take back whatever the mobile does not want. That is the
        // source's DIF() arrangement.
        text.Append(Flags((ulong)mob.Act)).Append(' ');
        text.Append(Flags((ulong)mob.AffectedBy)).Append(' ');
        text.Append(Flags((ulong)mob.ShieldedBy)).Append(' ');
        AppendNumber(text, mob.Alignment);
        AppendNumber(text, mob.Group);
        EndLine(text);

        AppendNumber(text, mob.Level);
        AppendNumber(text, mob.HitRoll);
        EndLine(text);

        AppendDice(text, mob.Hit);
        AppendDice(text, mob.Mana);
        AppendDice(text, mob.Damage);
        text.Append(AreaLookups.NameOfAttack(mob.DamageType)).Append('\n');

        for (int i = 0; i < MobileData.ArmorClassCount; i++)
        {
            AppendNumber(text, mob.ArmorClass[i] / 10);
        }

        EndLine(text);

        text.Append(Flags((ulong)mob.Offense)).Append(' ');
        text.Append(Flags((ulong)mob.Immunity)).Append(' ');
        text.Append(Flags((ulong)mob.Resistance)).Append(' ');
        text.Append(Flags((ulong)mob.Vulnerability)).Append('\n');

        text.Append(AreaLookups.NameOfPosition(mob.StartPosition)).Append(' ');
        text.Append(AreaLookups.NameOfPosition(mob.DefaultPosition)).Append(' ');
        text.Append(AreaLookups.NameOfSex(mob.Sex)).Append(' ');
        text.Append(mob.Wealth.ToString(CultureInfo.InvariantCulture)).Append('\n');

        text.Append(Flags((ulong)mob.Form)).Append(' ');
        text.Append(Flags((ulong)mob.Parts)).Append(' ');
        text.Append(AreaLookups.NameOfSize(mob.Size)).Append(' ');
        text.Append(mob.Material.Length > 0 ? mob.Material : "unknown").Append('\n');

        AppendDifferential(text, "act", (ulong)entry.Act & ~(ulong)mob.Act);
        AppendDifferential(text, "aff", (ulong)entry.Affected & ~(ulong)mob.AffectedBy);
        AppendDifferential(text, "shd", (ulong)entry.Shielded & ~(ulong)mob.ShieldedBy);
        AppendDifferential(text, "off", (ulong)entry.Offense & ~(ulong)mob.Offense);
        AppendDifferential(text, "imm", (ulong)entry.Immunity & ~(ulong)mob.Immunity);
        AppendDifferential(text, "res", (ulong)entry.Resistance & ~(ulong)mob.Resistance);
        AppendDifferential(text, "vul", (ulong)entry.Vulnerability & ~(ulong)mob.Vulnerability);
        AppendDifferential(text, "for", (ulong)entry.Form & ~(ulong)mob.Form);
        AppendDifferential(text, "par", (ulong)entry.Parts & ~(ulong)mob.Parts);

        if (mob.DeathDescription.Length > 0)
        {
            text.Append("D ");
            AppendString(text, mob.DeathDescription);
        }

        if (mob.SayDescription.Length > 0)
        {
            text.Append("T ");
            AppendString(text, mob.SayDescription);
        }

        foreach (MobProgBinding binding in mob.MobProgs)
        {
            text.Append('M').Append(' ');
            text.Append(AreaLookups.NameOfTrigger(binding.Trigger)).Append(' ');
            AppendNumber(text, binding.Vnum);
            AppendString(text, binding.Phrase);
        }
    }

    private static void AppendObjects(StringBuilder text, DomainArea area)
    {
        text.Append("#OBJECTS\n");

        foreach (ObjectData item in area.Objects)
        {
            AppendObject(text, item);
        }

        text.Append("#0\n\n\n\n");
    }

    private static void AppendObject(StringBuilder text, ObjectData item)
    {
        text.Append('#').Append(item.Vnum).Append('\n');
        AppendString(text, item.Name);
        AppendString(text, item.ShortDescription);
        AppendString(text, item.Description);
        AppendString(text, item.Material);

        text.Append(AreaLookups.NameOfItemType(item.ItemType)).Append(' ');
        text.Append(Flags((ulong)item.ExtraFlags)).Append(' ');
        text.Append(Flags((ulong)item.WearFlags)).Append('\n');

        AppendValues(text, item);

        AppendNumber(text, item.Level);
        AppendNumber(text, item.Weight);
        AppendNumber(text, item.Cost);
        text.Append(ConditionLetter(item.Condition)).Append('\n');

        foreach (AffectData affect in item.Affects)
        {
            if (affect.Where == AffectWhere.Object || affect.BitVector == 0UL)
            {
                text.Append("A\n");
                AppendNumber(text, affect.Location);
                AppendNumber(text, affect.Modifier);
                EndLine(text);
                continue;
            }

            text.Append("F\n").Append(WhereLetter(affect.Where)).Append(' ');
            AppendNumber(text, affect.Location);
            AppendNumber(text, affect.Modifier);
            text.Append(Flags(affect.BitVector)).Append('\n');
        }

        foreach (ExtraDescription extra in item.ExtraDescriptions)
        {
            text.Append("E\n");
            AppendString(text, extra.Keywords);
            AppendString(text, extra.Description);
        }

        if (item.Clan > 0)
        {
            text.Append("C ");
            AppendString(text, AreaLookups.NameOfClan(item.Clan));
        }

        if (item.Class > 0)
        {
            text.Append("G ");
            AppendString(text, AreaLookups.NameOfClass(item.Class));
        }
    }

    /// <summary>
    /// Writes the five value slots, spelling the slots the loader resolves by name.
    /// </summary>
    /// <param name="text">Buffer to append to.</param>
    /// <param name="item">Object whose slots are written.</param>
    /// <remarks>
    /// The loader reads every other slot through <c>fread_flag</c>, which accepts plain decimal,
    /// so only the weapon class, the attack type, the liquid, and the spell slots need words. A
    /// slot holding -1 is written as <c>-1</c>, which the same reader turns back into -1.
    /// </remarks>
    private static void AppendValues(StringBuilder text, ObjectData item)
    {
        int[] value = item.Value;

        switch (item.ItemType)
        {
            case ItemTypes.Weapon:
                text.Append(AreaLookups.NameOfWeapon(value[0])).Append(' ');
                AppendNumber(text, value[1]);
                AppendNumber(text, value[2]);
                text.Append(AreaLookups.NameOfAttack(value[3])).Append(' ');

                // A slot holding -1 is the "no flags" marker, which the loader's fread_flag
                // reads back as a decimal. Widening it to a flag vector would write 32 letters.
                if (value[4] < 0)
                {
                    AppendNumber(text, value[4]);
                }
                else
                {
                    text.Append(Flags((ulong)value[4]));
                }

                EndLine(text);
                return;

            case ItemTypes.DrinkContainer:
            case ItemTypes.Fountain:
                AppendNumber(text, value[0]);
                AppendNumber(text, value[1]);
                text.Append('\'').Append(AreaLookups.NameOfLiquid(value[2])).Append("' ");
                AppendNumber(text, value[3]);
                AppendNumber(text, value[4]);
                EndLine(text);
                return;

            case ItemTypes.Wand:
            case ItemTypes.Staff:
                AppendNumber(text, value[0]);
                AppendNumber(text, value[1]);
                AppendNumber(text, value[2]);
                text.Append('\'').Append(AreaLookups.NameOfSkill(value[3])).Append("' ");
                AppendNumber(text, value[4]);
                EndLine(text);
                return;

            case ItemTypes.Scroll:
            case ItemTypes.Potion:
            case ItemTypes.Pill:
                AppendNumber(text, value[0]);
                for (int slot = 1; slot < ObjectData.ValueCount; slot++)
                {
                    text.Append('\'').Append(AreaLookups.NameOfSkill(value[slot])).Append("' ");
                }

                EndLine(text);
                return;

            default:
                for (int slot = 0; slot < ObjectData.ValueCount; slot++)
                {
                    AppendNumber(text, value[slot]);
                }

                EndLine(text);
                return;
        }
    }

    private static void AppendRooms(StringBuilder text, DomainArea area)
    {
        text.Append("#ROOMS\n");

        foreach (RoomData room in area.Rooms)
        {
            text.Append('#').Append(room.Vnum).Append('\n');
            AppendString(text, room.Name);
            AppendString(text, room.Description);

            // The area column is long gone: the loader discards it.
            text.Append("0 ").Append(((ulong)room.Flags).ToString(CultureInfo.InvariantCulture));
            text.Append(' ').Append(room.SectorType).Append('\n');

            foreach (ExtraDescription extra in room.ExtraDescriptions)
            {
                text.Append("E\n");
                AppendString(text, extra.Keywords);
                AppendString(text, extra.Description);
            }

            foreach (DoorData? door in room.Exits)
            {
                if (door is null)
                {
                    continue;
                }

                text.Append('D').Append(door.Direction).Append('\n');
                AppendString(text, door.Description);
                AppendString(text, door.Keywords);
                text.Append(LockValue(door.ExitInfo)).Append(' ');
                AppendNumber(text, door.Key);
                AppendNumber(text, door.ToVnum);
                EndLine(text);
            }

            if (room.ManaRate != 100 || room.HealRate != 100)
            {
                text.Append("M ").Append(room.ManaRate).Append(" H ").Append(room.HealRate).Append('\n');
            }

            if (room.Clan > 0)
            {
                text.Append("C ");
                AppendString(text, AreaLookups.NameOfClan(room.Clan));
            }

            if (room.Owner.Length > 0)
            {
                text.Append("O ");
                AppendString(text, room.Owner);
            }

            text.Append("S\n");
        }

        text.Append("#0\n\n\n\n");
    }

    private static void AppendSpecials(StringBuilder text, DomainArea area)
    {
        text.Append("#SPECIALS\n");

        foreach (KeyValuePair<int, string> entry in area.Specials)
        {
            text.Append("M ").Append(entry.Key).Append(' ').Append(entry.Value).Append('\n');
        }

        text.Append("S\n\n\n\n");
    }

    private static void AppendResets(StringBuilder text, DomainArea area)
    {
        text.Append("#RESETS\n");

        AppendDoorResets(text, area);

        foreach (RoomData room in area.Rooms)
        {
            foreach (ResetData reset in room.Resets)
            {
                AppendReset(text, reset);
            }
        }

        text.Append("S\n\n\n\n");
    }

    /// <summary>
    /// Writes a <c>D</c> reset for every door the area ships closed or locked, the
    /// <c>save_door_resets</c> port.
    /// </summary>
    /// <param name="text">Buffer to append to.</param>
    /// <param name="area">Area being written.</param>
    private static void AppendDoorResets(StringBuilder text, DomainArea area)
    {
        foreach (RoomData room in area.Rooms)
        {
            foreach (DoorData? door in room.Exits)
            {
                if (door is null)
                {
                    continue;
                }

                bool locked = (door.ExitInfo & ExitFlags.Locked) != 0;
                bool closed = locked || (door.ExitInfo & ExitFlags.Closed) != 0;

                if (!closed)
                {
                    continue;
                }

                text.Append("D 0 ").Append(room.Vnum).Append(' ').Append(door.Direction).Append(' ');
                text.Append(locked ? '2' : '1').Append('\n');
            }
        }
    }

    private static void AppendReset(StringBuilder text, ResetData reset)
    {
        switch (reset.Command)
        {
            case 'M':
                text.Append("M 0 ").Append(reset.Arg1).Append(' ').Append(reset.Arg2).Append(' ');
                text.Append(reset.Arg3).Append(' ').Append(reset.Arg4).Append('\n');
                return;

            case 'O':
                text.Append("O 0 ").Append(reset.Arg1).Append(' ').Append(reset.Arg2).Append(' ');
                text.Append(reset.Arg3).Append('\n');
                return;

            case 'P':
                text.Append("P 0 ").Append(reset.Arg1).Append(' ').Append(reset.Arg2).Append(' ');
                text.Append(reset.Arg3).Append(' ').Append(reset.Arg4).Append('\n');
                return;

            case 'G':
                text.Append("G 0 ").Append(reset.Arg1).Append(' ').Append(reset.Arg2).Append('\n');
                return;

            case 'E':
                text.Append("E 0 ").Append(reset.Arg1).Append(' ').Append(reset.Arg2).Append(' ');
                text.Append(reset.Arg3).Append('\n');
                return;

            case 'R':
                text.Append("R 0 ").Append(reset.Arg1).Append(' ').Append(reset.Arg2).Append('\n');
                return;

            case 'D':
                // Already written by AppendDoorResets, which reads the door prototypes.
                return;

            default:
                // The source logs a bug and carries on; an unknown letter is not the writer's
                // business to invent a line for.
                return;
        }
    }

    private static void AppendShops(StringBuilder text, DomainArea area)
    {
        text.Append("#SHOPS\n");

        foreach (ShopData shop in area.Shops)
        {
            AppendNumber(text, shop.Keeper);

            for (int trade = 0; trade < ShopData.TradeTypeCount; trade++)
            {
                AppendNumber(text, shop.BuyTypes[trade]);
            }

            AppendNumber(text, shop.ProfitBuy);
            AppendNumber(text, shop.ProfitSell);
            AppendNumber(text, shop.OpenHour);
            AppendNumber(text, shop.CloseHour);
            EndLine(text);
        }

        text.Append("0\n\n\n\n");
    }

    private static void AppendMobProgs(StringBuilder text, DomainArea area)
    {
        text.Append("#MOBPROGS\n");

        foreach (MobProgData prog in area.MobProgs)
        {
            text.Append('#').Append(prog.Vnum).Append('\n');
            AppendString(text, prog.Source);
        }

        text.Append("#0\n\n");
    }

    /// <summary>Strips the two characters the format cannot carry, the <c>fix_string</c> port.</summary>
    /// <param name="text">Source text.</param>
    /// <returns>The text without <c>\r</c> or <c>~</c>.</returns>
    private static string Fix(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        bool clean = true;

        foreach (char c in text)
        {
            if (c is '\r' or '~')
            {
                clean = false;
                break;
            }
        }

        if (clean)
        {
            return text;
        }

        StringBuilder fixedText = new(text.Length);

        foreach (char c in text)
        {
            if (c is not ('\r' or '~'))
            {
                fixedText.Append(c);
            }
        }

        return fixedText.ToString();
    }

    /// <summary>Appends a tilde-terminated line.</summary>
    /// <param name="text">Buffer to append to.</param>
    /// <param name="value">Line content.</param>
    private static void AppendString(StringBuilder text, string value) =>
        text.Append(Fix(value)).Append("~\n");

    /// <summary>
    /// Ends the current line, trimming the space the number helpers leave behind.
    /// </summary>
    /// <param name="text">Buffer to append to.</param>
    private static void EndLine(StringBuilder text)
    {
        if (text.Length > 0 && text[^1] == ' ')
        {
            text.Length -= 1;
        }

        text.Append('\n');
    }

    /// <summary>Appends a number followed by one space.</summary>
    /// <param name="text">Buffer to append to.</param>
    /// <param name="value">Number to write.</param>
    private static void AppendNumber(StringBuilder text, int value) =>
        text.Append(value.ToString(CultureInfo.InvariantCulture)).Append(' ');

    /// <summary>Appends one dice roll as <c>NdS+B</c> followed by a space.</summary>
    /// <param name="text">Buffer to append to.</param>
    /// <param name="dice">Roll to write.</param>
    private static void AppendDice(StringBuilder text, DiceRoll dice) =>
        text.Append(dice.Count.ToString(CultureInfo.InvariantCulture))
            .Append('d')
            .Append(dice.Sides.ToString(CultureInfo.InvariantCulture))
            .Append('+')
            .Append(dice.Bonus.ToString(CultureInfo.InvariantCulture))
            .Append(' ');

    /// <summary>Appends one <c>F</c> line when the field has bits to remove.</summary>
    /// <param name="text">Buffer to append to.</param>
    /// <param name="field">Three-letter field word the loader matches.</param>
    /// <param name="bits">Bits the race grants and the mobile does not want.</param>
    private static void AppendDifferential(StringBuilder text, string field, ulong bits)
    {
        if (bits == 0UL)
        {
            return;
        }

        text.Append("F ").Append(field).Append(' ').Append(Flags(bits)).Append('\n');
    }

    /// <summary>
    /// Renders a flag word the way <c>fread_flag</c> reads it, the <c>fwrite_flag</c> port.
    /// </summary>
    /// <param name="flags">Flag bits.</param>
    /// <returns><c>0</c> for no bits, else one letter per set bit from <c>A</c> to <c>z</c>.</returns>
    /// <remarks>
    /// The source walks a 32-bit <c>long</c> and loses everything above bit 31 on every save.
    /// This covers bits 0 to 51, which is the whole alphabet the letter form can express:
    /// <c>A</c> to <c>Z</c> for bits 0 to 25, then <c>a</c> to <c>z</c> for bits 26 to 51.
    /// </remarks>
    private static string Flags(ulong flags)
    {
        if (flags == 0UL)
        {
            return "0";
        }

        StringBuilder text = new(8);

        for (int bit = 0; bit <= 51; bit++)
        {
            if ((flags & (1UL << bit)) == 0UL)
            {
                continue;
            }

            text.Append(bit <= 25 ? (char)('A' + bit) : (char)('a' + bit - 26));
        }

        return text.Length == 0 ? "0" : text.ToString();
    }

    /// <summary>Maps a condition percentage to its file letter.</summary>
    /// <param name="condition">Condition from 0 to 100.</param>
    /// <returns>The letter <c>P</c>, <c>G</c>, <c>A</c>, <c>W</c>, <c>D</c>, <c>B</c>, or <c>R</c>.</returns>
    private static char ConditionLetter(int condition) => condition switch
    {
        > 90 => 'P',
        > 75 => 'G',
        > 50 => 'A',
        > 25 => 'W',
        > 10 => 'D',
        > 0 => 'B',
        _ => 'R',
    };

    /// <summary>Maps an affect target to the letter an <c>F</c> block carries.</summary>
    /// <param name="where">Affect target.</param>
    /// <returns>The letter, or <c>A</c> for a target the file cannot name.</returns>
    private static char WhereLetter(AffectWhere where) => where switch
    {
        AffectWhere.Immune => 'I',
        AffectWhere.Resist => 'R',
        AffectWhere.Vulnerable => 'V',
        AffectWhere.Shields => 'S',
        _ => 'A',
    };

    /// <summary>Maps door flags to the numeric lock column.</summary>
    /// <param name="flags">Door flags.</param>
    /// <returns>0 for a plain exit, else 1 to 4 as <c>fread_number</c> expects.</returns>
    private static int LockValue(ExitFlags flags)
    {
        if ((flags & ExitFlags.IsDoor) == 0)
        {
            return 0;
        }

        int value = 1;

        if ((flags & ExitFlags.PickProof) != 0)
        {
            value += 1;
        }

        if ((flags & ExitFlags.NoPass) != 0)
        {
            value += 2;
        }

        return value;
    }
}
