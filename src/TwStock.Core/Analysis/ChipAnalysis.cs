using TwStock.Core.Models;

namespace TwStock.Core.Analysis;

public enum ChipBias
{
    NoData,
    Bearish,
    Neutral,
    Bullish,
}

/// <summary>Chip-flow rules (REQ-CHP-2). The UI shows the text from resource key <c>Chip_{Rule}</c>.</summary>
public enum ChipRule
{
    Total5DayBuy,
    Total5DaySell,
    Total20DayBuy,
    Total20DaySell,
    ForeignBuyStreak,
    ForeignSellStreak,
    TrustBuyStreak,
    TrustSellStreak,
}

/// <summary><see cref="Value"/> is shares for totals and days for streaks. <see cref="Weight"/> is +1 or −1.</summary>
public sealed record ChipReason(ChipRule Rule, long Value, int Weight);

public sealed record ChipRating(ChipBias Bias, int Score, int Days, IReadOnlyList<ChipReason> Reasons);

/// <summary>
/// Summarizes institutional flows (REQ-CHP-2). Each rule adds +1 or −1; score ≥ 2 is bullish, ≤ −2 bearish, otherwise neutral.
/// </summary>
public static class ChipAnalysis
{
    public const int ShortWindow = 5;
    public const int LongWindow = 20;

    /// <summary>The 20-day total is used only with at least this many days, so it is not a copy of the 5-day total.</summary>
    public const int MinDaysForLongWindow = 10;

    public const int StreakThreshold = 3;

    public static ChipRating Rate(IEnumerable<InstitutionalFlow> flows)
    {
        ArgumentNullException.ThrowIfNull(flows);

        var days = flows.GroupBy(f => f.Date).Select(g => g.Last()).OrderBy(f => f.Date).ToList();
        if (days.Count == 0)
        {
            return new ChipRating(ChipBias.NoData, 0, 0, []);
        }

        var reasons = new List<ChipReason>();

        var total5 = days.TakeLast(ShortWindow).Sum(f => f.TotalNet);
        AddSigned(reasons, total5, ChipRule.Total5DayBuy, ChipRule.Total5DaySell);

        if (days.Count >= MinDaysForLongWindow)
        {
            var total20 = days.TakeLast(LongWindow).Sum(f => f.TotalNet);
            AddSigned(reasons, total20, ChipRule.Total20DayBuy, ChipRule.Total20DaySell);
        }

        AddStreak(reasons, days.Select(f => f.ForeignNet).ToList(), ChipRule.ForeignBuyStreak, ChipRule.ForeignSellStreak);
        AddStreak(reasons, days.Select(f => f.InvestmentTrustNet).ToList(), ChipRule.TrustBuyStreak, ChipRule.TrustSellStreak);

        var score = reasons.Sum(r => r.Weight);
        var bias = score >= 2 ? ChipBias.Bullish : score <= -2 ? ChipBias.Bearish : ChipBias.Neutral;
        return new ChipRating(bias, score, days.Count, reasons);
    }

    /// <summary>Consecutive days, ending with the latest, on which <paramref name="values"/> had the same sign (0 breaks a streak).</summary>
    public static int Streak(IReadOnlyList<long> values, out int sign)
    {
        ArgumentNullException.ThrowIfNull(values);
        sign = values.Count == 0 ? 0 : Math.Sign(values[^1]);
        if (sign == 0)
        {
            return 0;
        }

        var count = 0;
        for (var i = values.Count - 1; i >= 0 && Math.Sign(values[i]) == sign; i--)
        {
            count++;
        }

        return count;
    }

    private static void AddSigned(List<ChipReason> reasons, long value, ChipRule buy, ChipRule sell)
    {
        if (value > 0)
        {
            reasons.Add(new ChipReason(buy, value, +1));
        }
        else if (value < 0)
        {
            reasons.Add(new ChipReason(sell, value, -1));
        }
    }

    private static void AddStreak(List<ChipReason> reasons, IReadOnlyList<long> values, ChipRule buy, ChipRule sell)
    {
        var length = Streak(values, out var sign);
        if (length < StreakThreshold)
        {
            return;
        }

        reasons.Add(sign > 0 ? new ChipReason(buy, length, +1) : new ChipReason(sell, length, -1));
    }
}
