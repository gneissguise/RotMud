namespace RotMud.Core.Domain;

/// <summary>
/// The <c>ITEM_*</c> constants from <c>merc.h:1057-1088</c>, the <c>item_type</c> values an
/// area file writes for an object and the code branches on.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// These are a plain <c>int</c> vocabulary rather than an enum, because the loader stores
/// the number it read and ROT compares against these same numbers. The gaps in the
/// sequence are the source's own: 6, 7, 14, 16, 21, 22, and 27 to 31 were retired.
/// </para>
/// </remarks>
public static class ItemTypes
{
    /// <summary><c>ITEM_LIGHT</c>.</summary>
    public const int Light = 1;

    /// <summary><c>ITEM_SCROLL</c>.</summary>
    public const int Scroll = 2;

    /// <summary><c>ITEM_WAND</c>.</summary>
    public const int Wand = 3;

    /// <summary><c>ITEM_STAFF</c>.</summary>
    public const int Staff = 4;

    /// <summary><c>ITEM_WEAPON</c>.</summary>
    public const int Weapon = 5;

    /// <summary><c>ITEM_TREASURE</c>.</summary>
    public const int Treasure = 8;

    /// <summary><c>ITEM_ARMOR</c>.</summary>
    public const int Armor = 9;

    /// <summary><c>ITEM_POTION</c>.</summary>
    public const int Potion = 10;

    /// <summary><c>ITEM_CLOTHING</c>.</summary>
    public const int Clothing = 11;

    /// <summary><c>ITEM_FURNITURE</c>.</summary>
    public const int Furniture = 12;

    /// <summary><c>ITEM_TRASH</c>.</summary>
    public const int Trash = 13;

    /// <summary><c>ITEM_CONTAINER</c>.</summary>
    public const int Container = 15;

    /// <summary><c>ITEM_DRINK_CON</c>.</summary>
    public const int DrinkContainer = 17;

    /// <summary><c>ITEM_KEY</c>.</summary>
    public const int Key = 18;

    /// <summary><c>ITEM_FOOD</c>.</summary>
    public const int Food = 19;

    /// <summary><c>ITEM_MONEY</c>.</summary>
    public const int Money = 20;

    /// <summary><c>ITEM_BOAT</c>.</summary>
    public const int Boat = 22;

    /// <summary><c>ITEM_CORPSE_NPC</c>.</summary>
    public const int CorpseNpc = 23;

    /// <summary><c>ITEM_CORPSE_PC</c>.</summary>
    public const int CorpsePlayer = 24;

    /// <summary><c>ITEM_FOUNTAIN</c>.</summary>
    public const int Fountain = 25;

    /// <summary><c>ITEM_PILL</c>.</summary>
    public const int Pill = 26;

    /// <summary><c>ITEM_MAP</c>.</summary>
    public const int Map = 28;

    /// <summary><c>ITEM_PORTAL</c>.</summary>
    public const int Portal = 29;

    /// <summary><c>ITEM_WARP_STONE</c>: the component a portal or nexus consumes.</summary>
    public const int WarpStone = 30;

    /// <summary><c>ITEM_JUKEBOX</c>.</summary>
    public const int Jukebox = 34;

    /// <summary><c>ITEM_GEM</c>.</summary>
    public const int Gem = 32;

    /// <summary><c>ITEM_JEWELRY</c>.</summary>
    public const int Jewelry = 33;

    /// <summary><c>ITEM_DEMON_STONE</c>: the component a conjure consumes.</summary>
    public const int DemonStone = 35;

    /// <summary><c>ITEM_EXIT</c>: an object that acts as a way out.</summary>
    public const int Exit = 36;

    /// <summary><c>ITEM_PIT</c>.</summary>
    public const int Pit = 37;

    /// <summary>Whether a type can hold other objects, the <c>ITEM_CONTAINER</c> family.</summary>
    /// <param name="itemType">Item type to test.</param>
    /// <returns>Whether the object is a container, pit, or corpse.</returns>
    public static bool IsContainer(int itemType) =>
        itemType is Container or Pit or CorpseNpc or CorpsePlayer;
}
