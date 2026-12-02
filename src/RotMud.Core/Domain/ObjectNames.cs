// Ported from RoT 1.4 (rot14-src/src/handler.c and rot14-src/src/const.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The display names of the object side of the world: what kind of thing an item is, and what
/// is in a drink container.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <see cref="ItemType"/> is <c>item_type_name</c> from <c>handler.c:2890</c> and
/// <see cref="Liquid"/> and <see cref="LiquidColour"/> are the first two columns of
/// <c>liq_table</c> from <c>const.c:2872</c>. The source logs a bug and returns
/// <c>(unknown)</c> for an item type it does not know, which is what a mistyped area file
/// deserves; the liquid table is indexed blindly there, so the port clamps instead of reading
/// past the end.
/// </para>
/// </remarks>
public static class ObjectNames
{
    /// <summary>Name an unknown item type is given, the source's <c>(unknown)</c>.</summary>
    public const string Unknown = "(unknown)";

    /// <summary>Liquid index water occupies, the <c>LIQ_WATER</c> constant.</summary>
    public const int Water = 0;

    /// <summary>Names an item type, the <c>item_type_name</c> port.</summary>
    /// <param name="itemType">Item type from the prototype.</param>
    /// <returns>The word the source prints, or <see cref="Unknown"/>.</returns>
    public static string ItemType(int itemType) => itemType switch
    {
        ItemTypes.Light => "light",
        ItemTypes.Scroll => "scroll",
        ItemTypes.Wand => "wand",
        ItemTypes.Staff => "staff",
        ItemTypes.Weapon => "weapon",
        ItemTypes.Treasure => "treasure",
        ItemTypes.Armor => "armor",
        ItemTypes.Clothing => "clothing",
        ItemTypes.Potion => "potion",
        ItemTypes.Furniture => "furniture",
        ItemTypes.Trash => "trash",
        ItemTypes.Container => "container",
        ItemTypes.DrinkContainer => "drink container",
        ItemTypes.Key => "key",
        ItemTypes.Food => "food",
        ItemTypes.Money => "money",
        ItemTypes.Boat => "boat",
        ItemTypes.CorpseNpc => "npc corpse",
        ItemTypes.CorpsePlayer => "pc corpse",
        ItemTypes.Fountain => "fountain",
        ItemTypes.Pill => "pill",
        ItemTypes.Map => "map",
        ItemTypes.Portal => "portal",
        ItemTypes.WarpStone => "warp stone",
        ItemTypes.Gem => "gem",
        ItemTypes.Jewelry => "jewelry",
        ItemTypes.Jukebox => "juke box",
        ItemTypes.DemonStone => "demon stone",
        ItemTypes.Exit => "exit",
        ItemTypes.Pit => "pit",
        _ => Unknown,
    };

    /// <summary>Names a liquid, the <c>liq_table</c> name column.</summary>
    /// <param name="liquid">Liquid index from a drink container's <c>value[2]</c>.</param>
    /// <returns>The liquid's name, or water's when the index is out of range.</returns>
    /// <remarks>The data lives in <see cref="Liquids"/>, which also carries the four affect
    /// columns the drink verbs read.</remarks>
    public static string Liquid(int liquid) => Liquids.NameOf(liquid);

    /// <summary>Names a liquid's colour, the <c>liq_table</c> colour column.</summary>
    /// <param name="liquid">Liquid index from a drink container's <c>value[2]</c>.</param>
    /// <returns>The colour, or water's when the index is out of range.</returns>
    public static string LiquidColour(int liquid) => Liquids.ColourOf(liquid);

    /// <summary>How many liquids the table holds.</summary>
    public static int LiquidCount => Liquids.Count;
}
