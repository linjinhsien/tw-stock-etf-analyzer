using TwStock.Core.Analysis;
using TwStock.Core.Models;

namespace TwStock.Core.Tests;

public class ChipAnalysisTests
{
    private static IEnumerable<InstitutionalFlow> Days(params (long Foreign, long Trust, long Dealer)[] rows) =>
        rows.Select((r, i) => new InstitutionalFlow("2330", new DateOnly(2026, 11, 2).AddDays(i), r.Foreign, r.Trust, r.Dealer));

    /// <req>REQ-CHP-2</req>
    [Fact]
    public void REQ_CHP_2_no_data()
    {
        var rating = ChipAnalysis.Rate([]);

        Assert.Equal(ChipBias.NoData, rating.Bias);
        Assert.Empty(rating.Reasons);
    }

    /// <req>REQ-CHP-2</req>
    [Fact]
    public void REQ_CHP_2_steady_foreign_and_trust_buying_is_bullish_with_reasons()
    {
        var rating = ChipAnalysis.Rate(Days((1000, 200, 0), (1000, 200, 0), (1000, 200, 0), (1000, 200, 0), (1000, 200, -50)));

        Assert.Equal(ChipBias.Bullish, rating.Bias);
        Assert.Equal(3, rating.Score);
        Assert.Contains(new ChipReason(ChipRule.Total5DayBuy, 5950, +1), rating.Reasons);
        Assert.Contains(new ChipReason(ChipRule.ForeignBuyStreak, 5, +1), rating.Reasons);
        Assert.Contains(new ChipReason(ChipRule.TrustBuyStreak, 5, +1), rating.Reasons);
        Assert.DoesNotContain(rating.Reasons, r => r.Rule is ChipRule.Total20DayBuy or ChipRule.Total20DaySell); // fewer than 10 days
    }

    /// <req>REQ-CHP-2</req>
    [Fact]
    public void REQ_CHP_2_selling_is_bearish()
    {
        var rating = ChipAnalysis.Rate(Days((-500, -100, 0), (-500, -100, 0), (-500, -100, 0)));

        Assert.Equal(ChipBias.Bearish, rating.Bias);
        Assert.Contains(new ChipReason(ChipRule.ForeignSellStreak, 3, -1), rating.Reasons);
        Assert.Contains(new ChipReason(ChipRule.TrustSellStreak, 3, -1), rating.Reasons);
    }

    /// <req>REQ-CHP-2</req>
    [Fact]
    public void REQ_CHP_2_mixed_signals_are_neutral()
    {
        // 20-day total negative, last 5 days positive, no streak of 3.
        var rows = Enumerable.Repeat((-1000L, 0L, 0L), 10)
            .Concat([(300L, 0L, 0L), (-100L, 0L, 0L), (300L, 0L, 0L), (-100L, 0L, 0L), (300L, 0L, 0L)])
            .ToArray();

        var rating = ChipAnalysis.Rate(Days(rows));

        Assert.Equal(ChipBias.Neutral, rating.Bias);
        Assert.Equal(0, rating.Score);
        Assert.Contains(rating.Reasons, r => r.Rule == ChipRule.Total5DayBuy);
        Assert.Contains(rating.Reasons, r => r.Rule == ChipRule.Total20DaySell);
    }

    /// <req>REQ-CHP-2</req>
    [Theory]
    [InlineData(new long[] { }, 0, 0)]
    [InlineData(new long[] { 5 }, 1, 1)]
    [InlineData(new long[] { -1, 2, 3 }, 2, 1)]
    [InlineData(new long[] { 1, -2, -3, -4 }, 3, -1)]
    [InlineData(new long[] { 1, 2, 0 }, 0, 0)] // zero breaks a streak
    public void REQ_CHP_2_streak(long[] values, int expectedLength, int expectedSign)
    {
        Assert.Equal(expectedLength, ChipAnalysis.Streak(values, out var sign));
        Assert.Equal(expectedSign, sign);
    }

    /// <req>REQ-CHP-2</req>
    [Fact]
    public void REQ_CHP_2_duplicate_dates_keep_the_last_row_and_order_is_by_date()
    {
        var d = new DateOnly(2026, 11, 2);
        var rating = ChipAnalysis.Rate(
        [
            new InstitutionalFlow("2330", d.AddDays(1), 100, 0, 0),
            new InstitutionalFlow("2330", d, -999, 0, 0),
            new InstitutionalFlow("2330", d, 100, 0, 0),
            new InstitutionalFlow("2330", d.AddDays(2), 100, 0, 0),
        ]);

        Assert.Equal(3, rating.Days);
        Assert.Contains(new ChipReason(ChipRule.ForeignBuyStreak, 3, +1), rating.Reasons);
    }
}
