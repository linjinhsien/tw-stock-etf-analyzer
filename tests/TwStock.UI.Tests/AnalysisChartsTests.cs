using TwStock.Core.Analysis;
using TwStock.Core.Models;
using TwStock.UI.Components;

namespace TwStock.UI.Tests;

/// <summary>Chart and table builders of the analysis page (REQ-TA-7, REQ-TA-8).</summary>
public class AnalysisChartsTests
{
    internal static IndicatorSet Sample(int days)
    {
        var start = new DateOnly(2026, 6, 1);
        var prices = Enumerable.Range(0, days).Select(i =>
        {
            var close = 100m + (i % 9) - (i % 4) + i / 5m;
            return new DailyPrice("2330", start.AddDays(i), close - 1, close + 2, close - 2, close, 1000 + i, 1m, "Test");
        });
        return IndicatorCalculator.Calculate(PriceSeries.From(prices));
    }

    /// <req>REQ-TA-7</req>
    [Fact]
    public void REQ_TA_7_price_chart_has_close_four_moving_averages_and_three_bands_with_support_and_resistance()
    {
        var set = Sample(80);
        var spec = AnalysisCharts.Price(set, IndicatorSnapshot.At(set, 79));
        Assert.Equal(8, spec.Series.Count);
        Assert.Equal(80, spec.Labels.Count);
        Assert.Equal("2026/06/01", spec.Labels[0]);
        Assert.All(spec.Series, s => Assert.Equal(80, s.Values.Count));
        Assert.Equal(2, spec.Lines!.Count);
    }

    /// <req>REQ-TA-7</req>
    [Fact]
    public void REQ_TA_7_missing_indicator_values_stay_null_so_the_chart_shows_gaps()
    {
        var spec = AnalysisCharts.Price(Sample(80), null);
        var ma60 = spec.Series.Single(s => s.Name == "MA60");
        Assert.Null(ma60.Values[58]);
        Assert.NotNull(ma60.Values[59]);
        Assert.Empty(spec.Lines!);
    }

    /// <req>REQ-TA-7</req>
    [Fact]
    public void REQ_TA_7_kd_chart_has_80_and_20_levels_and_macd_histogram_is_a_bar()
    {
        var set = Sample(80);
        var kd = AnalysisCharts.Kd(set);
        Assert.Equal(["K", "D"], kd.Series.Select(s => s.Name));
        Assert.Equal([80d, 20d], kd.Lines!.Select(l => l.Value));
        var macd = AnalysisCharts.Macd(set);
        Assert.Equal(["line", "line", "bar"], macd.Series.Select(s => s.Kind));
    }

    /// <req>REQ-TA-8</req>
    [Fact]
    public void REQ_TA_8_table_rows_are_newest_first_and_match_the_indicators()
    {
        var set = Sample(80);
        var rows = AnalysisCharts.Rows(set);
        Assert.Equal(80, rows.Count);
        Assert.Equal(set.Series.Dates[^1], rows[0].Date);
        Assert.Equal(set.Series.Dates[0], rows[^1].Date);
        Assert.Equal(set.Ma20[^1], rows[0].Ma20);
        Assert.Equal(set.Kd.K[^1], rows[0].K);
    }
}
