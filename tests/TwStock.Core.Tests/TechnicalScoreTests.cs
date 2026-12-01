using TwStock.Core.Analysis;

namespace TwStock.Core.Tests;

public class TechnicalScoreTests
{
    private static readonly IndicatorSnapshot Neutral = AlertEngineTests.Neutral;

    /// <req>REQ-TA-6</req>
    [Fact]
    public void REQ_TA_6_neutral_day_scores_45_with_rule_breakdown()
    {
        var result = TechnicalScore.Calculate(Neutral);

        // Trend 0 (close = MA20), RSI 20 (50 is "strong"), KD 5 (not extreme), MACD 0, Bollinger 20 (%B = 0.5).
        Assert.Equal(45, result.Total);
        Assert.Equal([0, 20, 5, 0, 20], result.Parts.Select(p => p.Points));
        Assert.Equal(Enum.GetValues<ScoreComponent>(), result.Parts.Select(p => p.Component));
        Assert.All(result.Parts, p => Assert.NotEmpty(p.Checks));
    }

    /// <req>REQ-TA-6</req>
    [Fact]
    public void REQ_TA_6_all_bullish_scores_100()
    {
        var s = Neutral with
        {
            Close = 106m,
            Ma5 = 104m, Ma10 = 103m, Ma20 = 102m, PrevMa5 = 103m,
            Rsi = 60m,
            K = 60m, D = 55m, PrevK = 50m, PrevD = 52m,
            Dif = 1m, Histogram = 0.5m, PrevHistogram = 0.2m,
            UpperBand = 110m, LowerBand = 90m, // %B = 0.8
        };

        var result = TechnicalScore.Calculate(s);

        Assert.Equal(100, result.Total);
        Assert.All(result.Parts, p => Assert.Equal(ScorePart.MaxPoints, p.Points));
    }

    /// <req>REQ-TA-6</req>
    [Fact]
    public void REQ_TA_6_all_bearish_scores_9()
    {
        var s = Neutral with
        {
            Close = 91m,
            Ma5 = 96m, Ma10 = 97m, Ma20 = 98m, PrevMa5 = 97m,
            Rsi = 20m,
            K = 10m, D = 15m, PrevK = 12m, PrevD = 16m,
            Dif = -1m, Histogram = -0.5m, PrevHistogram = -0.2m,
            UpperBand = 110m, LowerBand = 90m, // %B = 0.05
        };

        var result = TechnicalScore.Calculate(s);

        Assert.Equal(9, result.Total); // RSI oversold 4 + Bollinger near lower 5
        Assert.Equal([0, 4, 0, 0, 5], result.Parts.Select(p => p.Points));
    }

    /// <req>REQ-TA-6</req>
    [Fact]
    public void REQ_TA_6_missing_data_gives_neutral_points_and_says_so()
    {
        var result = TechnicalScore.Calculate(new IndicatorSnapshot { Date = Neutral.Date, Close = 100m });

        Assert.Equal(50, result.Total);
        Assert.All(result.Parts, p =>
        {
            Assert.Equal(TechnicalScore.NeutralPoints, p.Points);
            Assert.Equal(ScoreRule.InsufficientData, Assert.Single(p.Checks).Rule);
        });
    }

    /// <req>REQ-TA-6</req>
    [Fact]
    public void REQ_TA_6_exactly_one_rsi_band_applies_for_every_value()
    {
        for (var rsi = 0m; rsi <= 100m; rsi += 0.5m)
        {
            var part = TechnicalScore.Calculate(Neutral with { Rsi = rsi }).Parts.Single(p => p.Component == ScoreComponent.Rsi);
            Assert.Single(part.Checks, c => c.Met);
        }
    }

    /// <req>REQ-TA-6</req>
    [Fact]
    public void REQ_TA_6_exactly_one_bollinger_band_applies_for_every_price()
    {
        for (var close = 80m; close <= 120m; close += 0.25m)
        {
            var part = TechnicalScore.Calculate(Neutral with { Close = close }).Parts.Single(p => p.Component == ScoreComponent.Bollinger);
            Assert.Single(part.Checks, c => c.Met);
        }
    }

    /// <req>REQ-TA-6</req>
    [Fact]
    public void REQ_TA_6_total_stays_within_0_and_100()
    {
        var set = IndicatorCalculator.Calculate(PriceSeries.From(AlertEngineTests.ReferencePrices()));

        for (var i = 0; i < set.Series.Count; i++)
        {
            var result = TechnicalScore.Calculate(IndicatorSnapshot.At(set, i));
            Assert.InRange(result.Total, 0, 100);
            Assert.Equal(result.Total, result.Parts.Sum(p => p.Points));
        }
    }
}
