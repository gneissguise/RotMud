namespace RotMud.Core.Domain;

/// <summary>
/// SHOP_DATA: a shopkeeper's trade settings. Buy slots hold numeric item types.
/// </summary>
public sealed record ShopData
{
    /// <summary>Buy slots, matching <c>MAX_TRADE</c>.</summary>
    public const int TradeTypeCount = 5;

    /// <summary>Keeper mobile vnum.</summary>
    public required int Keeper { get; init; }

    /// <summary>Item types the shop buys, in slot order.</summary>
    public int[] BuyTypes { get; init; } = new int[TradeTypeCount];

    /// <summary>Cost multiplier applied when a player buys from the shop.</summary>
    public required int ProfitBuy { get; init; }

    /// <summary>Cost multiplier applied when a player sells to the shop.</summary>
    public required int ProfitSell { get; init; }

    /// <summary>First open hour, 0 to 23.</summary>
    public required int OpenHour { get; init; }

    /// <summary>First closed hour, 0 to 23.</summary>
    public required int CloseHour { get; init; }
}
