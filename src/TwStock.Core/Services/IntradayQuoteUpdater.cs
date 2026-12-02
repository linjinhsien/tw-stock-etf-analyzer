using System.Globalization;
using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Time;

namespace TwStock.Core.Services;

/// <summary>What one poll did, for tests and logs.</summary>
public enum PollOutcome
{
    MarketClosed,
    NothingToPoll,
    Updated,
    Failed,
}

/// <summary>
/// One intraday poll (REQ-DAT-9): during the session, fetch realtime quotes for holdings, watchlist and tracked codes
/// and publish them to the <see cref="QuoteHub"/>. The background service calls <see cref="PollAsync"/> on a timer.
/// </summary>
public sealed class IntradayQuoteUpdater(
    IRealtimeQuoteProvider provider,
    IPortfolioRepository portfolio,
    IWatchlistRepository watchlist,
    IInstrumentRepository instruments,
    ISettingsRepository settings,
    IHolidayCalendar holidays,
    QuoteHub hub,
    TimeProvider time)
{
    public const string IntervalSettingKey = "RefreshSeconds";
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan MaxInterval = TimeSpan.FromMinutes(10);

    /// <summary>Poll interval from settings (REQ-UI-5), clamped to 10 s – 10 min; default 30 s.</summary>
    public async Task<TimeSpan> GetIntervalAsync(CancellationToken ct = default)
    {
        var text = await settings.GetAsync(IntervalSettingKey, ct);
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
        {
            return DefaultInterval;
        }

        var interval = TimeSpan.FromSeconds(seconds);
        return interval < MinInterval ? MinInterval : interval > MaxInterval ? MaxInterval : interval;
    }

    /// <summary>Whether the session is open now, and when it next opens (Taipei).</summary>
    public async Task<(bool Open, DateTimeOffset NextOpen)> GetSessionAsync(CancellationToken ct = default)
    {
        var clock = new TradingClock(time, await holidays.GetClosedDaysAsync(ct));
        if (clock.IsMarketOpen())
        {
            return (true, clock.NowInTaipei);
        }

        var now = clock.NowInTaipei;
        var day = clock.TodayInTaipei;
        if (TimeOnly.FromDateTime(now.DateTime) >= TradingClock.SessionOpen || !clock.IsTradingDay(day))
        {
            day = day.AddDays(1);
        }

        for (var i = 0; i < 30 && !clock.IsTradingDay(day); i++)
        {
            day = day.AddDays(1);
        }

        var open = new DateTimeOffset(day.ToDateTime(TradingClock.SessionOpen), TradingClock.TaipeiTimeZone.BaseUtcOffset);
        return (false, open);
    }

    public async Task<PollOutcome> PollAsync(CancellationToken ct = default)
    {
        var (open, _) = await GetSessionAsync(ct);
        if (!open)
        {
            return PollOutcome.MarketClosed;
        }

        var targets = await TargetsAsync(ct);
        if (targets.Count == 0)
        {
            return PollOutcome.NothingToPoll;
        }

        try
        {
            var quotes = await provider.GetAsync(targets, ct);
            var now = time.GetUtcNow();
            hub.ClearIfOlderThan(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TradingClock.TaipeiTimeZone).DateTime));
            hub.Publish(quotes, now);
            return PollOutcome.Updated;
        }
        catch (MarketDataException e)
        {
            hub.ReportError(e.Message);
            return PollOutcome.Failed;
        }
    }

    /// <summary>Holdings, watchlist and tracked codes, each with its market from the instrument list.</summary>
    public async Task<IReadOnlyCollection<(string Code, Market Market)>> TargetsAsync(CancellationToken ct = default)
    {
        var markets = (await instruments.GetAllAsync(ct)).ToDictionary(i => i.Code, i => i.Market, StringComparer.Ordinal);
        var result = new Dictionary<string, Market>(StringComparer.Ordinal);

        void Add(string code, Market? fallback)
        {
            var key = InstrumentClassifier.Normalize(code);
            if (markets.TryGetValue(key, out var m))
            {
                result[key] = m;
            }
            else if (fallback is { } f)
            {
                result.TryAdd(key, f);
            }
        }

        foreach (var h in await portfolio.GetHoldingsAsync(ct))
        {
            Add(h.Code, null); // market unknown until the instrument list is loaded
        }

        foreach (var w in await watchlist.GetAllAsync(ct))
        {
            Add(w.Code, w.Market);
        }

        foreach (var (code, market) in hub.Tracked)
        {
            Add(code, market);
        }

        return result.Select(kv => (kv.Key, kv.Value)).ToList();
    }
}
