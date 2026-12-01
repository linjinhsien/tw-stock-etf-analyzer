namespace TwStock.Core.Analysis;

/// <summary>
/// Indicator values for one day (t) and the day before (t − 1), plus 20-day context.
/// Alert and score rules read only this record, so each rule can be tested in isolation.
/// </summary>
public sealed record IndicatorSnapshot
{
    /// <summary>Days of history (excluding today) used for support, resistance and average volume.</summary>
    public const int LookbackDays = 20;

    public required DateOnly Date { get; init; }
    public required decimal Close { get; init; }
    public decimal? PrevClose { get; init; }

    public decimal? Ma5 { get; init; }
    public decimal? Ma10 { get; init; }
    public decimal? Ma20 { get; init; }
    public decimal? PrevMa5 { get; init; }
    public decimal? PrevMa20 { get; init; }

    public decimal? Rsi { get; init; }

    public decimal? K { get; init; }
    public decimal? D { get; init; }
    public decimal? PrevK { get; init; }
    public decimal? PrevD { get; init; }

    public decimal? Dif { get; init; }
    public decimal? Signal { get; init; }
    public decimal? Histogram { get; init; }
    public decimal? PrevDif { get; init; }
    public decimal? PrevSignal { get; init; }
    public decimal? PrevHistogram { get; init; }

    public decimal? UpperBand { get; init; }
    public decimal? MiddleBand { get; init; }
    public decimal? LowerBand { get; init; }

    /// <summary>Highest high of the previous 20 trading days (today excluded).</summary>
    public decimal? Resistance { get; init; }

    /// <summary>Lowest low of the previous 20 trading days (today excluded).</summary>
    public decimal? Support { get; init; }

    /// <summary>Today's volume divided by the average volume of the previous 20 trading days.</summary>
    public decimal? VolumeRatio { get; init; }

    public static IndicatorSnapshot At(IndicatorSet set, int index)
    {
        ArgumentNullException.ThrowIfNull(set);
        var s = set.Series;
        if (index < 0 || index >= s.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Series has {s.Count} points.");
        }

        var p = index - 1;
        decimal? resistance = null, support = null, volumeRatio = null;
        if (index >= LookbackDays)
        {
            var from = index - LookbackDays;
            resistance = Enumerable.Range(from, LookbackDays).Max(i => s.Highs[i]);
            support = Enumerable.Range(from, LookbackDays).Min(i => s.Lows[i]);
            var avgVolume = Enumerable.Range(from, LookbackDays).Average(i => (decimal)s.Volumes[i]);
            volumeRatio = avgVolume > 0 ? s.Volumes[index] / avgVolume : null;
        }

        return new IndicatorSnapshot
        {
            Date = s.Dates[index],
            Close = s.Closes[index],
            PrevClose = p >= 0 ? s.Closes[p] : null,
            Ma5 = set.Ma5[index],
            Ma10 = set.Ma10[index],
            Ma20 = set.Ma20[index],
            PrevMa5 = p >= 0 ? set.Ma5[p] : null,
            PrevMa20 = p >= 0 ? set.Ma20[p] : null,
            Rsi = set.Rsi14[index],
            K = set.Kd.K[index],
            D = set.Kd.D[index],
            PrevK = p >= 0 ? set.Kd.K[p] : null,
            PrevD = p >= 0 ? set.Kd.D[p] : null,
            Dif = set.Macd.Dif[index],
            Signal = set.Macd.Signal[index],
            Histogram = set.Macd.Histogram[index],
            PrevDif = p >= 0 ? set.Macd.Dif[p] : null,
            PrevSignal = p >= 0 ? set.Macd.Signal[p] : null,
            PrevHistogram = p >= 0 ? set.Macd.Histogram[p] : null,
            UpperBand = set.Bollinger.Upper[index],
            MiddleBand = set.Bollinger.Middle[index],
            LowerBand = set.Bollinger.Lower[index],
            Resistance = resistance,
            Support = support,
            VolumeRatio = volumeRatio,
        };
    }

    /// <summary>True when <paramref name="a"/> moved from at-or-below <paramref name="b"/> to above it.</summary>
    internal static bool CrossedAbove(decimal? a, decimal? b, decimal? prevA, decimal? prevB) =>
        a is { } x && b is { } y && prevA is { } px && prevB is { } py && x > y && px <= py;

    /// <summary>True when <paramref name="a"/> moved from at-or-above <paramref name="b"/> to below it.</summary>
    internal static bool CrossedBelow(decimal? a, decimal? b, decimal? prevA, decimal? prevB) =>
        a is { } x && b is { } y && prevA is { } px && prevB is { } py && x < y && px >= py;
}
