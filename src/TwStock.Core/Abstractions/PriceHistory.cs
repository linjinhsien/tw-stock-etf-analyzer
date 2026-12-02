using TwStock.Core.Models;

namespace TwStock.Core.Abstractions;

/// <summary>Daily OHLCV for one instrument and one calendar month (REQ-DAT-1).</summary>
public interface IPriceHistoryProvider
{
    /// <summary>Shown to the user as the data source (REQ-DAT-2).</summary>
    string Name { get; }

    /// <summary>Lower runs first. Exchange sources are primary; Yahoo is the fallback.</summary>
    int Priority { get; }

    bool Supports(Market market);

    /// <summary>
    /// Rows for <paramref name="year"/>/<paramref name="month"/>, oldest first. An empty list means the source has no
    /// trading data for that month. Failures throw <see cref="MarketDataException"/>.
    /// </summary>
    Task<IReadOnlyList<DailyPrice>> GetMonthAsync(string code, Market market, int year, int month, CancellationToken ct = default);
}

/// <summary>A source that returns many months in one call, so a whole range costs one request.</summary>
public interface IPriceHistoryRangeProvider : IPriceHistoryProvider
{
    /// <summary>Rows with dates in [<paramref name="from"/>, <paramref name="to"/>], oldest first. Failures throw <see cref="MarketDataException"/>.</summary>
    Task<IReadOnlyList<DailyPrice>> GetRangeAsync(string code, Market market, DateOnly from, DateOnly to, CancellationToken ct = default);
}

/// <summary>Closed market days (weekends are handled separately by <see cref="Time.TradingClock"/>).</summary>
public interface IHolidayCalendar
{
    Task<IReadOnlySet<DateOnly>> GetClosedDaysAsync(CancellationToken ct = default);
}
