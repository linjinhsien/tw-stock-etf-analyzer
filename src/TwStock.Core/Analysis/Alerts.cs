namespace TwStock.Core.Analysis;

public enum AlertKind
{
    Bullish,
    Bearish,
    Warning,
    Neutral,
}

/// <summary>Alert rules (REQ-TA-3). The UI shows the text from resource keys <c>Alert_{Rule}</c> and <c>Alert_{Rule}_Desc</c>.</summary>
public enum AlertRule
{
    MaGoldenCross,
    MaDeathCross,
    MaBullishAlignment,
    MaBearishAlignment,
    BreakoutAboveResistance,
    BreakdownBelowSupport,
    NearResistance,
    NearSupport,
    VolumeSurgeUp,
    VolumeSurgeDown,
    VolumeDryUp,
    KdOverbought,
    KdOversold,
    KdGoldenCross,
    KdDeathCross,
    RsiOverbought,
    RsiOversold,
    MacdGoldenCross,
    MacdDeathCross,
    HistogramTurnsPositive,
    HistogramTurnsNegative,
    TouchUpperBand,
    TouchLowerBand,
}

/// <summary>
/// One alert. <see cref="Priority"/>: 1 = high, 2 = medium, 3 = low.
/// <see cref="Args"/> are the numbers shown in the description, in the order the resource string expects.
/// </summary>
public sealed record Alert(DateOnly Date, AlertRule Rule, AlertKind Kind, int Priority, IReadOnlyList<decimal> Args);

/// <summary>Thresholds. Defaults: KD 80/20 (as the prototype), RSI 70/30 (Wilder's levels; the prototype used 80/20).</summary>
public sealed record AlertOptions
{
    public decimal KdOverbought { get; init; } = 80m;
    public decimal KdOversold { get; init; } = 20m;
    public decimal RsiOverbought { get; init; } = 70m;
    public decimal RsiOversold { get; init; } = 30m;

    /// <summary>Volume at least this multiple of the 20-day average is a surge.</summary>
    public decimal VolumeSurgeRatio { get; init; } = 2m;

    /// <summary>Volume below this multiple of the 20-day average is drying up.</summary>
    public decimal VolumeDryRatio { get; init; } = 0.5m;

    /// <summary>"Near" resistance/support means within this fraction (3%).</summary>
    public decimal NearBand { get; init; } = 0.03m;

    public static AlertOptions Default { get; } = new();
}

/// <summary>Evaluates alert rules for a day (REQ-TA-3).</summary>
public static class AlertEngine
{
    public static IReadOnlyList<Alert> Evaluate(IndicatorSnapshot s, AlertOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        var o = options ?? AlertOptions.Default;
        var alerts = new List<Alert>();

        void Add(AlertRule rule, AlertKind kind, int priority, params decimal[] args) =>
            alerts.Add(new Alert(s.Date, rule, kind, priority, args));

        // Moving averages
        if (IndicatorSnapshot.CrossedAbove(s.Ma5, s.Ma20, s.PrevMa5, s.PrevMa20))
        {
            Add(AlertRule.MaGoldenCross, AlertKind.Bullish, 1);
        }

        if (IndicatorSnapshot.CrossedBelow(s.Ma5, s.Ma20, s.PrevMa5, s.PrevMa20))
        {
            Add(AlertRule.MaDeathCross, AlertKind.Bearish, 1);
        }

        if (s is { Ma5: { } m5, Ma10: { } m10, Ma20: { } m20 })
        {
            if (m5 > m10 && m10 > m20)
            {
                Add(AlertRule.MaBullishAlignment, AlertKind.Bullish, 2);
            }
            else if (m5 < m10 && m10 < m20)
            {
                Add(AlertRule.MaBearishAlignment, AlertKind.Bearish, 2);
            }
        }

        // Support and resistance (previous 20 days)
        if (s.Resistance is { } r && s.PrevClose is { } pc)
        {
            if (s.Close > r && pc <= r)
            {
                Add(AlertRule.BreakoutAboveResistance, AlertKind.Bullish, 1, r);
            }
            else if (s.Close < r && s.Close >= r * (1 - o.NearBand))
            {
                Add(AlertRule.NearResistance, AlertKind.Warning, 3, r);
            }
        }

        if (s.Support is { } sup && s.PrevClose is { } pc2)
        {
            if (s.Close < sup && pc2 >= sup)
            {
                Add(AlertRule.BreakdownBelowSupport, AlertKind.Bearish, 1, sup);
            }
            else if (s.Close > sup && s.Close <= sup * (1 + o.NearBand))
            {
                Add(AlertRule.NearSupport, AlertKind.Warning, 3, sup);
            }
        }

        // Volume
        if (s.VolumeRatio is { } vr)
        {
            if (vr >= o.VolumeSurgeRatio && s.PrevClose is { } p)
            {
                if (s.Close > p)
                {
                    Add(AlertRule.VolumeSurgeUp, AlertKind.Bullish, 2, vr);
                }
                else
                {
                    Add(AlertRule.VolumeSurgeDown, AlertKind.Warning, 2, vr);
                }
            }
            else if (vr < o.VolumeDryRatio)
            {
                Add(AlertRule.VolumeDryUp, AlertKind.Neutral, 3, vr);
            }
        }

        // KD
        if (s is { K: { } k, D: { } d })
        {
            if (k > o.KdOverbought && d > o.KdOverbought)
            {
                Add(AlertRule.KdOverbought, AlertKind.Warning, 2, k, d);
            }

            if (k < o.KdOversold && d < o.KdOversold)
            {
                Add(AlertRule.KdOversold, AlertKind.Bullish, 2, k, d);
            }
        }

        if (IndicatorSnapshot.CrossedAbove(s.K, s.D, s.PrevK, s.PrevD))
        {
            Add(AlertRule.KdGoldenCross, AlertKind.Bullish, 2, s.K!.Value, s.D!.Value);
        }

        if (IndicatorSnapshot.CrossedBelow(s.K, s.D, s.PrevK, s.PrevD))
        {
            Add(AlertRule.KdDeathCross, AlertKind.Bearish, 2, s.K!.Value, s.D!.Value);
        }

        // RSI
        if (s.Rsi is { } rsi)
        {
            if (rsi > o.RsiOverbought)
            {
                Add(AlertRule.RsiOverbought, AlertKind.Warning, 2, rsi);
            }
            else if (rsi < o.RsiOversold)
            {
                Add(AlertRule.RsiOversold, AlertKind.Bullish, 2, rsi);
            }
        }

        // MACD
        if (IndicatorSnapshot.CrossedAbove(s.Dif, s.Signal, s.PrevDif, s.PrevSignal))
        {
            Add(AlertRule.MacdGoldenCross, AlertKind.Bullish, 1);
        }

        if (IndicatorSnapshot.CrossedBelow(s.Dif, s.Signal, s.PrevDif, s.PrevSignal))
        {
            Add(AlertRule.MacdDeathCross, AlertKind.Bearish, 1);
        }

        if (s is { Histogram: { } h, PrevHistogram: { } ph })
        {
            if (h > 0 && ph <= 0)
            {
                Add(AlertRule.HistogramTurnsPositive, AlertKind.Bullish, 2);
            }
            else if (h < 0 && ph >= 0)
            {
                Add(AlertRule.HistogramTurnsNegative, AlertKind.Bearish, 2);
            }
        }

        // Bollinger
        if (s.UpperBand is { } up && s.Close >= up)
        {
            Add(AlertRule.TouchUpperBand, AlertKind.Warning, 3, up);
        }

        if (s.LowerBand is { } low && s.Close <= low)
        {
            Add(AlertRule.TouchLowerBand, AlertKind.Bullish, 3, low);
        }

        return alerts;
    }

    /// <summary>Alerts for the latest day; empty when the series has fewer than two points.</summary>
    public static IReadOnlyList<Alert> EvaluateLatest(IndicatorSet set, AlertOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        return set.Series.Count < 2 ? [] : Evaluate(IndicatorSnapshot.At(set, set.Series.Count - 1), options);
    }

    /// <summary>Alerts for every day from the second point on, oldest first (for the alert history and chart markers).</summary>
    public static IReadOnlyList<Alert> EvaluateHistory(IndicatorSet set, AlertOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        var all = new List<Alert>();
        for (var i = 1; i < set.Series.Count; i++)
        {
            all.AddRange(Evaluate(IndicatorSnapshot.At(set, i), options));
        }

        return all;
    }
}
