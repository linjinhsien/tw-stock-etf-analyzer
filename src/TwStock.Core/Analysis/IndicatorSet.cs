namespace TwStock.Core.Analysis;

/// <summary>An indicator that could not be computed for any date, with the data needed (REQ-TA-2).</summary>
public sealed record InsufficientData(string Indicator, int Required, int Available);

/// <summary>All indicators of REQ-TA-1 for one price series. Arrays align with <see cref="Series"/>.</summary>
public sealed record IndicatorSet(
    PriceSeries Series,
    decimal?[] Ma5,
    decimal?[] Ma10,
    decimal?[] Ma20,
    decimal?[] Ma60,
    decimal?[] Rsi14,
    KdResult Kd,
    MacdResult Macd,
    BollingerResult Bollinger,
    IReadOnlyList<InsufficientData> Insufficient);

/// <summary>Computes the standard indicator set: MA 5/10/20/60, RSI(14), KD(9,3,3), MACD(12,26,9), Bollinger(20,2).</summary>
public static class IndicatorCalculator
{
    /// <summary>Minimum number of prices for the first non-null value of each indicator.</summary>
    public static IReadOnlyDictionary<string, int> MinimumPoints { get; } = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["MA5"] = 5,
        ["MA10"] = 10,
        ["MA20"] = 20,
        ["MA60"] = 60,
        ["RSI14"] = 15,
        ["KD9"] = 9,
        ["MACD12,26,9"] = 26 + 9 - 1,
        ["BB20"] = 20,
    };

    public static IndicatorSet Calculate(PriceSeries series, RsiMethod rsiMethod = RsiMethod.Wilder)
    {
        ArgumentNullException.ThrowIfNull(series);

        var closes = series.Closes;
        var insufficient = MinimumPoints
            .Where(kv => series.Count < kv.Value)
            .Select(kv => new InsufficientData(kv.Key, kv.Value, series.Count))
            .ToList();

        return new IndicatorSet(
            series,
            Indicators.Sma(closes, 5),
            Indicators.Sma(closes, 10),
            Indicators.Sma(closes, 20),
            Indicators.Sma(closes, 60),
            Indicators.Rsi(closes, 14, rsiMethod),
            Indicators.Kd(series.Highs, series.Lows, closes, 9, 3, 3),
            Indicators.Macd(closes, 12, 26, 9),
            Indicators.Bollinger(closes, 20, 2m),
            insufficient);
    }
}
