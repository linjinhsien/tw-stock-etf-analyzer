using TwStock.Core.Analysis;
using TwStock.Core.Models;

namespace TwStock.Core.Tests;

/// <summary>
/// Fixed reference values (REQ-TA-5). Expected numbers were produced by an independent PowerShell
/// implementation in double precision (formulas from docs/design.md §7), not by this C# code.
/// </summary>
public class IndicatorReferenceTests
{
    private const decimal Tolerance = 0.0001m;

    internal static readonly decimal[] Close =
    [
        102.00m, 102.07m, 102.60m, 107.26m, 109.87m, 108.14m, 108.65m, 111.89m, 111.10m, 107.54m,
        107.74m, 108.88m, 105.37m, 101.70m, 102.57m, 102.54m, 98.59m, 97.17m, 99.85m, 99.92m,
        97.63m, 99.65m, 103.97m, 104.32m, 104.17m, 108.66m, 112.77m, 112.37m, 113.28m, 117.87m,
        119.49m, 117.29m, 118.02m, 120.73m, 118.92m, 115.28m, 115.77m, 116.34m, 112.31m, 109.20m,
        110.53m, 110.14m, 106.35m, 105.96m, 109.05m, 108.91m, 107.21m, 110.20m, 114.50m, 114.57m,
        115.00m, 119.91m, 123.37m, 122.53m, 123.79m, 128.12m, 128.68m, 126.13m, 127.07m, 129.14m,
    ];

    internal static readonly decimal[] High =
    [
        103.20m, 103.69m, 104.25m, 108.53m, 111.45m, 109.82m, 109.99m, 113.42m, 112.79m, 108.95m,
        109.21m, 110.58m, 106.84m, 103.11m, 104.27m, 104.07m, 99.93m, 98.85m, 101.43m, 101.19m,
        99.29m, 101.27m, 105.17m, 105.94m, 105.82m, 109.93m, 114.35m, 114.05m, 114.62m, 119.40m,
        121.18m, 118.69m, 119.50m, 122.43m, 120.38m, 116.69m, 117.47m, 117.86m, 113.66m, 110.88m,
        112.10m, 111.42m, 108.01m, 107.58m, 110.26m, 110.54m, 108.86m, 111.46m, 116.08m, 116.25m,
        116.33m, 121.45m, 125.06m, 123.93m, 125.27m, 129.82m, 130.14m, 127.55m, 128.77m, 130.66m,
    ];

    internal static readonly decimal[] Low =
    [
        100.50m, 100.75m, 101.33m, 105.76m, 108.51m, 106.93m, 107.17m, 110.49m, 109.94m, 106.08m,
        106.30m, 107.78m, 103.93m, 100.24m, 101.42m, 101.14m, 97.11m, 95.96m, 98.49m, 98.42m,
        96.37m, 98.33m, 102.47m, 103.01m, 102.90m, 107.16m, 111.41m, 111.15m, 111.79m, 116.47m,
        118.33m, 115.82m, 116.59m, 119.62m, 117.48m, 113.82m, 114.62m, 114.93m, 110.83m, 107.99m,
        109.16m, 108.65m, 105.09m, 104.64m, 107.55m, 107.60m, 105.94m, 108.70m, 113.14m, 113.35m,
        113.51m, 118.51m, 122.20m, 121.06m, 122.36m, 127.01m, 127.24m, 124.67m, 125.92m, 127.73m,
    ];

    /// <req>REQ-TA-1</req>
    /// <req>REQ-TA-5</req>
    [Theory]
    [InlineData(40, 112.830000, 115.439000, 112.547000)]
    [InlineData(59, 127.828000, 124.374000, 117.058000)]
    public void REQ_TA_5_moving_averages_match_reference(int index, double ma5, double ma10, double ma20)
    {
        Near(ma5, Indicators.Sma(Close, 5)[index]);
        Near(ma10, Indicators.Sma(Close, 10)[index]);
        Near(ma20, Indicators.Sma(Close, 20)[index]);
    }

    /// <req>REQ-TA-5</req>
    [Fact]
    public void REQ_TA_5_ma60_matches_reference()
    {
        var ma60 = Indicators.Sma(Close, 60);

        Assert.Null(ma60[58]);
        Near(111.244167, ma60[59]);
    }

    /// <req>REQ-TA-5</req>
    [Theory]
    [InlineData(40, 49.690779, 46.019900)]
    [InlineData(59, 70.798460, 83.262085)]
    public void REQ_TA_5_rsi_matches_reference(int index, double wilder, double simple)
    {
        Near(wilder, Indicators.Rsi(Close, 14, RsiMethod.Wilder)[index]);
        Near(simple, Indicators.Rsi(Close, 14, RsiMethod.Simple)[index]);
    }

    /// <req>REQ-TA-5</req>
    [Theory]
    [InlineData(40, 23.633582, 37.699982)]
    [InlineData(59, 85.114340, 84.755964)]
    public void REQ_TA_5_kd_matches_reference(int index, double k, double d)
    {
        var kd = Indicators.Kd(High, Low, Close);

        Near(k, kd.K[index]);
        Near(d, kd.D[index]);
    }

    /// <req>REQ-TA-5</req>
    [Theory]
    [InlineData(40, 1.704028, 2.386828, -0.682799)]
    [InlineData(59, 4.656197, 3.409269, 1.246927)]
    public void REQ_TA_5_macd_matches_reference(int index, double dif, double signal, double histogram)
    {
        var macd = Indicators.Macd(Close);

        Near(dif, macd.Dif[index]);
        Near(signal, macd.Signal[index]);
        Near(histogram, macd.Histogram[index]);
    }

    /// <req>REQ-TA-5</req>
    [Theory]
    [InlineData(40, 124.188469, 112.547000, 100.905531)]
    [InlineData(59, 133.361344, 117.058000, 100.754656)]
    public void REQ_TA_5_bollinger_matches_reference(int index, double upper, double middle, double lower)
    {
        var bb = Indicators.Bollinger(Close);

        Near(upper, bb.Upper[index]);
        Near(middle, bb.Middle[index]);
        Near(lower, bb.Lower[index]);
    }

    /// <req>REQ-TA-2</req>
    [Fact]
    public void REQ_TA_2_first_values_appear_exactly_when_enough_data_exists()
    {
        var macd = Indicators.Macd(Close);
        var kd = Indicators.Kd(High, Low, Close);

        Assert.Equal(4, FirstIndex(Indicators.Sma(Close, 5)));
        Assert.Equal(14, FirstIndex(Indicators.Rsi(Close, 14)));
        Assert.Equal(8, FirstIndex(kd.K));
        Assert.Equal(8, FirstIndex(kd.D));
        Assert.Equal(25, FirstIndex(macd.Dif));
        Assert.Equal(33, FirstIndex(macd.Signal));
        Assert.Equal(33, FirstIndex(macd.Histogram));
        Assert.Equal(19, FirstIndex(Indicators.Bollinger(Close).Upper));
    }

    /// <req>REQ-TA-1</req>
    [Fact]
    public void REQ_TA_1_calculator_returns_all_indicators_aligned_with_the_series()
    {
        var prices = Close.Select((c, i) => new DailyPrice("2330", new DateOnly(2026, 1, 1).AddDays(i), c, High[i], Low[i], c, 1000, null, "test"));
        var set = IndicatorCalculator.Calculate(PriceSeries.From(prices));

        Assert.Equal(60, set.Series.Count);
        Assert.All(
            new[] { set.Ma5, set.Ma10, set.Ma20, set.Ma60, set.Rsi14, set.Kd.K, set.Kd.D, set.Macd.Dif, set.Macd.Signal, set.Macd.Histogram, set.Bollinger.Upper, set.Bollinger.Middle, set.Bollinger.Lower },
            a => Assert.Equal(60, a.Length));
        Assert.Empty(set.Insufficient);
        Near(70.798460, set.Rsi14[59]); // default RSI method is Wilder
    }

    internal static void Near(double expected, decimal? actual)
    {
        Assert.NotNull(actual);
        var diff = Math.Abs((decimal)expected - actual!.Value);
        Assert.True(diff <= Tolerance, $"Expected {expected}, got {actual} (diff {diff}).");
    }

    private static int FirstIndex(decimal?[] values) => Array.FindIndex(values, v => v is not null);
}
