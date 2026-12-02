using System.Globalization;
using TwStock.Core.Analysis;

namespace TwStock.UI.Components;

/// <summary>One day of the technical table (REQ-TA-8).</summary>
public sealed record IndicatorRow(
    DateOnly Date,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume,
    decimal? Ma5,
    decimal? Ma10,
    decimal? Ma20,
    decimal? Ma60,
    decimal? Rsi,
    decimal? K,
    decimal? D,
    decimal? Dif,
    decimal? Signal,
    decimal? Histogram,
    decimal? Upper,
    decimal? Lower);

/// <summary>Builds the price, KD and MACD charts and the technical table from an <see cref="IndicatorSet"/> (REQ-TA-7, REQ-TA-8).</summary>
public static class AnalysisCharts
{
    // Hex values of the CSS variables in wwwroot/css/theme.css. Up is red and down is green (REQ-TA-4).
    private const string Up = "#ef4444";
    private const string Down = "#10b981";
    private const string Blue = "#3b82f6";
    private const string Yellow = "#f59e0b";
    private const string Purple = "#8b5cf6";
    private const string Cyan = "#06b6d4";
    private const string Muted = "#94a3b8";

    public static ChartSpec Price(IndicatorSet set, IndicatorSnapshot? latest, string closeName = "Close", string resistanceName = "Resistance", string supportName = "Support")
    {
        ArgumentNullException.ThrowIfNull(set);
        var lines = new List<ChartLine>();
        if (latest?.Resistance is { } r)
        {
            lines.Add(new ChartLine((double)r, resistanceName, Up));
        }

        if (latest?.Support is { } s)
        {
            lines.Add(new ChartLine((double)s, supportName, Down));
        }

        return new ChartSpec(
            Labels(set),
            [
                new(closeName, set.Series.Closes.Select(c => (double?)c).ToList(), Blue),
                new("MA5", Values(set.Ma5), Yellow),
                new("MA10", Values(set.Ma10), Purple),
                new("MA20", Values(set.Ma20), Cyan),
                new("MA60", Values(set.Ma60), Muted),
                new("BB+", Values(set.Bollinger.Upper), Muted, Dashed: true),
                new("BB", Values(set.Bollinger.Middle), Muted, Dashed: true),
                new("BB-", Values(set.Bollinger.Lower), Muted, Dashed: true),
            ],
            lines);
    }

    public static ChartSpec Kd(IndicatorSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        return new ChartSpec(
            Labels(set),
            [new("K", Values(set.Kd.K), Yellow), new("D", Values(set.Kd.D), Blue)],
            [new ChartLine(80, "80", Up), new ChartLine(20, "20", Down)]);
    }

    public static ChartSpec Macd(IndicatorSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        return new ChartSpec(
            Labels(set),
            [
                new("DIF", Values(set.Macd.Dif), Blue),
                new("MACD", Values(set.Macd.Signal), Yellow),
                new("OSC", Values(set.Macd.Histogram), Muted, Kind: "bar"),
            ]);
    }

    /// <summary>Table rows, newest first.</summary>
    public static IReadOnlyList<IndicatorRow> Rows(IndicatorSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var s = set.Series;
        var rows = new List<IndicatorRow>(s.Count);
        for (var i = s.Count - 1; i >= 0; i--)
        {
            rows.Add(new IndicatorRow(
                s.Dates[i], s.Highs[i], s.Lows[i], s.Closes[i], s.Volumes[i],
                set.Ma5[i], set.Ma10[i], set.Ma20[i], set.Ma60[i], set.Rsi14[i],
                set.Kd.K[i], set.Kd.D[i], set.Macd.Dif[i], set.Macd.Signal[i], set.Macd.Histogram[i],
                set.Bollinger.Upper[i], set.Bollinger.Lower[i]));
        }

        return rows;
    }

    private static List<string> Labels(IndicatorSet set) =>
        set.Series.Dates.Select(d => d.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture)).ToList();

    private static List<double?> Values(decimal?[] values) => values.Select(v => v is { } d ? (double?)d : null).ToList();
}
