using FsCheck;
using FsCheck.Xunit;
using TwStock.Core.Analysis;

namespace TwStock.Core.Tests.Properties;

/// <summary>
/// Property-based tests for the indicators. Example-based tests pin known values (REQ-TA-5);
/// these check rules that must hold for every series (REQ-TA-1, REQ-TA-2).
/// </summary>
public class IndicatorProperties
{
    /// <req>REQ-TA-2</req>
    [Property]
    public bool Sma_has_input_length_and_is_null_until_a_full_window(int[] raw, int periodRaw)
    {
        var closes = Generators.Prices(raw);
        var period = Generators.Period(periodRaw);
        var sma = Indicators.Sma(closes, period);
        return sma.Length == closes.Length
            && sma.Select((v, i) => (v, i)).All(x => (x.i < period - 1) == (x.v is null));
    }

    /// <req>REQ-TA-1</req>
    [Property]
    public bool Sma_stays_between_the_lowest_and_highest_price_of_its_window(int[] raw, int periodRaw)
    {
        var closes = Generators.Prices(raw);
        var period = Generators.Period(periodRaw);
        var sma = Indicators.Sma(closes, period);
        for (var i = period - 1; i < closes.Length; i++)
        {
            var window = closes.Skip(i - period + 1).Take(period).ToArray();
            if (sma[i] < window.Min() || sma[i] > window.Max())
            {
                return false;
            }
        }
        return true;
    }

    /// <req>REQ-TA-1</req>
    /// <req>REQ-TA-2</req>
    [Property]
    public bool Rsi_is_always_between_0_and_100_and_starts_after_period_prices(int[] raw, int periodRaw, bool wilder)
    {
        var closes = Generators.Prices(raw);
        var period = Generators.Period(periodRaw);
        var rsi = Indicators.Rsi(closes, period, wilder ? RsiMethod.Wilder : RsiMethod.Simple);
        return rsi.Length == closes.Length
            && rsi.Take(period).All(v => v is null)
            && rsi.Skip(period).All(v => v is >= 0m and <= 100m);
    }

    /// <summary>
    /// A range check alone misses a formula that is wrong but stays in range. This compares the simple-average RSI
    /// with the definition: 100 × gains / (gains + losses) over the last <c>period</c> changes, and 50 when nothing moved.
    /// </summary>
    /// <req>REQ-TA-1</req>
    [Property]
    public bool Simple_rsi_equals_100_times_gains_over_gains_plus_losses_of_the_window(int[] raw, int periodRaw)
    {
        var closes = Generators.Prices(raw);
        var period = Generators.Period(periodRaw, 20);
        var rsi = Indicators.Rsi(closes, period, RsiMethod.Simple);
        for (var i = period; i < closes.Length; i++)
        {
            decimal gains = 0, losses = 0;
            for (var j = i - period + 1; j <= i; j++)
            {
                var change = closes[j] - closes[j - 1];
                gains += Math.Max(change, 0m);
                losses += Math.Max(-change, 0m);
            }
            var expected = gains + losses == 0 ? 50m : 100m * gains / (gains + losses);
            if (rsi[i] is not { } actual || Math.Abs(actual - expected) > 0.000001m)
            {
                return false;
            }
        }
        return true;
    }

    /// <req>REQ-TA-1</req>
    [Property]
    public bool Kd_stays_between_0_and_100_when_every_close_is_inside_its_day_range(int[] raw, int[] spreadRaw)
    {
        var closes = Generators.Prices(raw);
        var spreads = Generators.Prices(spreadRaw);
        if (closes.Length == 0 || spreads.Length == 0)
        {
            return true;
        }
        var highs = closes.Select((c, i) => c + (spreads[i % spreads.Length] / 10m)).ToArray();
        var lows = closes.Select((c, i) => Math.Max(0m, c - (spreads[(i + 1) % spreads.Length] / 10m))).ToArray();
        var kd = Indicators.Kd(highs, lows, closes);
        return kd.K.Concat(kd.D).All(v => v is null or (>= 0m and <= 100m));
    }

    /// <req>REQ-TA-1</req>
    [Property]
    public bool Bollinger_bands_are_ordered_lower_middle_upper(int[] raw, int periodRaw)
    {
        var closes = Generators.Prices(raw);
        var period = Generators.Period(periodRaw);
        var bb = Indicators.Bollinger(closes, period);
        for (var i = 0; i < closes.Length; i++)
        {
            if (bb.Middle[i] is null)
            {
                if (bb.Upper[i] is not null || bb.Lower[i] is not null)
                {
                    return false;
                }
                continue;
            }
            if (!(bb.Lower[i] <= bb.Middle[i] && bb.Middle[i] <= bb.Upper[i]))
            {
                return false;
            }
        }
        return true;
    }

    /// <req>REQ-TA-1</req>
    [Property]
    public bool Macd_histogram_equals_dif_minus_signal(int[] raw)
    {
        var closes = Generators.Prices(raw);
        var macd = Indicators.Macd(closes);
        for (var i = 0; i < closes.Length; i++)
        {
            if (macd.Dif[i] is { } dif && macd.Signal[i] is { } signal)
            {
                if (macd.Histogram[i] != dif - signal)
                {
                    return false;
                }
            }
            else if (macd.Histogram[i] is not null)
            {
                return false;
            }
        }
        return macd.Dif.Length == closes.Length;
    }

    /// <req>REQ-TA-2</req>
    [Property]
    public bool A_series_shorter_than_the_period_gives_only_empty_values(int[] raw)
    {
        var closes = Generators.Prices(raw).Take(5).ToArray();
        return Indicators.Sma(closes, 6).All(v => v is null)
            && Indicators.Rsi(closes, 14).All(v => v is null)
            && Indicators.Bollinger(closes, 20).Middle.All(v => v is null);
    }
}
