namespace TwStock.Core.Analysis;

/// <summary>How RSI averages gains and losses.</summary>
public enum RsiMethod
{
    /// <summary>Wilder smoothing: first average is simple, then avg = (prev × (n − 1) + current) / n. Common in charting software.</summary>
    Wilder,

    /// <summary>Simple average of the last n changes (Cutler). This is what the HTML prototype used.</summary>
    Simple,
}

public sealed record KdResult(decimal?[] K, decimal?[] D);

/// <summary>DIF = EMA(fast) − EMA(slow); Signal = EMA(DIF); Histogram = DIF − Signal (Taiwan OSC convention, not ×2).</summary>
public sealed record MacdResult(decimal?[] Dif, decimal?[] Signal, decimal?[] Histogram);

public sealed record BollingerResult(decimal?[] Upper, decimal?[] Middle, decimal?[] Lower);

/// <summary>
/// Technical indicators (REQ-TA-1). Every function returns an array the same length as its input;
/// positions without enough history are null (REQ-TA-2). Inputs must not contain nulls; see <see cref="PriceSeries"/>.
/// </summary>
public static class Indicators
{
    /// <summary>Simple moving average. First value at index <c>period − 1</c>.</summary>
    public static decimal?[] Sma(IReadOnlyList<decimal> values, int period)
    {
        ArgumentNullException.ThrowIfNull(values);
        RequirePositive(period);

        var result = new decimal?[values.Count];
        decimal sum = 0;
        for (var i = 0; i < values.Count; i++)
        {
            sum += values[i];
            if (i >= period)
            {
                sum -= values[i - period];
            }

            if (i >= period - 1)
            {
                result[i] = sum / period;
            }
        }

        return result;
    }

    /// <summary>
    /// Exponential moving average with multiplier 2 / (period + 1), seeded with the SMA of the first
    /// <paramref name="period"/> non-null values. Null inputs stay null and do not advance the EMA.
    /// </summary>
    public static decimal?[] Ema(IReadOnlyList<decimal?> values, int period)
    {
        ArgumentNullException.ThrowIfNull(values);
        RequirePositive(period);

        var result = new decimal?[values.Count];
        var multiplier = 2m / (period + 1);
        decimal seedSum = 0;
        decimal ema = 0;
        var seen = 0;

        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] is not { } v)
            {
                continue;
            }

            seen++;
            if (seen < period)
            {
                seedSum += v;
            }
            else if (seen == period)
            {
                ema = (seedSum + v) / period;
                result[i] = ema;
            }
            else
            {
                ema = ((v - ema) * multiplier) + ema;
                result[i] = ema;
            }
        }

        return result;
    }

    public static decimal?[] Ema(IReadOnlyList<decimal> values, int period) =>
        Ema(values.Select(v => (decimal?)v).ToList(), period);

    /// <summary>
    /// RSI. First value at index <paramref name="period"/> (needs period + 1 prices).
    /// No losses gives 100, no gains gives 0, and no movement at all gives 50.
    /// </summary>
    public static decimal?[] Rsi(IReadOnlyList<decimal> closes, int period = 14, RsiMethod method = RsiMethod.Wilder)
    {
        ArgumentNullException.ThrowIfNull(closes);
        RequirePositive(period);

        var result = new decimal?[closes.Count];
        if (closes.Count <= period)
        {
            return result;
        }

        var gains = new decimal[closes.Count];
        var losses = new decimal[closes.Count];
        for (var i = 1; i < closes.Count; i++)
        {
            var change = closes[i] - closes[i - 1];
            gains[i] = change > 0 ? change : 0;
            losses[i] = change < 0 ? -change : 0;
        }

        // The simple method keeps window sums, not running averages. Dividing by the period on every step
        // leaves a rounding residue in decimal (a flat window then reads as 0 or 100, not 50).
        decimal sumGain = 0, sumLoss = 0;
        for (var i = 1; i <= period; i++)
        {
            sumGain += gains[i];
            sumLoss += losses[i];
        }

        var avgGain = sumGain / period;
        var avgLoss = sumLoss / period;
        result[period] = ToRsi(avgGain, avgLoss);

        for (var i = period + 1; i < closes.Count; i++)
        {
            if (method == RsiMethod.Wilder)
            {
                avgGain = ((avgGain * (period - 1)) + gains[i]) / period;
                avgLoss = ((avgLoss * (period - 1)) + losses[i]) / period;
            }
            else
            {
                sumGain += gains[i] - gains[i - period];
                sumLoss += losses[i] - losses[i - period];
                avgGain = sumGain / period;
                avgLoss = sumLoss / period;
            }

            result[i] = ToRsi(avgGain, avgLoss);
        }

        return result;
    }

    /// <summary>
    /// Stochastic KD as used in Taiwan: RSV = (C − Ln) / (Hn − Ln) × 100 (50 when Hn = Ln);
    /// K = K₋₁ × (kSmooth − 1)/kSmooth + RSV / kSmooth; D likewise from K; K and D start at 50.
    /// First value at index <c>period − 1</c>.
    /// </summary>
    public static KdResult Kd(
        IReadOnlyList<decimal> highs,
        IReadOnlyList<decimal> lows,
        IReadOnlyList<decimal> closes,
        int period = 9,
        int kSmooth = 3,
        int dSmooth = 3)
    {
        ArgumentNullException.ThrowIfNull(highs);
        ArgumentNullException.ThrowIfNull(lows);
        ArgumentNullException.ThrowIfNull(closes);
        RequirePositive(period);
        RequirePositive(kSmooth);
        RequirePositive(dSmooth);
        if (highs.Count != closes.Count || lows.Count != closes.Count)
        {
            throw new ArgumentException("Highs, lows and closes must have the same length.");
        }

        var k = new decimal?[closes.Count];
        var d = new decimal?[closes.Count];
        decimal prevK = 50, prevD = 50;

        for (var i = period - 1; i < closes.Count; i++)
        {
            var highN = highs[i];
            var lowN = lows[i];
            for (var j = i - period + 1; j < i; j++)
            {
                highN = Math.Max(highN, highs[j]);
                lowN = Math.Min(lowN, lows[j]);
            }

            var rsv = highN == lowN ? 50m : (closes[i] - lowN) / (highN - lowN) * 100m;
            prevK = (prevK * (kSmooth - 1) / kSmooth) + (rsv / kSmooth);
            prevD = (prevD * (dSmooth - 1) / dSmooth) + (prevK / dSmooth);
            k[i] = prevK;
            d[i] = prevD;
        }

        return new KdResult(k, d);
    }

    /// <summary>MACD. DIF starts at index <c>slow − 1</c>; Signal and Histogram at <c>slow + signal − 2</c>.</summary>
    public static MacdResult Macd(IReadOnlyList<decimal> closes, int fast = 12, int slow = 26, int signal = 9)
    {
        ArgumentNullException.ThrowIfNull(closes);
        RequirePositive(fast);
        RequirePositive(signal);
        if (slow <= fast)
        {
            throw new ArgumentOutOfRangeException(nameof(slow), slow, "Slow period must be greater than fast period.");
        }

        var emaFast = Ema(closes, fast);
        var emaSlow = Ema(closes, slow);
        var dif = new decimal?[closes.Count];
        for (var i = 0; i < closes.Count; i++)
        {
            dif[i] = emaFast[i] - emaSlow[i]; // null if either is null
        }

        var sig = Ema(dif, signal);
        var hist = new decimal?[closes.Count];
        for (var i = 0; i < closes.Count; i++)
        {
            hist[i] = dif[i] - sig[i];
        }

        return new MacdResult(dif, sig, hist);
    }

    /// <summary>Bollinger bands: middle = SMA(period); bands = middle ± width × population standard deviation.</summary>
    public static BollingerResult Bollinger(IReadOnlyList<decimal> closes, int period = 20, decimal width = 2m)
    {
        ArgumentNullException.ThrowIfNull(closes);
        RequirePositive(period);

        var middle = Sma(closes, period);
        var upper = new decimal?[closes.Count];
        var lower = new decimal?[closes.Count];

        for (var i = period - 1; i < closes.Count; i++)
        {
            var mean = middle[i]!.Value;
            decimal sumSquares = 0;
            for (var j = i - period + 1; j <= i; j++)
            {
                var diff = closes[j] - mean;
                sumSquares += diff * diff;
            }

            var std = (decimal)Math.Sqrt((double)(sumSquares / period));
            upper[i] = mean + (width * std);
            lower[i] = mean - (width * std);
        }

        return new BollingerResult(upper, middle, lower);
    }

    private static decimal ToRsi(decimal avgGain, decimal avgLoss)
    {
        if (avgLoss == 0)
        {
            return avgGain == 0 ? 50m : 100m;
        }

        return 100m - (100m / (1m + (avgGain / avgLoss)));
    }

    private static void RequirePositive(int period)
    {
        if (period < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(period), period, "Period must be at least 1.");
        }
    }
}
