namespace TwStock.Core.Analysis;

public enum PivotType
{
    Low,
    High,
}

/// <summary>A swing point. <see cref="Index"/> is the position in the analyzed <see cref="PriceSeries"/>.</summary>
/// <param name="Confirmed">False for the last point: the swing has not reversed by the threshold yet.</param>
public sealed record Pivot(int Index, DateOnly Date, decimal Price, PivotType Type, bool Confirmed);

/// <summary>Elliott labels in cycle order: impulse 1–5, then correction A–C.</summary>
public enum WaveLabel
{
    W1,
    W2,
    W3,
    W4,
    W5,
    A,
    B,
    C,
}

/// <summary>One leg between two pivots. <see cref="InProgress"/> is true for the leg that ends at the unconfirmed last pivot.</summary>
public sealed record Wave(WaveLabel Label, Pivot Start, Pivot End, bool InProgress)
{
    public bool IsUp => End.Price > Start.Price;

    public bool IsImpulse => Label <= WaveLabel.W5;

    public decimal Length => Math.Abs(End.Price - Start.Price);
}

public enum WaveRule
{
    /// <summary>Wave 2 never retraces more than 100% of wave 1.</summary>
    Wave2AboveWave1Start,

    /// <summary>Wave 3 is never the shortest of waves 1, 3 and 5 (checked only when all three exist).</summary>
    Wave3NotShortest,

    /// <summary>Wave 4 does not enter the price territory of wave 1.</summary>
    Wave4AboveWave1Top,
}

public sealed record WaveRuleCheck(WaveRule Rule, bool Passed);

public enum WaveTrend
{
    Sideways,
    Up,
    Down,
}

public enum WaveConfidence
{
    /// <summary>No rule could be checked, or at least one rule failed.</summary>
    Low,

    /// <summary>One rule checked and passed.</summary>
    Medium,

    /// <summary>Two or more rules checked and all passed.</summary>
    High,
}

public enum WaveStatus
{
    Ok,

    /// <summary>Fewer than <see cref="ElliottWave.MinimumPoints"/> prices.</summary>
    InsufficientData,

    /// <summary>Price never moved by the reversal threshold, so there are no swings to label.</summary>
    NoPattern,
}

/// <summary>
/// Result of the wave analysis (REQ-TA-9). The count is a heuristic: <see cref="IsHeuristic"/> is always true
/// and the UI must say so.
/// </summary>
public sealed record ElliottWaveResult(
    WaveStatus Status,
    IReadOnlyList<Pivot> Pivots,
    IReadOnlyList<Wave> Waves,
    WaveLabel? Current,
    WaveTrend Trend,
    IReadOnlyList<WaveRuleCheck> Rules,
    WaveConfidence Confidence)
{
    public bool IsHeuristic => true;
}

/// <summary>
/// Elliott wave labeling (REQ-TA-9): ZigZag swing points on closing prices, up to the last 9 pivots (8 legs),
/// then the cycle 1-2-3-4-5-A-B-C aligned so that the fewest Elliott rules are broken.
/// </summary>
public static class ElliottWave
{
    public const int MinimumPoints = 30;
    public const int LookbackPoints = 120;
    public const int MaxPivots = 9;
    public const decimal DefaultThreshold = 0.05m;
    public const int TrendDays = 20;
    public const decimal TrendChange = 0.05m;

    private static readonly WaveLabel[] Cycle = Enum.GetValues<WaveLabel>();

    public static ElliottWaveResult Analyze(PriceSeries series, decimal threshold = DefaultThreshold)
    {
        ArgumentNullException.ThrowIfNull(series);
        if (threshold is <= 0 or >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(threshold), threshold, "Threshold must be between 0 and 1.");
        }

        if (series.Count < MinimumPoints)
        {
            return Empty(WaveStatus.InsufficientData, WaveTrend.Sideways);
        }

        var trend = Trend(series.Closes);
        var from = Math.Max(0, series.Count - LookbackPoints);
        var pivots = ZigZag(series, from, threshold).TakeLast(MaxPivots).ToList();
        if (pivots.Count < 2)
        {
            return Empty(WaveStatus.NoPattern, trend);
        }

        var (waves, rules) = BestLabeling(pivots);
        return new ElliottWaveResult(WaveStatus.Ok, pivots, waves, waves[^1].Label, trend, rules, Confidence(rules));
    }

    /// <summary>
    /// ZigZag on closes from <paramref name="from"/>: a pivot is confirmed when price reverses from the running
    /// extreme by at least <paramref name="threshold"/>. Pivots alternate between low and high. The last pivot is the
    /// current extreme and is unconfirmed.
    /// </summary>
    public static IReadOnlyList<Pivot> ZigZag(PriceSeries series, int from, decimal threshold)
    {
        ArgumentNullException.ThrowIfNull(series);
        var c = series.Closes;
        var pivots = new List<Pivot>();
        if (from >= c.Count)
        {
            return pivots;
        }

        Pivot Make(int i, PivotType type, bool confirmed) => new(i, series.Dates[i], c[i], type, confirmed);

        int direction = 0, extreme = from, minIndex = from, maxIndex = from;
        for (var i = from + 1; i < c.Count; i++)
        {
            switch (direction)
            {
                case 0:
                    if (c[i] < c[minIndex])
                    {
                        minIndex = i;
                    }

                    if (c[i] > c[maxIndex])
                    {
                        maxIndex = i;
                    }

                    if (c[i] >= c[minIndex] * (1 + threshold) && minIndex < i)
                    {
                        pivots.Add(Make(minIndex, PivotType.Low, true));
                        direction = 1;
                        extreme = i;
                    }
                    else if (c[i] <= c[maxIndex] * (1 - threshold) && maxIndex < i)
                    {
                        pivots.Add(Make(maxIndex, PivotType.High, true));
                        direction = -1;
                        extreme = i;
                    }

                    break;

                case 1:
                    if (c[i] > c[extreme])
                    {
                        extreme = i;
                    }
                    else if (c[i] <= c[extreme] * (1 - threshold))
                    {
                        pivots.Add(Make(extreme, PivotType.High, true));
                        direction = -1;
                        extreme = i;
                    }

                    break;

                default:
                    if (c[i] < c[extreme])
                    {
                        extreme = i;
                    }
                    else if (c[i] >= c[extreme] * (1 + threshold))
                    {
                        pivots.Add(Make(extreme, PivotType.Low, true));
                        direction = 1;
                        extreme = i;
                    }

                    break;
            }
        }

        if (direction != 0)
        {
            pivots.Add(Make(extreme, direction > 0 ? PivotType.High : PivotType.Low, false));
        }

        return pivots;
    }

    /// <summary>Checks the three Elliott rules on an up-trending impulse. Rules whose waves are missing are skipped.</summary>
    public static IReadOnlyList<WaveRuleCheck> CheckRules(IReadOnlyList<Wave> waves)
    {
        ArgumentNullException.ThrowIfNull(waves);
        var w = waves.GroupBy(x => x.Label).ToDictionary(g => g.Key, g => g.First());
        var checks = new List<WaveRuleCheck>();

        if (w.TryGetValue(WaveLabel.W1, out var w1) && w.TryGetValue(WaveLabel.W2, out var w2))
        {
            checks.Add(new(WaveRule.Wave2AboveWave1Start, w2.End.Price > w1.Start.Price));
        }

        if (w1 is not null && w.TryGetValue(WaveLabel.W3, out var w3) && w.TryGetValue(WaveLabel.W5, out var w5))
        {
            checks.Add(new(WaveRule.Wave3NotShortest, !(w3.Length < w1.Length && w3.Length < w5.Length)));
        }

        if (w1 is not null && w.TryGetValue(WaveLabel.W4, out var w4))
        {
            checks.Add(new(WaveRule.Wave4AboveWave1Top, w4.End.Price > w1.End.Price));
        }

        return checks;
    }

    private static (IReadOnlyList<Wave> Waves, IReadOnlyList<WaveRuleCheck> Rules) BestLabeling(IReadOnlyList<Pivot> pivots)
    {
        var firstIsUp = pivots[1].Price > pivots[0].Price;
        (IReadOnlyList<Wave> Waves, IReadOnlyList<WaveRuleCheck> Rules)? best = null;
        (int Failed, int Passed) bestScore = default;

        // Up legs take even cycle positions (1, 3, 5, B), down legs odd ones (2, 4, A, C). Earlier offsets win ties.
        for (var offset = firstIsUp ? 0 : 1; offset < Cycle.Length; offset += 2)
        {
            var waves = new List<Wave>(pivots.Count - 1);
            for (var i = 1; i < pivots.Count; i++)
            {
                waves.Add(new Wave(Cycle[(offset + i - 1) % Cycle.Length], pivots[i - 1], pivots[i], !pivots[i].Confirmed));
            }

            var rules = CheckRules(waves);
            var score = (Failed: rules.Count(r => !r.Passed), Passed: rules.Count(r => r.Passed));
            if (best is null || score.Failed < bestScore.Failed || (score.Failed == bestScore.Failed && score.Passed > bestScore.Passed))
            {
                best = (waves, rules);
                bestScore = score;
            }
        }

        return best!.Value;
    }

    private static WaveConfidence Confidence(IReadOnlyList<WaveRuleCheck> rules) =>
        rules.Count == 0 || rules.Any(r => !r.Passed) ? WaveConfidence.Low
        : rules.Count == 1 ? WaveConfidence.Medium
        : WaveConfidence.High;

    private static WaveTrend Trend(IReadOnlyList<decimal> closes)
    {
        if (closes.Count < TrendDays)
        {
            return WaveTrend.Sideways;
        }

        var start = closes[^TrendDays];
        if (start == 0)
        {
            return WaveTrend.Sideways;
        }

        var change = (closes[^1] - start) / start;
        return change > TrendChange ? WaveTrend.Up : change < -TrendChange ? WaveTrend.Down : WaveTrend.Sideways;
    }

    private static ElliottWaveResult Empty(WaveStatus status, WaveTrend trend) =>
        new(status, [], [], null, trend, [], WaveConfidence.Low);
}
