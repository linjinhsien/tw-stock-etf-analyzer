using TwStock.Core.Time;

namespace TwStock.Core.Tests;

public class TradingClockTests
{
    // 2026-12-01 is a Tuesday. 2027-01-01 is a Friday and a holiday.
    private static readonly HashSet<DateOnly> Holidays = [new DateOnly(2027, 1, 1)];

    /// <req>REQ-DAT-11</req>
    [Fact]
    public void REQ_DAT_11_taipei_is_utc_plus_8_without_dst()
    {
        var zone = TradingClock.TaipeiTimeZone;

        Assert.Equal(TimeSpan.FromHours(8), zone.GetUtcOffset(new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(TimeSpan.FromHours(8), zone.GetUtcOffset(new DateTime(2026, 7, 15, 0, 0, 0, DateTimeKind.Utc)));
    }

    /// <req>REQ-DAT-11</req>
    [Fact]
    public void REQ_DAT_11_today_uses_taipei_date_not_utc_date()
    {
        // 2026-12-01 17:00 UTC is 2026-12-02 01:00 in Taipei.
        var clock = new TradingClock(new FixedTime(new DateTimeOffset(2026, 12, 1, 17, 0, 0, TimeSpan.Zero)), Holidays);

        Assert.Equal(new DateOnly(2026, 12, 2), clock.TodayInTaipei);
    }

    /// <req>REQ-DAT-10</req>
    [Theory]
    [InlineData(2026, 12, 1, true)]   // Tuesday
    [InlineData(2026, 12, 5, false)]  // Saturday
    [InlineData(2026, 12, 6, false)]  // Sunday
    [InlineData(2027, 1, 1, false)]   // holiday
    public void REQ_DAT_10_trading_days_exclude_weekends_and_holidays(int y, int m, int d, bool expected)
    {
        var clock = new TradingClock(TimeProvider.System, Holidays);

        Assert.Equal(expected, clock.IsTradingDay(new DateOnly(y, m, d)));
    }

    /// <req>REQ-DAT-9</req>
    /// <req>REQ-DAT-11</req>
    [Theory]
    [InlineData(0, 59, false)]  // 08:59 Taipei
    [InlineData(1, 0, true)]    // 09:00
    [InlineData(3, 0, true)]    // 11:00
    [InlineData(5, 30, true)]   // 13:30
    [InlineData(5, 31, false)]  // 13:31
    public void REQ_DAT_9_session_is_0900_to_1330_taipei(int utcHour, int utcMinute, bool expected)
    {
        var clock = new TradingClock(TimeProvider.System, Holidays);
        var instant = new DateTimeOffset(2026, 12, 1, utcHour, utcMinute, 0, TimeSpan.Zero);

        Assert.Equal(expected, clock.IsMarketOpen(instant));
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_market_is_closed_during_session_hours_on_a_holiday()
    {
        var clock = new TradingClock(new FixedTime(new DateTimeOffset(2027, 1, 1, 2, 0, 0, TimeSpan.Zero)), Holidays);

        Assert.False(clock.IsMarketOpen());
    }

    /// <req>REQ-DAT-10</req>
    [Fact]
    public void REQ_DAT_10_trading_days_in_range()
    {
        var clock = new TradingClock(TimeProvider.System, Holidays);

        var days = clock.TradingDays(new DateOnly(2026, 12, 28), new DateOnly(2027, 1, 4)).ToList();

        // Mon 28, Tue 29, Wed 30, Thu 31; Fri 1 holiday; weekend; Mon 4.
        Assert.Equal(
            [new(2026, 12, 28), new(2026, 12, 29), new(2026, 12, 30), new(2026, 12, 31), new DateOnly(2027, 1, 4)],
            days);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
