namespace TwStock.Core.Time;

/// <summary>
/// Trading-day and session rules for the Taiwan market, in the Asia/Taipei time zone (REQ-DAT-11).
/// Regular session: 09:00 to 13:30 on trading days (REQ-DAT-9). Weekends and listed holidays are closed (REQ-DAT-10).
/// </summary>
/// <remarks>
/// The holiday set must contain market-closed dates only. The TWSE holiday schedule also lists
/// "first/last trading day" notices that are not closures; the provider (T-12) must filter those out.
/// </remarks>
public sealed class TradingClock
{
    public static readonly TimeOnly SessionOpen = new(9, 0);
    public static readonly TimeOnly SessionClose = new(13, 30);

    private readonly TimeProvider _time;
    private readonly IReadOnlySet<DateOnly> _holidays;

    public TradingClock(TimeProvider time, IReadOnlySet<DateOnly> holidays)
    {
        _time = time;
        _holidays = holidays;
    }

    /// <summary>Asia/Taipei (UTC+8, no daylight saving).</summary>
    public static TimeZoneInfo TaipeiTimeZone { get; } = FindTaipei();

    public DateTimeOffset NowInTaipei => TimeZoneInfo.ConvertTime(_time.GetUtcNow(), TaipeiTimeZone);

    public DateOnly TodayInTaipei => DateOnly.FromDateTime(NowInTaipei.DateTime);

    public bool IsTradingDay(DateOnly date) =>
        date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !_holidays.Contains(date);

    /// <summary>True from 09:00 to 13:30 inclusive, Taipei time, on a trading day.</summary>
    public bool IsMarketOpen() => IsMarketOpen(_time.GetUtcNow());

    public bool IsMarketOpen(DateTimeOffset instant)
    {
        var taipei = TimeZoneInfo.ConvertTime(instant, TaipeiTimeZone);
        var time = TimeOnly.FromDateTime(taipei.DateTime);
        return IsTradingDay(DateOnly.FromDateTime(taipei.DateTime)) && time >= SessionOpen && time <= SessionClose;
    }

    /// <summary>Trading days in <paramref name="from"/>..<paramref name="to"/>, inclusive, in ascending order.</summary>
    public IEnumerable<DateOnly> TradingDays(DateOnly from, DateOnly to)
    {
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (IsTradingDay(d))
            {
                yield return d;
            }
        }
    }

    private static TimeZoneInfo FindTaipei()
    {
        foreach (var id in new[] { "Taipei Standard Time", "Asia/Taipei" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                return zone;
            }
        }

        // Taiwan has used UTC+8 without daylight saving since 1980.
        return TimeZoneInfo.CreateCustomTimeZone("Asia/Taipei", TimeSpan.FromHours(8), "Taipei", "Taipei");
    }
}
