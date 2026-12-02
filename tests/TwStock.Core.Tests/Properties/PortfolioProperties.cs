using FsCheck.Xunit;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.Core.Tests.Properties;

/// <summary>Invariants of portfolio valuation for any mix of priced and unpriced holdings.</summary>
public class PortfolioProperties
{
    private static readonly DateOnly Day = new(2026, 11, 2);

    /// <req>REQ-PF-5</req>
    /// <req>REQ-PF-6</req>
    /// <req>REQ-PF-8</req>
    [Property]
    public bool Weights_add_up_to_one_and_unpriced_holdings_are_left_out(int[] sharesRaw, int[] priceRaw, bool[] hasQuote)
    {
        var prices = Generators.Prices(priceRaw);
        if (sharesRaw.Length == 0 || prices.Length == 0)
        {
            return true;
        }

        var holdings = new List<Holding>();
        var quotes = new Dictionary<string, MarketQuote>();
        for (var i = 0; i < sharesRaw.Length; i++)
        {
            var code = (1101 + i).ToString(System.Globalization.CultureInfo.InvariantCulture);
            holdings.Add(new Holding(code, null, (Math.Abs((long)sharesRaw[i]) % 1_000_000) + 1, null, HoldingSource.Manual));
            if (hasQuote.Length == 0 || hasQuote[i % hasQuote.Length])
            {
                quotes[code] = new MarketQuote(code, code, Market.Twse, prices[i % prices.Length], null, Day, "test");
            }
        }

        var result = PortfolioValuator.Value(holdings, quotes);
        var priced = holdings.Where(h => quotes.ContainsKey(h.Code)).ToList();
        var weightSum = result.Positions.Sum(p => p.Weight);

        return result.Positions.Count == priced.Count
            && result.Unpriced.Count == holdings.Count - priced.Count
            && result.TotalMarketValue == result.Positions.Sum(p => p.MarketValue)
            && (priced.Count == 0 || Math.Abs(weightSum - 1m) < 0.000001m)
            && Math.Abs((result.StockWeight + result.EtfWeight) - (priced.Count == 0 ? 0m : 1m)) < 0.000001m;
    }
}
