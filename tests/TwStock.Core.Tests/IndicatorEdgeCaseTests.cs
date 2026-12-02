using TwStock.Core.Analysis;
using TwStock.Core.Models;

namespace TwStock.Core.Tests;

/// <summary>Hand-calculated small cases and edge cases (REQ-TA-1, REQ-TA-2, REQ-TA-5).</summary>
public class IndicatorEdgeCaseTests
{
    /// <req>REQ-TA-5</req>
    [Fact]
    public void REQ_TA_5_sma_by_hand()
    {
        Assert.Equal([null, null, 2m, 3m, 4m], Indicators.Sma([1m, 2m, 3m, 4m, 5m], 3));
    }

    /// <req>REQ-TA-5</req>
    [Fact]
    public void REQ_TA_5_ema_by_hand()
    {
        // Seed = (1+2+3)/3 = 2; multiplier = 2/(3+1) = 0.5; then (4−2)×0.5+2 = 3, (5−3)×0.5+3 = 4.
        Assert.Equal([null, null, 2m, 3m, 4m], Indicators.Ema(new decimal[] { 1m, 2m, 3m, 4m, 5m }, 3));
    }

    /// <req>REQ-TA-5</req>
    [Fact]
    public void REQ_TA_5_ema_skips_nulls_without_advancing()
    {
        Assert.Equal([null, null, null, 2m, 3m], Indicators.Ema(new decimal?[] { null, 1m, 2m, 3m, 4m }, 3));
    }

    /// <req>REQ-TA-5</req>
    [Fact]
    public void REQ_TA_5_rsi_by_hand()
    {
        // Changes: +1, −1, +1. Period 2.
        // Index 2: avgGain = (1+0)/2 = 0.5, avgLoss = (0+1)/2 = 0.5 → 50.
        // Wilder index 3: avgGain = (0.5×1 + 1)/2 = 0.75, avgLoss = (0.5×1 + 0)/2 = 0.25 → RS 3 → 75.
        // Simple index 3: last two changes −1, +1 → 50.
        decimal[] closes = [1m, 2m, 1m, 2m];

        Assert.Equal([null, null, 50m, 75m], Indicators.Rsi(closes, 2, RsiMethod.Wilder));
        Assert.Equal([null, null, 50m, 50m], Indicators.Rsi(closes, 2, RsiMethod.Simple));
    }

    /// <summary>
    /// Regression found by a property test. Two losses of 0.01 leave the window, then nothing moves.
    /// Updating a running average by (new − old) / period left a rounding residue, so the flat window read 0, not 50.
    /// </summary>
    /// <req>REQ-TA-1</req>
    [Fact]
    public void REQ_TA_1_simple_rsi_of_a_flat_window_after_losses_is_50()
    {
        decimal[] closes = [1.02m, 1.01m, 1.00m, 1.00m, 1.00m, 1.00m, 1.00m, 1.00m, 1.00m];

        var rsi = Indicators.Rsi(closes, 6, RsiMethod.Simple);

        Assert.Equal(0m, rsi[6]);
        Assert.Equal(50m, rsi[8]);
    }

    /// <req>REQ-TA-1</req>
    [Theory]
    [InlineData(new[] { 1.0, 2.0, 3.0, 4.0 }, 100.0)] // only gains
    [InlineData(new[] { 4.0, 3.0, 2.0, 1.0 }, 0.0)]   // only losses
    [InlineData(new[] { 5.0, 5.0, 5.0, 5.0 }, 50.0)]  // no movement
    public void REQ_TA_1_rsi_extremes(double[] closes, double expected)
    {
        var rsi = Indicators.Rsi(closes.Select(c => (decimal)c).ToArray(), 3);

        Assert.Equal((decimal)expected, rsi[3]);
    }

    /// <req>REQ-TA-5</req>
    [Fact]
    public void REQ_TA_5_kd_by_hand()
    {
        // Period 3: H3 = 12, L3 = 8, RSV = (11−8)/(12−8)×100 = 75.
        // K = 50×2/3 + 75/3 = 58.3333…; D = 50×2/3 + K/3 = 52.7777….
        var kd = Indicators.Kd([10m, 11m, 12m], [8m, 9m, 10m], [9m, 10m, 11m], period: 3);

        Assert.Null(kd.K[1]);
        IndicatorReferenceTests.Near(58.333333, kd.K[2]);
        IndicatorReferenceTests.Near(52.777778, kd.D[2]);
    }

    /// <req>REQ-TA-1</req>
    [Fact]
    public void REQ_TA_1_kd_rsv_is_50_when_range_is_zero()
    {
        var kd = Indicators.Kd([5m, 5m, 5m], [5m, 5m, 5m], [5m, 5m, 5m], period: 3);

        Assert.Equal(50m, kd.K[2]);
        Assert.Equal(50m, kd.D[2]);
    }

    /// <req>REQ-TA-5</req>
    [Fact]
    public void REQ_TA_5_bollinger_by_hand()
    {
        // Mean 2; population std = sqrt((1+0+1)/3) = 0.816497; bands = 2 ± 1.632993.
        var bb = Indicators.Bollinger([1m, 2m, 3m], period: 3);

        Assert.Equal(2m, bb.Middle[2]);
        IndicatorReferenceTests.Near(3.632993, bb.Upper[2]);
        IndicatorReferenceTests.Near(0.367007, bb.Lower[2]);
    }

    /// <req>REQ-TA-1</req>
    [Fact]
    public void REQ_TA_1_macd_of_constant_series_is_zero()
    {
        var macd = Indicators.Macd(Enumerable.Repeat(50m, 40).ToArray());

        Assert.Equal(0m, macd.Dif[39]);
        Assert.Equal(0m, macd.Signal[39]);
        Assert.Equal(0m, macd.Histogram[39]);
    }

    /// <req>REQ-TA-2</req>
    [Fact]
    public void REQ_TA_2_short_series_yields_nulls_and_lists_minimums()
    {
        var prices = Enumerable.Range(0, 10)
            .Select(i => new DailyPrice("0050", new DateOnly(2026, 11, 2).AddDays(i), 100m, 101m, 99m, 100m + i, 1000, null, "test"));

        var set = IndicatorCalculator.Calculate(PriceSeries.From(prices));

        Assert.All(set.Ma20, Assert.Null);
        Assert.All(set.Macd.Dif, Assert.Null);
        Assert.NotNull(set.Ma5[9]);
        Assert.NotNull(set.Kd.K[9]);
        Assert.Contains(new InsufficientData("MA20", 20, 10), set.Insufficient);
        Assert.Contains(new InsufficientData("MA60", 60, 10), set.Insufficient);
        Assert.Contains(new InsufficientData("RSI14", 15, 10), set.Insufficient);
        Assert.Contains(new InsufficientData("MACD12,26,9", 34, 10), set.Insufficient);
        Assert.Contains(new InsufficientData("BB20", 20, 10), set.Insufficient);
        Assert.DoesNotContain(set.Insufficient, x => x.Indicator is "MA5" or "MA10" or "KD9");
    }

    /// <req>REQ-TA-2</req>
    [Fact]
    public void REQ_TA_2_empty_series_is_all_insufficient_and_does_not_throw()
    {
        var set = IndicatorCalculator.Calculate(PriceSeries.From([]));

        Assert.Equal(0, set.Series.Count);
        Assert.Equal(IndicatorCalculator.MinimumPoints.Count, set.Insufficient.Count);
    }

    /// <req>REQ-TA-1</req>
    [Fact]
    public void Price_series_sorts_drops_missing_closes_and_fills_high_low()
    {
        var d = new DateOnly(2026, 12, 1);
        var series = PriceSeries.From(
        [
            new DailyPrice("2330", d.AddDays(2), null, null, null, 12m, 3, null, "t"),
            new DailyPrice("2330", d, null, 11m, 9m, 10m, 1, null, "t"),
            new DailyPrice("2330", d.AddDays(1), null, null, null, null, 2, null, "t"),
        ]);

        Assert.Equal([d, d.AddDays(2)], series.Dates);
        Assert.Equal([10m, 12m], series.Closes);
        Assert.Equal([11m, 12m], series.Highs);
        Assert.Equal([9m, 12m], series.Lows);
    }

    /// <req>REQ-TA-1</req>
    [Fact]
    public void Invalid_arguments_throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Indicators.Sma([1m], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Indicators.Macd([1m], fast: 26, slow: 12));
        Assert.Throws<ArgumentException>(() => Indicators.Kd([1m], [1m, 2m], [1m]));
    }
}
