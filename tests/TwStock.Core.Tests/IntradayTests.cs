using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Services;

namespace TwStock.Core.Tests;

public class QuoteHubTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(8));

    private static RealtimeQuote Q(string code, decimal last, DateTimeOffset? time = null) =>
        new(code, code, Market.Twse, last, 100m, null, null, null, 0, null, null, time ?? At);

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_publish_stores_quotes_and_reports_only_changes()
    {
        var hub = new QuoteHub();
        var events = new List<IReadOnlyCollection<string>>();
        hub.Updated += events.Add;

        hub.Publish([Q("2330", 600), Q("0050", 97)], At);
        hub.Publish([Q("2330", 600), Q("0050", 98)], At.AddSeconds(30));

        Assert.Equal(98m, hub.Get("0050")!.Last);
        Assert.Equal(["2330", "0050"], events[0]);
        Assert.Equal(["0050"], events[1]);
        Assert.Equal(At.AddSeconds(30), hub.LastUpdate);
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_errors_are_kept_until_the_next_success()
    {
        var hub = new QuoteHub();
        hub.ReportError("down");
        Assert.Equal("down", hub.LastError);

        hub.Publish([Q("2330", 600)], At);
        Assert.Null(hub.LastError);
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_tracking_is_reference_counted()
    {
        var hub = new QuoteHub();
        var a = hub.Track("00955", Market.Tpex);
        var b = hub.Track("00955 ", Market.Tpex);

        a.Dispose();
        a.Dispose(); // second dispose is ignored
        Assert.Equal([("00955", Market.Tpex)], hub.Tracked);

        b.Dispose();
        Assert.Empty(hub.Tracked);
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_quotes_from_earlier_days_are_cleared()
    {
        var hub = new QuoteHub();
        hub.Publish([Q("2330", 600, At.AddDays(-1)), Q("0050", 97)], At);

        hub.ClearIfOlderThan(new DateOnly(2026, 12, 1));

        Assert.Null(hub.Get("2330"));
        Assert.NotNull(hub.Get("0050"));
    }
}

public class IntradayQuoteUpdaterTests
{
    private static readonly TimeSpan Tw = TimeSpan.FromHours(8);

    private sealed class Setup
    {
        public FakeFeed Feed { get; } = new();
        public QuoteHub Hub { get; } = new();
        public FakeData Data { get; } = new();
        public FixedTime Time { get; } = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, Tw)); // Tuesday, in session

        public IntradayQuoteUpdater Updater() =>
            new(Feed, Data, Data, Data, Data, new Holidays(new DateOnly(2026, 12, 25)), Hub, Time);
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public async Task REQ_DAT_9_in_session_holdings_watchlist_and_tracked_codes_are_polled_with_their_markets()
    {
        var s = new Setup();
        using var tracked = s.Hub.Track("6488", Market.Tpex);

        var outcome = await s.Updater().PollAsync();

        Assert.Equal(PollOutcome.Updated, outcome);
        Assert.Equal(
            [("0050", Market.Twse), ("006208", Market.Twse), ("00955", Market.Tpex), ("6488", Market.Tpex)],
            s.Feed.Requested.OrderBy(x => x.Code, StringComparer.Ordinal));
        Assert.NotNull(s.Hub.Get("00955"));
    }

    /// <req>REQ-DAT-9</req>
    [Theory]
    [InlineData(2026, 12, 1, 8, 59)]  // before the open
    [InlineData(2026, 12, 1, 13, 31)] // after the close
    [InlineData(2026, 12, 5, 10, 0)]  // Saturday
    [InlineData(2026, 12, 25, 10, 0)] // holiday
    public async Task REQ_DAT_9_outside_the_session_nothing_is_requested(int y, int m, int d, int h, int min)
    {
        var s = new Setup();
        s.Time.Now = new DateTimeOffset(y, m, d, h, min, 0, Tw);

        Assert.Equal(PollOutcome.MarketClosed, await s.Updater().PollAsync());
        Assert.Empty(s.Feed.Requested);
    }

    /// <req>REQ-DAT-9</req>
    [Theory]
    [InlineData(2026, 12, 1, 8, 0, 2026, 12, 1)]   // same morning
    [InlineData(2026, 12, 1, 14, 0, 2026, 12, 2)]  // after the close → next day
    [InlineData(2026, 12, 4, 15, 0, 2026, 12, 7)]  // Friday afternoon → Monday
    [InlineData(2026, 12, 24, 14, 0, 2026, 12, 28)] // Thursday before a Friday holiday → Monday
    public async Task REQ_DAT_9_next_open_skips_weekends_and_holidays(int y, int m, int d, int h, int min, int ny, int nm, int nd)
    {
        var s = new Setup();
        s.Time.Now = new DateTimeOffset(y, m, d, h, min, 0, Tw);

        var (open, next) = await s.Updater().GetSessionAsync();

        Assert.False(open);
        Assert.Equal(new DateTimeOffset(ny, nm, nd, 9, 0, 0, Tw), next);
    }

    /// <req>REQ-DAT-3</req>
    [Fact]
    public async Task REQ_DAT_3_feed_failure_is_reported_and_keeps_earlier_quotes()
    {
        var s = new Setup();
        await s.Updater().PollAsync();
        s.Feed.Fail = true;

        Assert.Equal(PollOutcome.Failed, await s.Updater().PollAsync());
        Assert.Equal("MIS: down", s.Hub.LastError);
        Assert.NotNull(s.Hub.Get("0050"));
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public async Task REQ_DAT_9_nothing_to_poll_without_holdings_watchlist_or_tracking()
    {
        var s = new Setup();
        s.Data.Holdings.Clear();
        s.Data.Watch.Clear();

        Assert.Equal(PollOutcome.NothingToPoll, await s.Updater().PollAsync());
    }

    /// <req>REQ-UI-5</req>
    [Theory]
    [InlineData(null, 30)]
    [InlineData("60", 60)]
    [InlineData("3", 10)]      // clamped to the minimum
    [InlineData("99999", 600)] // clamped to the maximum
    [InlineData("abc", 30)]
    public async Task REQ_UI_5_interval_comes_from_settings(string? value, int expectedSeconds)
    {
        var s = new Setup();
        if (value is not null)
        {
            s.Data.Settings[IntradayQuoteUpdater.IntervalSettingKey] = value;
        }

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), await s.Updater().GetIntervalAsync());
    }

    internal sealed class FakeFeed : IRealtimeQuoteProvider
    {
        public List<(string Code, Market Market)> Requested { get; } = [];

        public bool Fail { get; set; }

        public Task<IReadOnlyList<RealtimeQuote>> GetAsync(IReadOnlyCollection<(string Code, Market Market)> instruments, CancellationToken ct = default)
        {
            if (Fail)
            {
                throw new MarketDataException("MIS", "down");
            }

            Requested.AddRange(instruments);
            IReadOnlyList<RealtimeQuote> quotes = instruments
                .Select(i => new RealtimeQuote(i.Code, i.Code, i.Market, 10m, 9m, null, null, null, 0, null, null, new DateTimeOffset(2026, 12, 1, 10, 0, 0, Tw)))
                .ToList();
            return Task.FromResult(quotes);
        }
    }

    internal sealed class FakeData : IPortfolioRepository, IWatchlistRepository, IInstrumentRepository, ISettingsRepository
    {
        public List<Holding> Holdings { get; } = [new("0050", null, 1000, null, HoldingSource.Imported), new("00955", null, 2000, null, HoldingSource.Manual)];

        public List<WatchlistEntry> Watch { get; } = [new("006208", Market.Twse, DateTime.MinValue)];

        public Dictionary<string, string> Settings { get; } = [];

        private static readonly List<Instrument> Instruments =
        [
            new("0050", "元大台灣50", Market.Twse, InstrumentType.Etf),
            new("00955", "中信日本商社", Market.Tpex, InstrumentType.Etf),
        ];

        public Task<IReadOnlyList<Holding>> GetHoldingsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Holding>>(Holdings);

        Task<IReadOnlyList<WatchlistEntry>> IWatchlistRepository.GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<WatchlistEntry>>(Watch);

        Task<IReadOnlyList<Instrument>> IInstrumentRepository.GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Instrument>>(Instruments);

        public Task<string?> GetAsync(string key, CancellationToken ct = default) => Task.FromResult(Settings.TryGetValue(key, out var v) ? v : null);

        public Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyDictionary<string, string>>(Settings);

        public Task SetAsync(string key, string value, CancellationToken ct = default) => throw new NotSupportedException();

        public Task UpsertHoldingAsync(Holding holding, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> DeleteHoldingAsync(string code, CancellationToken ct = default) => throw new NotSupportedException();

        public Task ReplaceHoldingsAsync(IEnumerable<Holding> holdings, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<AssetHistoryPoint>> GetAssetHistoryAsync(CancellationToken ct = default) => throw new NotSupportedException();

        public Task<int> UpsertAssetHistoryAsync(IEnumerable<AssetHistoryPoint> points, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> AddAsync(WatchlistEntry entry, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> RemoveAsync(string code, CancellationToken ct = default) => throw new NotSupportedException();

        public Task ClearAsync(CancellationToken ct = default) => throw new NotSupportedException();

        public Task<Instrument?> GetAsync(string code, CancellationToken ct = default, bool _ = false) => throw new NotSupportedException();

        Task<Instrument?> IInstrumentRepository.GetAsync(string code, CancellationToken ct) => throw new NotSupportedException();

        public Task<int> UpsertAsync(IEnumerable<Instrument> instruments, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class Holidays(params DateOnly[] days) : IHolidayCalendar
    {
        public Task<IReadOnlySet<DateOnly>> GetClosedDaysAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlySet<DateOnly>>(days.ToHashSet());
    }

    internal sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
