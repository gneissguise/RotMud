using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// The equipment slots of <c>merc.h:1356-1378</c> together with the <c>where_name</c> and
/// <c>where_order</c> tables from <c>act_info.c:62-94</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A slot is an index into these tables, not an enum, because the numbers are stored on
/// the object (<c>GameObject.WearLoc</c>) and compared directly. <see cref="None"/> is
/// <c>WEAR_NONE</c>, which is what an object in a pack or on the floor carries.
/// </para>
/// <para>
/// <see cref="Order"/> is the display order <c>equipment</c> uses: it walks that array so
/// the sheet reads light, fingers, neck, torso, head, and so on down to the light source
/// last, rather than in slot-number order.
/// </para>
/// </remarks>
public static class WearSlots
{
    /// <summary><c>WEAR_NONE</c>: the object is not equipped.</summary>
    public const int None = -1;

    /// <summary><c>WEAR_LIGHT</c>.</summary>
    public const int Light = 0;

    /// <summary><c>WEAR_FINGER_L</c>.</summary>
    public const int FingerLeft = 1;

    /// <summary><c>WEAR_FINGER_R</c>.</summary>
    public const int FingerRight = 2;

    /// <summary><c>WEAR_NECK_1</c>.</summary>
    public const int NeckFirst = 3;

    /// <summary><c>WEAR_NECK_2</c>.</summary>
    public const int NeckSecond = 4;

    /// <summary><c>WEAR_BODY</c>.</summary>
    public const int Body = 5;

    /// <summary><c>WEAR_HEAD</c>.</summary>
    public const int Head = 6;

    /// <summary><c>WEAR_LEGS</c>.</summary>
    public const int Legs = 7;

    /// <summary><c>WEAR_FEET</c>.</summary>
    public const int Feet = 8;

    /// <summary><c>WEAR_HANDS</c>.</summary>
    public const int Hands = 9;

    /// <summary><c>WEAR_ARMS</c>.</summary>
    public const int Arms = 10;

    /// <summary><c>WEAR_SHIELD</c>.</summary>
    public const int Shield = 11;

    /// <summary><c>WEAR_ABOUT</c>.</summary>
    public const int About = 12;

    /// <summary><c>WEAR_WAIST</c>.</summary>
    public const int Waist = 13;

    /// <summary><c>WEAR_WRIST_L</c>.</summary>
    public const int WristLeft = 14;

    /// <summary><c>WEAR_WRIST_R</c>.</summary>
    public const int WristRight = 15;

    /// <summary><c>WEAR_WIELD</c>.</summary>
    public const int Wield = 16;

    /// <summary><c>WEAR_HOLD</c>.</summary>
    public const int Hold = 17;

    /// <summary><c>WEAR_FLOAT</c>.</summary>
    public const int Float = 18;

    /// <summary><c>WEAR_SECONDARY</c>.</summary>
    public const int WieldSecondary = 19;

    /// <summary><c>WEAR_FACE</c>.</summary>
    public const int Face = 20;

    /// <summary><c>MAX_WEAR</c>: the number of slots.</summary>
    public const int Count = 21;

    // where_name from act_info.c:62, including the brace tokens the source carries.
    private static readonly string[] Names =
    [
        "{G<{Cused as light{G>{x     ",
        "{G<{Cworn on finger{G>{x    ",
        "{G<{Cworn on finger{G>{x    ",
        "{G<{Cworn around neck{G>{x  ",
        "{G<{Cworn around neck{G>{x  ",
        "{G<{Cworn on torso{G>{x     ",
        "{G<{Cworn on head{G>{x      ",
        "{G<{Cworn on legs{G>{x      ",
        "{G<{Cworn on feet{G>{x      ",
        "{G<{Cworn on hands{G>{x     ",
        "{G<{Cworn on arms{G>{x      ",
        "{G<{Cworn as shield{G>{x    ",
        "{G<{Cworn about body{G>{x   ",
        "{G<{Cworn about waist{G>{x  ",
        "{G<{Cworn around wrist{G>{x ",
        "{G<{Cworn around wrist{G>{x ",
        "{G<{Cprimary wield{G>{x     ",
        "{G<{Cheld{G>{x              ",
        "{G<{Cfloating nearby{G>{x   ",
        "{G<{Csecondary wield{G>{x   ",
        "{G<{Cworn on face{G>{x      ",
    ];

    // where_order from act_info.c:87.
    private static readonly int[] DisplayOrder =
    [
        FingerLeft, FingerRight, NeckFirst, NeckSecond, Body,
        Head, Face, Legs, Feet, Hands,
        Arms, Shield, About, Waist, WristLeft,
        WristRight, Wield, WieldSecondary, Hold, Float,
        Light,
    ];

    /// <summary>Slot indices in the order <c>equipment</c> lists them.</summary>
    public static ReadOnlySpan<int> Order => DisplayOrder;

    /// <summary>The <c>where_name</c> label for a slot, brace tokens included.</summary>
    /// <param name="slot">Slot index, or <see cref="None"/>.</param>
    /// <returns>The label, or an empty span when the slot is not a real one.</returns>
    public static ReadOnlySpan<char> NameOf(int slot) =>
        (uint)slot < Count ? Names[slot] : default;

    /// <summary>Whether an index is a real slot rather than <see cref="None"/> or a stray number.</summary>
    /// <param name="slot">Index to test.</param>
    /// <returns>Whether the slot can hold an object.</returns>
    public static bool IsValid(int slot) => (uint)slot < Count;

    /// <summary>
    /// The wear flag a slot demands of the object, the <c>wear_bit</c> port (<c>olc_act.c:1987</c>).
    /// </summary>
    /// <param name="slot">Slot index, or <see cref="None"/>.</param>
    /// <returns>
    /// The bit the object must carry, or <see cref="WearFlags.None"/> when the slot has no row.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Two source facts are kept rather than tidied. <c>wear_table</c> maps
    /// <c>WEAR_LIGHT</c> to <c>ITEM_LIGHT</c>, which is the item <em>type</em> constant <c>1</c>
    /// and not a wear bit, so the row that should be <c>ITEM_TAKE</c> reads as "takeable" for the
    /// same reason the first row does: a lamp can be loaded as a light only when it may be
    /// picked up.
    /// </para>
    /// <para>
    /// The table stops at <c>WEAR_HOLD</c>, so <see cref="Float"/>, <see cref="WieldSecondary"/>,
    /// and <see cref="Face"/> have no row and <c>wear_bit</c> answers zero. A membership test
    /// against zero can never pass, which is why <c>oreset &lt;vnum&gt; &lt;mob&gt; floating</c> is
    /// refused in the source whatever the object carries.
    /// </para>
    /// </remarks>
    public static WearFlags RequiredFlag(int slot) => slot switch
    {
        None => WearFlags.Take,
        Light => WearFlags.Take,
        FingerLeft or FingerRight => WearFlags.WearFinger,
        NeckFirst or NeckSecond => WearFlags.WearNeck,
        Body => WearFlags.WearBody,
        Head => WearFlags.WearHead,
        Legs => WearFlags.WearLegs,
        Feet => WearFlags.WearFeet,
        Hands => WearFlags.WearHands,
        Arms => WearFlags.WearArms,
        Shield => WearFlags.WearShield,
        About => WearFlags.WearAbout,
        Waist => WearFlags.WearWaist,
        WristLeft or WristRight => WearFlags.WearWrist,
        Wield => WearFlags.Wield,
        Hold => WearFlags.Hold,
        _ => WearFlags.None,
    };
}
