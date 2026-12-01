namespace TwStock.Core.Analysis;

public enum ScoreComponent
{
    Trend,
    Rsi,
    Kd,
    Macd,
    Bollinger,
}

/// <summary>Score rules (REQ-TA-6). The UI shows the text from resource key <c>Score_{Rule}</c>.</summary>
public enum ScoreRule
{
    // Trend (max 20 = 10 + 5 + 5)
    TrendCloseAboveMa20,
    TrendBullishAlignment,
    TrendMa5Rising,

    // RSI bands (exactly one applies)
    RsiStrong,
    RsiOverbought,
    RsiWeak,
    RsiOversold,

    // KD (max 20 = 10 + 5 + 5)
    KdKAboveD,
    KdNotExtreme,
    KdGoldenCross,

    // MACD (max 20 = 10 + 5 + 5)
    MacdHistogramPositive,
    MacdHistogramRising,
    MacdDifPositive,

    // Bollinger %B bands (exactly one applies)
    BollingerUpperHalf,
    BollingerNearUpper,
    BollingerLowerHalf,
    BollingerNearLower,

    /// <summary>Not enough data for this component; it gets the neutral 10 points.</summary>
    InsufficientData,
}

/// <summary>One rule check. <see cref="Points"/> are the points the rule gives when <see cref="Met"/> is true.</summary>
public sealed record ScoreCheck(ScoreRule Rule, int Points, bool Met);

public sealed record ScorePart(ScoreComponent Component, int Points, IReadOnlyList<ScoreCheck> Checks)
{
    public const int MaxPoints = 20;
}

/// <summary>Total 0 to 100 = five components of 0 to 20. <see cref="Parts"/> shows which rule gave which points (REQ-TA-6).</summary>
public sealed record TechnicalScoreResult(int Total, IReadOnlyList<ScorePart> Parts);

/// <summary>Rule-based technical score (REQ-TA-6). This is a heuristic summary, not a forecast.</summary>
public static class TechnicalScore
{
    public const int NeutralPoints = 10;

    public static TechnicalScoreResult Calculate(IndicatorSnapshot s, AlertOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        var o = options ?? AlertOptions.Default;

        ScorePart[] parts = [Trend(s), Rsi(s, o), Kd(s, o), Macd(s), Bollinger(s)];
        return new TechnicalScoreResult(parts.Sum(p => p.Points), parts);
    }

    private static ScorePart Trend(IndicatorSnapshot s)
    {
        if (s is not { Ma5: { } m5, Ma10: { } m10, Ma20: { } m20, PrevMa5: { } pm5 })
        {
            return Insufficient(ScoreComponent.Trend);
        }

        return Sum(
            ScoreComponent.Trend,
            new ScoreCheck(ScoreRule.TrendCloseAboveMa20, 10, s.Close > m20),
            new ScoreCheck(ScoreRule.TrendBullishAlignment, 5, m5 > m10 && m10 > m20),
            new ScoreCheck(ScoreRule.TrendMa5Rising, 5, m5 > pm5));
    }

    private static ScorePart Rsi(IndicatorSnapshot s, AlertOptions o)
    {
        if (s.Rsi is not { } rsi)
        {
            return Insufficient(ScoreComponent.Rsi);
        }

        return Sum(
            ScoreComponent.Rsi,
            new ScoreCheck(ScoreRule.RsiStrong, 20, rsi >= 50 && rsi <= o.RsiOverbought),
            new ScoreCheck(ScoreRule.RsiOverbought, 12, rsi > o.RsiOverbought),
            new ScoreCheck(ScoreRule.RsiWeak, 8, rsi >= o.RsiOversold && rsi < 50),
            new ScoreCheck(ScoreRule.RsiOversold, 4, rsi < o.RsiOversold));
    }

    private static ScorePart Kd(IndicatorSnapshot s, AlertOptions o)
    {
        if (s is not { K: { } k, D: { } d })
        {
            return Insufficient(ScoreComponent.Kd);
        }

        return Sum(
            ScoreComponent.Kd,
            new ScoreCheck(ScoreRule.KdKAboveD, 10, k > d),
            new ScoreCheck(ScoreRule.KdNotExtreme, 5, k >= o.KdOversold && k <= o.KdOverbought),
            new ScoreCheck(ScoreRule.KdGoldenCross, 5, IndicatorSnapshot.CrossedAbove(s.K, s.D, s.PrevK, s.PrevD)));
    }

    private static ScorePart Macd(IndicatorSnapshot s)
    {
        if (s is not { Histogram: { } h, PrevHistogram: { } ph, Dif: { } dif })
        {
            return Insufficient(ScoreComponent.Macd);
        }

        return Sum(
            ScoreComponent.Macd,
            new ScoreCheck(ScoreRule.MacdHistogramPositive, 10, h > 0),
            new ScoreCheck(ScoreRule.MacdHistogramRising, 5, h > ph),
            new ScoreCheck(ScoreRule.MacdDifPositive, 5, dif > 0));
    }

    private static ScorePart Bollinger(IndicatorSnapshot s)
    {
        if (s is not { UpperBand: { } up, LowerBand: { } low } || up == low)
        {
            return Insufficient(ScoreComponent.Bollinger);
        }

        var percentB = (s.Close - low) / (up - low);
        return Sum(
            ScoreComponent.Bollinger,
            new ScoreCheck(ScoreRule.BollingerUpperHalf, 20, percentB >= 0.5m && percentB < 0.9m),
            new ScoreCheck(ScoreRule.BollingerNearUpper, 12, percentB >= 0.9m),
            new ScoreCheck(ScoreRule.BollingerLowerHalf, 10, percentB >= 0.2m && percentB < 0.5m),
            new ScoreCheck(ScoreRule.BollingerNearLower, 5, percentB < 0.2m));
    }

    private static ScorePart Sum(ScoreComponent component, params ScoreCheck[] checks) =>
        new(component, Math.Min(ScorePart.MaxPoints, checks.Where(c => c.Met).Sum(c => c.Points)), checks);

    private static ScorePart Insufficient(ScoreComponent component) =>
        new(component, NeutralPoints, [new ScoreCheck(ScoreRule.InsufficientData, NeutralPoints, true)]);
}
