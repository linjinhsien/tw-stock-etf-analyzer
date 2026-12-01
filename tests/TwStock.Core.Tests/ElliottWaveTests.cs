using TwStock.Core.Analysis;
using TwStock.Core.Models;

namespace TwStock.Core.Tests;

public class ElliottWaveTests
{
    /// <summary>Builds a series by walking linearly between turning points, 5 days per leg.</summary>
    private static PriceSeries Path(params decimal[] turns)
    {
        var closes = new List<decimal> { turns[0] };
        for (var t = 1; t < turns.Length; t++)
        {
            for (var step = 1; step <= 5; step++)
            {
                closes.Add(turns[t - 1] + ((turns[t] - turns[t - 1]) * step / 5));
            }
        }

        var start = new DateOnly(2026, 1, 1);
        return PriceSeries.From(closes.Select((c, i) => new DailyPrice("0050", start.AddDays(i), c, c, c, c, 1000, null, "t")));
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_textbook_impulse_is_labeled_1_to_5_then_A()
    {
        // 100 → 120 (1) → 110 (2) → 150 (3) → 135 (4) → 160 (5) → 140 (A, in progress). 31 points.
        var result = ElliottWave.Analyze(Path(100, 120, 110, 150, 135, 160, 140));

        Assert.Equal(WaveStatus.Ok, result.Status);
        Assert.Equal(
            [WaveLabel.W1, WaveLabel.W2, WaveLabel.W3, WaveLabel.W4, WaveLabel.W5, WaveLabel.A],
            result.Waves.Select(w => w.Label));
        Assert.Equal([100m, 120m, 110m, 150m, 135m, 160m, 140m], result.Pivots.Select(p => p.Price));
        Assert.Equal(WaveLabel.A, result.Current);
        Assert.True(result.Waves[^1].InProgress);
        Assert.All(result.Waves.SkipLast(1), w => Assert.False(w.InProgress));
        Assert.All(result.Rules, r => Assert.True(r.Passed));
        Assert.Equal(3, result.Rules.Count);
        Assert.Equal(WaveConfidence.High, result.Confidence);
        Assert.True(result.IsHeuristic);
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_pivots_alternate_and_only_the_last_is_unconfirmed()
    {
        var result = ElliottWave.Analyze(Path(100, 120, 110, 150, 135, 160, 140));

        for (var i = 1; i < result.Pivots.Count; i++)
        {
            Assert.NotEqual(result.Pivots[i - 1].Type, result.Pivots[i].Type);
            Assert.True(result.Pivots[i].Index > result.Pivots[i - 1].Index);
        }

        Assert.False(result.Pivots[^1].Confirmed);
        Assert.All(result.Pivots.SkipLast(1), p => Assert.True(p.Confirmed));
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_moves_below_threshold_are_not_swings()
    {
        // 120 → 116 is only −3.3%, so it is not a pivot at a 5% threshold.
        var series = Path(100, 120, 116, 130, 110, 125);

        var prices = ElliottWave.ZigZag(series, 0, 0.05m).Select(p => p.Price);

        Assert.Equal([100m, 130m, 110m, 125m], prices);
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_down_start_is_labeled_from_a_down_wave()
    {
        // First leg down, so labeling must start at an odd cycle position (2, 4, A or C).
        var result = ElliottWave.Analyze(Path(160, 140, 150, 120, 130, 100, 115));

        Assert.Equal(WaveStatus.Ok, result.Status);
        Assert.False(result.Waves[0].IsUp);
        Assert.Contains(result.Waves[0].Label, new[] { WaveLabel.W2, WaveLabel.W4, WaveLabel.A, WaveLabel.C });
        Assert.All(result.Waves, w => Assert.Equal(w.Label is WaveLabel.W1 or WaveLabel.W3 or WaveLabel.W5 or WaveLabel.B, w.IsUp));
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_rule_checks()
    {
        static Wave W(WaveLabel l, decimal from, decimal to) =>
            new(l, new Pivot(0, default, from, PivotType.Low, true), new Pivot(1, default, to, PivotType.High, true), false);

        var broken = ElliottWave.CheckRules(
        [
            W(WaveLabel.W1, 100, 120),
            W(WaveLabel.W2, 120, 95),   // retraces below the start of wave 1
            W(WaveLabel.W3, 95, 105),   // 10: shorter than wave 1 (20) and wave 5 (30)
            W(WaveLabel.W4, 105, 101),  // below the top of wave 1 (120)
            W(WaveLabel.W5, 101, 131),
        ]);

        Assert.Equal(
            [new(WaveRule.Wave2AboveWave1Start, false), new(WaveRule.Wave3NotShortest, false), new WaveRuleCheck(WaveRule.Wave4AboveWave1Top, false)],
            broken);
        Assert.Empty(ElliottWave.CheckRules([W(WaveLabel.A, 100, 90)]));
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_wave3_rule_needs_waves_1_3_and_5()
    {
        static Wave W(WaveLabel l, decimal from, decimal to) =>
            new(l, new Pivot(0, default, from, PivotType.Low, true), new Pivot(1, default, to, PivotType.High, true), false);

        var rules = ElliottWave.CheckRules([W(WaveLabel.W1, 100, 120), W(WaveLabel.W2, 120, 110), W(WaveLabel.W3, 110, 115)]);

        Assert.DoesNotContain(rules, r => r.Rule == WaveRule.Wave3NotShortest);
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_insufficient_data()
    {
        var result = ElliottWave.Analyze(Path(100, 110, 105)); // 11 points

        Assert.Equal(WaveStatus.InsufficientData, result.Status);
        Assert.Empty(result.Waves);
        Assert.Null(result.Current);
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_flat_market_has_no_pattern()
    {
        var result = ElliottWave.Analyze(Path(100, 102, 99, 101, 100, 102, 100));

        Assert.Equal(WaveStatus.NoPattern, result.Status);
        Assert.Equal(WaveTrend.Sideways, result.Trend);
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_uses_at_most_9_pivots()
    {
        var turns = new List<decimal> { 100 };
        for (var i = 0; i < 12; i++)
        {
            turns.Add(i % 2 == 0 ? 130 + i : 100 + i);
        }

        var result = ElliottWave.Analyze(Path([.. turns]));

        Assert.Equal(ElliottWave.MaxPivots, result.Pivots.Count);
        Assert.Equal(ElliottWave.MaxPivots - 1, result.Waves.Count);
        Assert.Equal(result.Pivots[^1].Index, result.Waves[^1].End.Index);
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_trend_from_last_20_days()
    {
        Assert.Equal(WaveTrend.Up, ElliottWave.Analyze(Path(100, 120, 110, 150, 135, 160, 175)).Trend);
        Assert.Equal(WaveTrend.Down, ElliottWave.Analyze(Path(175, 160, 170, 140, 150, 120, 100)).Trend);
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_reference_series_runs()
    {
        var series = PriceSeries.From(AlertEngineTests.ReferencePrices());

        var result = ElliottWave.Analyze(series);

        Assert.Equal(WaveStatus.Ok, result.Status);
        Assert.NotEmpty(result.Waves);
        Assert.Equal(series.Count - 1, result.Pivots[^1].Index); // 129.14 is the latest close and the highest since the last low
        Assert.Equal(result.Waves[^1].Label, result.Current);
    }

    /// <req>REQ-TA-9</req>
    [Fact]
    public void REQ_TA_9_invalid_threshold_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ElliottWave.Analyze(Path(100, 120, 110, 150, 135, 160, 140), 0m));
    }
}
