using TwStock.Core.Analysis;
using TwStock.Core.Models;

namespace TwStock.Core.Tests;

public class AlertEngineTests
{
    /// <summary>A flat day that triggers no rule: everything at 100, K = D = 50, RSI 50, MACD 0, bands 90–110.</summary>
    internal static readonly IndicatorSnapshot Neutral = new()
    {
        Date = new DateOnly(2026, 12, 1),
        Close = 100m,
        PrevClose = 100m,
        Ma5 = 100m,
        Ma10 = 100m,
        Ma20 = 100m,
        PrevMa5 = 100m,
        PrevMa20 = 100m,
        Rsi = 50m,
        K = 50m,
        D = 50m,
        PrevK = 50m,
        PrevD = 50m,
        Dif = 0m,
        Signal = 0m,
        Histogram = 0m,
        PrevDif = 0m,
        PrevSignal = 0m,
        PrevHistogram = 0m,
        UpperBand = 110m,
        MiddleBand = 100m,
        LowerBand = 90m,
        Resistance = 120m,
        Support = 80m,
        VolumeRatio = 1m,
    };

    private static readonly Dictionary<string, (Func<IndicatorSnapshot, IndicatorSnapshot> Change, AlertRule Rule, AlertKind Kind, int Priority, decimal[] Args)> Cases = new()
    {
        ["ma golden cross"] = (s => s with { PrevMa5 = 99m, Ma5 = 101m }, AlertRule.MaGoldenCross, AlertKind.Bullish, 1, []),
        ["ma death cross"] = (s => s with { PrevMa5 = 101m, Ma5 = 99m }, AlertRule.MaDeathCross, AlertKind.Bearish, 1, []),
        ["bullish alignment"] = (s => s with { Ma5 = 103m, Ma10 = 102m, Ma20 = 101m, PrevMa5 = 103m, PrevMa20 = 101m }, AlertRule.MaBullishAlignment, AlertKind.Bullish, 2, []),
        ["bearish alignment"] = (s => s with { Ma5 = 97m, Ma10 = 98m, Ma20 = 99m, PrevMa5 = 97m, PrevMa20 = 99m }, AlertRule.MaBearishAlignment, AlertKind.Bearish, 2, []),
        ["breakout"] = (s => s with { Resistance = 105m, PrevClose = 104m, Close = 106m, UpperBand = 120m }, AlertRule.BreakoutAboveResistance, AlertKind.Bullish, 1, [105m]),
        ["breakdown"] = (s => s with { Support = 95m, PrevClose = 96m, Close = 94m, LowerBand = 80m }, AlertRule.BreakdownBelowSupport, AlertKind.Bearish, 1, [95m]),
        ["near resistance"] = (s => s with { Resistance = 102m }, AlertRule.NearResistance, AlertKind.Warning, 3, [102m]),
        ["near support"] = (s => s with { Support = 98m }, AlertRule.NearSupport, AlertKind.Warning, 3, [98m]),
        ["volume surge up"] = (s => s with { VolumeRatio = 2.5m, PrevClose = 99m }, AlertRule.VolumeSurgeUp, AlertKind.Bullish, 2, [2.5m]),
        ["volume surge flat"] = (s => s with { VolumeRatio = 2m }, AlertRule.VolumeSurgeDown, AlertKind.Warning, 2, [2m]),
        ["volume dry"] = (s => s with { VolumeRatio = 0.4m }, AlertRule.VolumeDryUp, AlertKind.Neutral, 3, [0.4m]),
        ["kd overbought"] = (s => s with { K = 85m, D = 82m, PrevK = 85m, PrevD = 82m }, AlertRule.KdOverbought, AlertKind.Warning, 2, [85m, 82m]),
        ["kd oversold"] = (s => s with { K = 15m, D = 18m, PrevK = 15m, PrevD = 18m }, AlertRule.KdOversold, AlertKind.Bullish, 2, [15m, 18m]),
        ["kd golden cross"] = (s => s with { PrevK = 49m, K = 52m }, AlertRule.KdGoldenCross, AlertKind.Bullish, 2, [52m, 50m]),
        ["kd death cross"] = (s => s with { PrevK = 51m, K = 48m }, AlertRule.KdDeathCross, AlertKind.Bearish, 2, [48m, 50m]),
        ["rsi overbought"] = (s => s with { Rsi = 75m }, AlertRule.RsiOverbought, AlertKind.Warning, 2, [75m]),
        ["rsi oversold"] = (s => s with { Rsi = 25m }, AlertRule.RsiOversold, AlertKind.Bullish, 2, [25m]),
        ["macd golden cross"] = (s => s with { PrevDif = -0.1m, Dif = 0.1m, PrevHistogram = 0m, Histogram = 0m }, AlertRule.MacdGoldenCross, AlertKind.Bullish, 1, []),
        ["macd death cross"] = (s => s with { PrevDif = 0.1m, Dif = -0.1m, PrevHistogram = 0m, Histogram = 0m }, AlertRule.MacdDeathCross, AlertKind.Bearish, 1, []),
        ["histogram positive"] = (s => s with { PrevHistogram = -0.2m, Histogram = 0.3m }, AlertRule.HistogramTurnsPositive, AlertKind.Bullish, 2, []),
        ["histogram negative"] = (s => s with { PrevHistogram = 0.2m, Histogram = -0.3m }, AlertRule.HistogramTurnsNegative, AlertKind.Bearish, 2, []),
        ["upper band"] = (s => s with { UpperBand = 100m }, AlertRule.TouchUpperBand, AlertKind.Warning, 3, [100m]),
        ["lower band"] = (s => s with { LowerBand = 100m }, AlertRule.TouchLowerBand, AlertKind.Bullish, 3, [100m]),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    /// <req>REQ-TA-3</req>
    [Fact]
    public void REQ_TA_3_neutral_day_has_no_alerts()
    {
        Assert.Empty(AlertEngine.Evaluate(Neutral));
    }

    /// <req>REQ-TA-3</req>
    [Theory]
    [MemberData(nameof(CaseNames))]
    public void REQ_TA_3_each_rule_fires_alone_with_date_and_reason(string name)
    {
        var c = Cases[name];

        var alert = Assert.Single(AlertEngine.Evaluate(c.Change(Neutral)));

        Assert.Equal(c.Rule, alert.Rule);
        Assert.Equal(c.Kind, alert.Kind);
        Assert.Equal(c.Priority, alert.Priority);
        Assert.Equal(c.Args, alert.Args);
        Assert.Equal(Neutral.Date, alert.Date);
    }

    /// <req>REQ-TA-3</req>
    [Fact]
    public void REQ_TA_3_every_rule_has_a_test_case()
    {
        Assert.Equal(Enum.GetValues<AlertRule>().Order(), Cases.Values.Select(c => c.Rule).Distinct().Order());
    }

    /// <req>REQ-TA-3</req>
    [Fact]
    public void REQ_TA_3_cross_needs_a_change_of_side_not_just_being_above()
    {
        // MA5 above MA20 on both days: alignment state, not a cross.
        var s = Neutral with { PrevMa5 = 101m, Ma5 = 102m };

        Assert.DoesNotContain(AlertEngine.Evaluate(s), a => a.Rule == AlertRule.MaGoldenCross);
    }

    /// <req>REQ-TA-3</req>
    [Fact]
    public void REQ_TA_3_missing_values_never_throw_or_fire()
    {
        var empty = new IndicatorSnapshot { Date = Neutral.Date, Close = 100m };

        Assert.Empty(AlertEngine.Evaluate(empty));
    }

    /// <req>REQ-TA-3</req>
    [Fact]
    public void REQ_TA_3_thresholds_are_configurable()
    {
        var s = Neutral with { Rsi = 75m };

        Assert.Empty(AlertEngine.Evaluate(s, new AlertOptions { RsiOverbought = 80m }));
    }

    /// <req>REQ-TA-3</req>
    [Fact]
    public void REQ_TA_3_reference_series_latest_day()
    {
        var set = IndicatorCalculator.Calculate(PriceSeries.From(ReferencePrices()));

        var rules = AlertEngine.EvaluateLatest(set).Select(a => a.Rule).ToList();

        // Index 59: MA5 127.83 > MA10 124.37 > MA20 117.06; K 85.1 and D 84.8 > 80; RSI 70.8 > 70.
        Assert.Contains(AlertRule.MaBullishAlignment, rules);
        Assert.Contains(AlertRule.KdOverbought, rules);
        Assert.Contains(AlertRule.RsiOverbought, rules);
        Assert.DoesNotContain(AlertRule.TouchUpperBand, rules); // close 129.14 < upper 133.36
    }

    /// <req>REQ-TA-3</req>
    [Fact]
    public void REQ_TA_3_history_is_dated_and_ordered()
    {
        var set = IndicatorCalculator.Calculate(PriceSeries.From(ReferencePrices()));

        var history = AlertEngine.EvaluateHistory(set);

        Assert.NotEmpty(history);
        Assert.Equal(history.Select(a => a.Date).Order(), history.Select(a => a.Date));
        Assert.All(history, a => Assert.InRange(a.Date, set.Series.Dates[1], set.Series.Dates[^1]));
    }

    /// <req>REQ-TA-3</req>
    [Fact]
    public void Snapshot_uses_previous_20_days_for_support_resistance_and_volume()
    {
        var prices = Enumerable.Range(0, 21).Select(i => new DailyPrice(
            "2330", new DateOnly(2026, 11, 1).AddDays(i), null, 100m + i, 90m + i, 95m + i, i == 20 ? 3000 : 1000, null, "t"));
        var set = IndicatorCalculator.Calculate(PriceSeries.From(prices));

        var s = IndicatorSnapshot.At(set, 20);

        Assert.Equal(119m, s.Resistance); // max high of days 0..19
        Assert.Equal(90m, s.Support);     // min low of days 0..19
        Assert.Equal(3m, s.VolumeRatio);
        Assert.Null(IndicatorSnapshot.At(set, 19).Resistance);
    }

    internal static IEnumerable<DailyPrice> ReferencePrices() =>
        IndicatorReferenceTests.Close.Select((c, i) => new DailyPrice(
            "2330", new DateOnly(2026, 1, 1).AddDays(i), c, IndicatorReferenceTests.High[i], IndicatorReferenceTests.Low[i], c, 1000 + (i * 10), null, "test"));
}
