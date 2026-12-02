using RotMud.Core.Domain;

namespace RotMud.IO.Area;

/// <summary>
/// Port of <c>convert_objects</c> and <c>convert_object</c> from
/// <c>rot14-src/src/db2.c</c>. Legacy <c>#OBJOLD</c> prototypes carry no usable
/// level, cost, or item values, so the engine derives them once at boot from the
/// reset programs, the mobiles that stock them, and the shops that sell them.
/// </summary>
/// <remarks>
/// <para>
/// The conversion needs every area at once: mob vnums, shop keepers, and reset
/// programs can all live in files other than the one that declares the object.
/// </para>
/// <para>
/// One deliberate divergence: the C version keeps the current mobile in a
/// function-scope pointer that is never reset, so an <c>'O'</c>, <c>'G'</c>, or
/// <c>'E'</c> reset in a room with no preceding <c>'M'</c> borrows the mobile
/// from an earlier room. This port resets the pointer per room, which is what the
/// comment in the C source intends.
/// </para>
/// </remarks>
public static class LegacyObjectConverter
{
    /// <summary>Level floor applied to items stocked by a shop keeper.</summary>
    private const int ShopFloorDefault = 0;

    /// <summary>Level floor for pills and potions stocked by a shop keeper.</summary>
    private const int ShopFloorPill = 5;

    /// <summary>Level floor for scrolls, armour, and weapons stocked by a shop keeper.</summary>
    private const int ShopFloorGear = 10;

    /// <summary>Level floor for wands and treasure stocked by a shop keeper.</summary>
    private const int ShopFloorWand = 15;

    /// <summary>Level floor for staves stocked by a shop keeper.</summary>
    private const int ShopFloorStaff = 20;

    /// <summary>Highest dice count a converted weapon may use.</summary>
    private const int WeaponMaxDice = 5;

    /// <summary>Converts every legacy object in the corpus.</summary>
    /// <param name="areas">Parsed areas in load order.</param>
    /// <returns>
    /// Converted prototypes keyed by vnum. Objects that were already new format
    /// are absent. An entry can also carry only a derived level when the object
    /// is referenced by a reset but sits outside every area's declared vnum range;
    /// those stay in legacy form, exactly as they do in C.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="areas"/> is null.</exception>
    public static IReadOnlyDictionary<int, ObjectData> Convert(IReadOnlyList<AreaFile> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);

        Dictionary<int, ObjectData> converted = [];

        Dictionary<int, ObjectData> objects = [];
        Dictionary<int, MobileData> mobiles = [];
        HashSet<int> shopKeepers = [];

        foreach (AreaFile area in areas)
        {
            foreach (ObjectData prototype in area.Objects)
            {
                objects.TryAdd(prototype.Vnum, prototype);
            }

            foreach (MobileData prototype in area.Mobiles)
            {
                mobiles.TryAdd(prototype.Vnum, prototype);
            }

            foreach (ShopData shop in area.Shops)
            {
                shopKeepers.Add(shop.Keeper);
            }
        }

        bool anyLegacy = false;
        foreach (ObjectData prototype in objects.Values)
        {
            if (!prototype.NewFormat)
            {
                anyLegacy = true;
                break;
            }
        }

        if (!anyLegacy)
        {
            return converted;
        }

        AssignLevels(areas, objects, mobiles, shopKeepers, converted);

        List<(int Min, int Max)> ranges = RangesOf(areas);

        // Second pass: convert every legacy object the file lists, matching the conversion
        // convert_objects performs. The walk is over the area's own object list rather than its
        // declared vnum range, because a range costs one iteration per declared number and a
        // corrupt header can put that in the billions. An object outside every declared range is
        // left in its legacy form, which is what the source's range walk does.
        foreach (AreaFile area in areas)
        {
            foreach (ObjectData listed in area.Objects)
            {
                if (!objects.TryGetValue(listed.Vnum, out ObjectData? prototype)
                    || !InAnyRange(ranges, listed.Vnum))
                {
                    continue;
                }

                ObjectData current = converted.TryGetValue(listed.Vnum, out ObjectData? pending) ? pending : prototype;
                if (current.NewFormat)
                {
                    continue;
                }

                converted[listed.Vnum] = ConvertObject(current);
            }
        }

        return converted;
    }

    /// <summary>
    /// First pass: derives levels from the reset programs, following
    /// <c>convert_objects</c> (<c>db2.c:656</c>).
    /// </summary>
    private static void AssignLevels(
        IReadOnlyList<AreaFile> areas,
        Dictionary<int, ObjectData> objects,
        Dictionary<int, MobileData> mobiles,
        HashSet<int> shopKeepers,
        Dictionary<int, ObjectData> converted)
    {
        List<(int Min, int Max)> ranges = RangesOf(areas);

        foreach (AreaFile area in areas)
        {
            // The area's own rooms, which is the set the vnum-range walk used to find through a
            // dictionary probe per declared number.
            foreach (RoomData room in area.Rooms)
            {
                if (!InAnyRange(ranges, room.Vnum))
                {
                    continue;
                }

                MobileData? currentMobile = null;

                foreach (ResetData reset in room.Resets)
                {
                    switch (reset.Command)
                    {
                        case 'M':
                            currentMobile = mobiles.GetValueOrDefault(reset.Arg1);
                            break;

                        case 'O':
                            if (!objects.TryGetValue(reset.Arg1, out ObjectData? placed)
                                || placed.NewFormat
                                || currentMobile is null)
                            {
                                break;
                            }

                            ApplyLevel(placed, currentMobile.Level - 2, floor: false, converted);
                            break;

                        case 'P':
                            {
                                if (!objects.TryGetValue(reset.Arg1, out ObjectData? contained)
                                    || contained.NewFormat
                                    || !objects.TryGetValue(reset.Arg3, out ObjectData? container))
                                {
                                    break;
                                }

                                // The container's level may already have been raised by an
                                // earlier 'O' reset in the same room, so read the pending value.
                                int containerLevel = converted.TryGetValue(container.Vnum, out ObjectData? pending)
                                    ? pending.Level
                                    : container.Level;

                                ApplyLevel(contained, containerLevel, floor: false, converted);
                                break;
                            }

                        case 'G':
                        case 'E':
                            {
                                if (!objects.TryGetValue(reset.Arg1, out ObjectData? held)
                                    || held.NewFormat
                                    || currentMobile is null)
                                {
                                    break;
                                }

                                bool fromShop = shopKeepers.Contains(currentMobile.Vnum);
                                int reference = fromShop ? ShopLevelFloor(held.ItemType) : currentMobile.Level;
                                ApplyLevel(held, reference, fromShop, converted);
                                break;
                            }

                        default:
                            break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Applies the <c>convert_objects</c> level rule. Shop stock uses a floor
    /// (<c>UMAX(reference, level)</c>); every other reset keeps an explicit level
    /// and clamps it to the reference (<c>level &lt; 1 ? reference :
    /// UMIN(level, reference)</c>).
    /// </summary>
    /// <param name="prototype">Prototype being adjusted.</param>
    /// <param name="reference">Floor, or clamp target, taken from the reset chain.</param>
    /// <param name="floor">Whether <paramref name="reference"/> is a floor rather than a clamp.</param>
    /// <param name="converted">Pending results, which keep the running level.</param>
    private static void ApplyLevel(
        ObjectData prototype,
        int reference,
        bool floor,
        Dictionary<int, ObjectData> converted)
    {
        ObjectData current = converted.TryGetValue(prototype.Vnum, out ObjectData? pending) ? pending : prototype;

        int level = floor
            ? Math.Max(reference, current.Level)
            : current.Level < 1 ? reference : Math.Min(current.Level, reference);

        converted[prototype.Vnum] = current with { Level = level };
    }

    /// <summary>The declared vnum ranges of every area, for the source's "inside a range" test.</summary>
    /// <param name="areas">Areas being converted.</param>
    /// <returns>Each area's declared minimum and maximum, in file order.</returns>
    private static List<(int Min, int Max)> RangesOf(IReadOnlyList<AreaFile> areas)
    {
        List<(int Min, int Max)> ranges = [];

        foreach (AreaFile area in areas)
        {
            ranges.Add((area.Header.MinVnum, area.Header.MaxVnum));
        }

        return ranges;
    }

    /// <summary>Whether a vnum falls inside any declared area range.</summary>
    /// <param name="ranges">Ranges from <see cref="RangesOf"/>.</param>
    /// <param name="vnum">Vnum to test.</param>
    /// <returns>Whether the source's range walk would have visited the number.</returns>
    private static bool InAnyRange(List<(int Min, int Max)> ranges, int vnum)
    {
        foreach ((int min, int max) in ranges)
        {
            if (vnum >= min && vnum <= max)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Shop keeper level floors, from the <c>'G'</c>/<c>'E'</c> branch of <c>convert_objects</c>.</summary>
    private static int ShopLevelFloor(int itemType) => itemType switch
    {
        AreaLookups.ItemPill or AreaLookups.ItemPotion => ShopFloorPill,
        AreaLookups.ItemScroll or AreaLookups.ItemArmor or AreaLookups.ItemWeapon => ShopFloorGear,
        AreaLookups.ItemWand or AreaLookups.ItemTreasure => ShopFloorWand,
        AreaLookups.ItemStaff => ShopFloorStaff,
        _ => ShopFloorDefault,
    };

    /// <summary>
    /// Second pass: rewrites level, cost, and values for one legacy prototype,
    /// following <c>convert_object</c> (<c>db2.c:798</c>).
    /// </summary>
    private static ObjectData ConvertObject(ObjectData prototype)
    {
        int level = prototype.Level;
        int cost = 10 * level;
        int[] value = (int[])prototype.Value.Clone();

        switch (prototype.ItemType)
        {
            case AreaLookups.ItemWand:
            case AreaLookups.ItemStaff:
                value[2] = value[1];
                break;

            case AreaLookups.ItemWeapon:
                // The C code divides by the dice count without a guard, so a deeply
                // negative legacy level would abort the boot with a divide by zero.
                int dice = Math.Clamp((level / 4) + 1, 1, WeaponMaxDice);
                value[1] = dice;
                value[2] = (level + 7) / dice;
                break;

            case AreaLookups.ItemArmor:
                int armor = (level / 5) + 3;
                value[0] = armor;
                value[1] = armor;
                value[2] = armor;
                break;

            case AreaLookups.ItemMoney:
                value[0] = cost;
                break;

            default:
                break;
        }

        return prototype with
        {
            Level = Math.Max(0, level),
            Cost = cost,
            Value = value,
            NewFormat = true,
        };
    }
}
