using TwStock.Core.Analysis;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.UI.Components;

/// <summary>
/// Fixed sample data shared by the catalog page and the bUnit tests, so both show the same thing (REQ-CMP-4, REQ-CMP-6).
/// Nothing here calls a data provider.
/// </summary>
public static class SampleData
{
    public static readonly DateOnly Date = new(2025, 1, 15);

    public static Instrument Stock { get; } = new("2330", "台積電", Market.Twse, InstrumentType.Stock);
    public static Instrument Etf { get; } = new("0050", "元大台灣50", Market.Twse, InstrumentType.Etf);

    public const decimal Price = 1000.00m;
    public const decimal Up = 15.00m;
    public const decimal UpPercent = 1.52m;
    public const decimal Down = -8.00m;
    public const decimal DownPercent = -0.79m;

    public const string QueryCode = "Positions.Where(p => p.Shares > 1000).OrderByDescending(p => p.MarketValue)";
    public const string QueryError = "(1,9): error CS1002: ; expected";

    public static PositionValuation StockPosition { get; } = new(
        "2330", "台積電", InstrumentType.Stock, Market.Twse, 2000, 1000.00m, 15.00m, 2_000_000m, 0.8m,
        30_000m, null, null, null, 22.5m, null, HoldingSource.Imported, Date, "sample");

    public static PositionValuation EtfPosition { get; } = new(
        "0050", "元大台灣50", InstrumentType.Etf, Market.Twse, 5000, 40.00m, -0.20m, 200_000m, 0.2m,
        -1_000m, null, null, null, null, null, HoldingSource.Manual, Date, "sample");

    public static IReadOnlyList<PositionValuation> Positions { get; } = [StockPosition, EtfPosition];

    public static IReadOnlyList<Alert> Alerts { get; } =
    [
        new(Date, AlertRule.MaGoldenCross, AlertKind.Bullish, 1, []),
        new(Date, AlertRule.KdOverbought, AlertKind.Warning, 2, [85.2m, 80.1m]),
        new(Date, AlertRule.NearResistance, AlertKind.Neutral, 3, [1010m]),
        new(Date, AlertRule.MacdDeathCross, AlertKind.Bearish, 2, []),
    ];

    /// <summary>30 days of closes with a 5-day average and a resistance line, computed from a fixed formula.</summary>
    public static ChartSpec Chart { get; } = BuildChart();

    public static IReadOnlyList<DataGridColumn<PositionValuation>> GridColumns { get; } =
    [
        new("Code", p => p.Code),
        new("Name", p => p.Name),
        new("Shares", p => p.Shares),
        new("Price", p => p.Price),
        new("Value", p => p.MarketValue),
    ];

    private static ChartSpec BuildChart()
    {
        var labels = Enumerable.Range(0, 30).Select(i => Date.AddDays(i - 29).ToString("MM/dd", System.Globalization.CultureInfo.InvariantCulture)).ToList();
        var closes = Enumerable.Range(0, 30).Select(i => (double?)(950 + (i * 2) + ((i % 5) * 3))).ToList();
        var ma5 = closes.Select((_, i) => i < 4 ? null : closes.Skip(i - 4).Take(5).Average()).ToList();
        return new ChartSpec(
            labels,
            [new ChartSeries("Close", closes, "#3b82f6"), new ChartSeries("MA5", ma5, "#f59e0b", Dashed: true)],
            [new ChartLine(1000, "R", "#ef4444")]);
    }
}