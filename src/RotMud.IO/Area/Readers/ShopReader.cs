using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The shop section reader.</summary>
internal sealed class ShopReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        ParseShops(ref lexer, context);
    }

    private void ParseShops(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireHeader(ref lexer);

        while (true)
        {
            int keeper = lexer.ReadNumber();
            if (keeper == 0)
            {
                break;
            }

            int[] buyTypes = new int[ShopData.TradeTypeCount];
            for (int i = 0; i < buyTypes.Length; i++)
            {
                buyTypes[i] = lexer.ReadNumber();
            }

            int profitBuy = lexer.ReadNumber();
            int profitSell = lexer.ReadNumber();
            int openHour = lexer.ReadNumber();
            int closeHour = lexer.ReadNumber();
            lexer.ReadToEol();

            context._shops.Add(new ShopData
            {
                Keeper = keeper,
                BuyTypes = buyTypes,
                ProfitBuy = profitBuy,
                ProfitSell = profitSell,
                OpenHour = openHour,
                CloseHour = closeHour,
            });
        }
    }
}
