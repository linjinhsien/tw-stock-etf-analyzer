using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.Core.Tests;

public class PortfolioValuatorTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    private static MarketQuote Q(string code, string name, decimal? close, decimal? change, Market market = Market.Twse) =>
        new(code, name, market, close, change, Day, "STOCK_DAY_ALL");

    private static Dictionary<string, MarketQuote> Quotes(params MarketQuote[] quotes) => quotes.ToDictionary(q => q.Code);

    // Sample data only; not anyone's real holdings (REQ-PF-15 spirit).
    private static readonly Holding[] Sample =
    [
        new("2330", "台積電", 1_000, null, HoldingSource.Imported),
        new("0056", "元大高股息", 2_000, null, HoldingSource.Imported),
        new("00679B", null, 3_000, null, HoldingSource.Imported),
        new("00955", null, Holding.LotsToShares(2), null, HoldingSource.Manual),
    ];

    private static readonly Dictionary<string, MarketQuote> SampleQuotes = Quotes(
        Q("2330", "台積電", 600m, 10m),
        Q("0056", "元大高股息", 40m, -0.5m),
        Q("00679B", "元大美債20年", 30m, 0.2m, Market.Tpex),
        Q("00955", "中信日本商社", 20m, 0m));

    /// <req>REQ-PF-8</req>
    [Fact]
    public void REQ_PF_8_market_value_weight_and_totals()
    {
        var v = PortfolioValuator.Value(Sample, SampleQuotes);

        // 2330: 600,000; 0056: 80,000; 00679B: 90,000; 00955: 40,000 → 810,000.
        Assert.Equal(810_000m, v.TotalMarketValue);
        Assert.Equal(["2330", "00679B", "0056", "00955"], v.Positions.Select(p => p.Code)); // largest first
        var tsmc = v.Positions[0];
        Assert.Equal(600_000m, tsmc.MarketValue);
        Assert.Equal(600_000m / 810_000m, tsmc.Weight);
        Assert.InRange(v.Positions.Sum(p => p.Weight), 1m - 1e-20m, 1m + 1e-20m); // decimal division leaves the 28th digit
        Assert.Equal(10_000m, tsmc.DailyChangeValue);
    }

    /// <req>REQ-PF-8</req>
    [Fact]
    public void REQ_PF_8_total_daily_change_and_percent()
    {
        var v = PortfolioValuator.Value(Sample, SampleQuotes);

        // +10×1000 − 0.5×2000 + 0.2×3000 + 0 = 9,600; previous value 800,400.
        Assert.Equal(9_600m, v.TotalDailyChange);
        Assert.Equal(9_600m / 800_400m * 100, v.TotalDailyChangePercent);
    }

    /// <req>REQ-PF-10</req>
    [Fact]
    public void REQ_PF_10_stock_and_etf_split()
    {
        var v = PortfolioValuator.Value(Sample, SampleQuotes);

        Assert.Equal(600_000m, v.StockMarketValue);
        Assert.Equal(210_000m, v.EtfMarketValue);
        Assert.InRange(v.StockWeight + v.EtfWeight, 1m - 1e-20m, 1m + 1e-20m);
        Assert.All(v.Positions.Where(p => p.Code.StartsWith("00", StringComparison.Ordinal)), p => Assert.True(p.IsEtf));
    }

    /// <req>REQ-PF-6</req>
    [Fact]
    public void REQ_PF_6_holdings_without_a_quote_are_listed_and_excluded()
    {
        var quotes = Quotes(Q("2330", "台積電", 600m, 10m), Q("0056", "元大高股息", null, null));

        var v = PortfolioValuator.Value(Sample, quotes);

        Assert.Equal(["2330"], v.Positions.Select(p => p.Code));
        Assert.Equal(["0056", "00679B", "00955"], v.Unpriced.Select(u => u.Holding.Code));
        Assert.Equal(600_000m, v.TotalMarketValue);
        Assert.Equal(1m, v.Positions[0].Weight);
        Assert.Equal(InstrumentType.Etf, v.Unpriced.Single(u => u.Holding.Code == "00955").Type);
    }

    /// <req>REQ-PF-6</req>
    [Fact]
    public void REQ_PF_6_no_quotes_at_all_gives_zero_totals_without_dividing_by_zero()
    {
        var v = PortfolioValuator.Value(Sample, Quotes());

        Assert.Empty(v.Positions);
        Assert.Equal(4, v.Unpriced.Count);
        Assert.Equal(0m, v.TotalMarketValue);
        Assert.Null(v.TotalDailyChangePercent);
        Assert.Equal(0m, v.StockWeight);
    }

    /// <req>REQ-PF-9</req>
    [Fact]
    public void REQ_PF_9_pe_and_derived_eps_for_stocks_only()
    {
        var valuations = new Dictionary<string, StockValuation>
        {
            ["2330"] = new(Day, "2330", "台積電", 20m, 1.5m, 6m),
            ["0056"] = new(Day, "0056", "元大高股息", 15m, 8m, 1m), // must be ignored: ETF
        };

        var v = PortfolioValuator.Value(Sample, SampleQuotes, valuations: valuations);

        var tsmc = v.Positions.Single(p => p.Code == "2330");
        Assert.Equal(20m, tsmc.PEratio);
        Assert.Equal(30m, tsmc.DerivedEps); // 600 / 20
        Assert.All(v.Positions.Where(p => p.IsEtf), p =>
        {
            Assert.Null(p.PEratio);
            Assert.Null(p.DerivedEps);
        });
    }

    /// <req>REQ-PF-9</req>
    [Theory]
    [InlineData(600, 20, 30)]
    [InlineData(100, 3, 33.33)]
    public void REQ_PF_9_derive_eps(double close, double pe, double expected)
    {
        Assert.Equal((decimal)expected, PortfolioValuator.DeriveEps((decimal)close, (decimal)pe));
    }

    /// <req>REQ-PF-9</req>
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-5)]
    public void REQ_PF_9_no_eps_without_a_positive_pe(int? pe)
    {
        Assert.Null(PortfolioValuator.DeriveEps(100m, pe));
    }

    /// <req>REQ-PF-16</req>
    [Fact]
    public void REQ_PF_16_unrealized_pnl_when_cost_is_entered()
    {
        Holding[] holdings =
        [
            new("2330", null, 1_000, 500m, HoldingSource.Manual),
            new("0056", null, 2_000, 50m, HoldingSource.Manual),
            new("00679B", null, 3_000, null, HoldingSource.Imported),
        ];

        var v = PortfolioValuator.Value(holdings, SampleQuotes);

        var tsmc = v.Positions.Single(p => p.Code == "2330");
        Assert.Equal(100_000m, tsmc.UnrealizedPnl);   // (600 − 500) × 1000
        Assert.Equal(20m, tsmc.ReturnPercent);
        var etf = v.Positions.Single(p => p.Code == "0056");
        Assert.Equal(-20_000m, etf.UnrealizedPnl);    // (40 − 50) × 2000
        Assert.Equal(-20m, etf.ReturnPercent);
        Assert.Null(v.Positions.Single(p => p.Code == "00679B").UnrealizedPnl);
        Assert.Equal(600_000m, v.TotalCost);          // 500,000 + 100,000; 00679B has no cost
        Assert.Equal(80_000m, v.TotalUnrealizedPnl);
    }

    /// <req>REQ-PF-16</req>
    [Fact]
    public void REQ_PF_16_no_costs_means_no_pnl_totals()
    {
        var v = PortfolioValuator.Value(Sample, SampleQuotes);

        Assert.Null(v.TotalCost);
        Assert.Null(v.TotalUnrealizedPnl);
    }

    /// <req>REQ-PF-5</req>
    /// <req>REQ-L10N-5</req>
    [Fact]
    public void REQ_PF_5_price_and_name_come_from_the_exchange_quote()
    {
        var v = PortfolioValuator.Value([new Holding("\t00679b ", "workbook name", 1_000, null, HoldingSource.Imported)], SampleQuotes);

        var p = Assert.Single(v.Positions);
        Assert.Equal("00679B", p.Code);              // normalized
        Assert.Equal("元大美債20年", p.Name);          // exchange name wins
        Assert.Equal(30m, p.Price);
        Assert.Equal(Market.Tpex, p.Market);
        Assert.Equal("STOCK_DAY_ALL", p.QuoteSource);
    }

    /// <req>REQ-PF-8</req>
    [Fact]
    public void Instrument_list_overrides_code_based_type()
    {
        var instruments = new Dictionary<string, Instrument> { ["2330"] = new("2330", "台積電", Market.Twse, InstrumentType.Stock) };

        var v = PortfolioValuator.Value(Sample, SampleQuotes, instruments);

        Assert.Equal(InstrumentType.Stock, v.Positions.Single(p => p.Code == "2330").Type);
    }
}
