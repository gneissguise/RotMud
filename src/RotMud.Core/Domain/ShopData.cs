namespace RotMud.Core.Domain;

/// <summary>
/// SHOP_DATA: a shopkeeper's trade settings. Buy slots hold numeric item types.
/// </summary>
/// <remarks>
/// The trade columns are settable because <c>medit shop</c> edits a keeper's settings in place:
/// <c>shop hours</c>, <c>shop profit</c>, and <c>shop type</c> write the four fields and one buy
/// slot, while <c>shop assign</c> and <c>shop remove</c> add and drop the whole record. The
/// keeper vnum is the identity and stays fixed.
/// </remarks>
public sealed record ShopData
{
    /// <summary>Buy slots, matching <c>MAX_TRADE</c>.</summary>
    public const int TradeTypeCount = 5;

    /// <summary>Keeper mobile vnum.</summary>
    public required int Keeper { get; init; }

    /// <summary>Item types the shop buys, in slot order.</summary>
    public int[] BuyTypes { get; init; } = new int[TradeTypeCount];

    /// <summary>Cost multiplier applied when a player buys from the shop.</summary>
    public int ProfitBuy { get; set; }

    /// <summary>Cost multiplier applied when a player sells to the shop.</summary>
    public int ProfitSell { get; set; }

    /// <summary>First open hour, 0 to 23.</summary>
    public int OpenHour { get; set; }

    /// <summary>First closed hour, 0 to 23.</summary>
    public int CloseHour { get; set; }
}
