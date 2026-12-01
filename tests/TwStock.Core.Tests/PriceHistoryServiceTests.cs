using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Services;

namespace TwStock.Core.Tests;

public class PriceHistoryServiceTests
{
    private static readonly Instrument Tsmc = new("2330", "台積電", Market.Twse, InstrumentType.Stock);
    private static readonly Instrument BondEtf = new("00679B", "元大美債20年", Market.Tpex, InstrumentType.Etf);

    // Tuesday 2026-12-01, 15:00 Taipei: after the close, so today's data is expected.
    private static readonly DateTimeOffset AfterClose = new(2026, 12, 1, 15, 0, 0, TimeSpan.FromHours(8));

    private static (PriceHistoryService Service, FakePrices Prices, FakeFetchLog Log) Create(DateTimeOffset now, params FakeProvider[] providers)
    {
        var prices = new FakePrices();
        var log = new FakeFetchLog();
        var service = new PriceHistoryService(prices, log, new FakeHolidays(new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 26)), providers, new FixedTime(now));
        return (service, prices, log);
    }

    /// <req>REQ-DAT-1</req>
    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task REQ_DAT_1_fetches_missing_months_from_the_exchange_and_stores_them()
    {
        var twse = new FakeProvider("TWSE", 0, Market.Twse);
        var (service, prices, _) = Create(AfterClose, twse);

        var result = await service.GetAsync(Tsmc, new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 1));

        Assert.Equal([(2026, 10), (2026, 11), (2026, 12)], twse.Calls);
        Assert.True(result.Complete);
        Assert.Equal(["TWSE"], result.Sources);
        Assert.Equal(prices.Rows.Count, result.Prices.Count);
        Assert.Contains(result.Prices, p => p.Date == new DateOnly(2026, 12, 1)); // after 14:30, today is included
    }

    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task REQ_DAT_4_second_call_reads_from_the_database_only()
    {
        var twse = new FakeProvider("TWSE", 0, Market.Twse);
        var (service, _, _) = Create(AfterClose, twse);
        await service.GetAsync(Tsmc, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 30));
        twse.Calls.Clear();

        var result = await service.GetAsync(Tsmc, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 30));

        Assert.Empty(twse.Calls);
        Assert.Empty(result.Attempts);
        Assert.NotEmpty(result.Prices);
    }

    /// <req>REQ-DAT-10</req>
    [Fact]
    public async Task REQ_DAT_10_weekends_and_holidays_are_not_missing_days()
    {
        // October 2026 already stored for every trading day; 10/9 and 10/26 are holidays and must not trigger a fetch.
        var twse = new FakeProvider("TWSE", 0, Market.Twse);
        var (service, prices, _) = Create(AfterClose, twse);
        prices.Rows.AddRange(FakeProvider.TradingDays(2026, 10, [new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 26)]).Select(d => Row("2330", d, "stored")));

        await service.GetAsync(Tsmc, new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));

        Assert.Empty(twse.Calls);
    }

    /// <req>REQ-DAT-2</req>
    [Fact]
    public async Task REQ_DAT_2_falls_back_to_the_next_provider_and_reports_the_source()
    {
        var twse = new FakeProvider("TWSE", 0, Market.Twse) { Fail = true };
        var yahoo = new FakeProvider("Yahoo", 10, Market.Twse, Market.Tpex);
        var (service, _, _) = Create(AfterClose, yahoo, twse); // registration order must not matter

        var result = await service.GetAsync(Tsmc, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.Equal([(2026, 11)], twse.Calls);
        Assert.Equal([(2026, 11)], yahoo.Calls);
        Assert.True(result.Complete);
        Assert.Equal(["Yahoo"], result.Sources);
        Assert.Equal([new ProviderAttempt(2026, 11, "TWSE", false, "TWSE: down"), new ProviderAttempt(2026, 11, "Yahoo", true)], result.Attempts);
    }

    /// <req>REQ-DAT-3</req>
    [Fact]
    public async Task REQ_DAT_3_when_all_providers_fail_the_stored_data_is_kept_and_the_cause_reported()
    {
        var twse = new FakeProvider("TWSE", 0, Market.Twse) { Fail = true };
        var yahoo = new FakeProvider("Yahoo", 10, Market.Twse) { Fail = true };
        var (service, prices, _) = Create(AfterClose, twse, yahoo);
        prices.Rows.Add(Row("2330", new DateOnly(2026, 11, 2), "earlier"));

        var result = await service.GetAsync(Tsmc, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.False(result.Complete);
        Assert.Equal([(2026, 11)], result.FailedMonths);
        Assert.Equal(2, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.Contains("TWSE", StringComparison.Ordinal) && e.Contains("down", StringComparison.Ordinal));
        Assert.Equal("earlier", Assert.Single(result.Prices).Source);
    }

    /// <req>REQ-DAT-1</req>
    [Fact]
    public async Task REQ_DAT_1_tpex_instruments_never_ask_the_twse_source()
    {
        var twse = new FakeProvider("TWSE", 0, Market.Twse);
        var tpex = new FakeProvider("TPEx", 0, Market.Tpex);
        var (service, _, _) = Create(AfterClose, twse, tpex);

        var result = await service.GetAsync(BondEtf, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.Empty(twse.Calls);
        Assert.Equal([(2026, 11)], tpex.Calls);
        Assert.Equal(["TPEx"], result.Sources);
    }

    /// <req>REQ-DAT-11</req>
    [Fact]
    public async Task REQ_DAT_11_today_is_not_expected_before_1430_taipei()
    {
        // November is complete; only 12/01 could be missing. At 10:00 it is not expected yet.
        var twse = new FakeProvider("TWSE", 0, Market.Twse);
        var (service, prices, _) = Create(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(8)), twse);

        await service.GetAsync(Tsmc, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1));
        Assert.Empty(twse.Calls);

        var (later, _, _) = Create(AfterClose, twse);
        await later.GetAsync(Tsmc, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1));
        Assert.Equal([(2026, 12)], twse.Calls);
    }

    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task REQ_DAT_4_a_past_month_fetched_after_it_ended_is_not_refetched_for_gaps()
    {
        // The provider returns November without 11/10 (e.g. a trading halt). A later call must not fetch again.
        var twse = new FakeProvider("TWSE", 0, Market.Twse) { Skip = [new DateOnly(2026, 11, 10)] };
        var (service, _, _) = Create(AfterClose, twse);
        await service.GetAsync(Tsmc, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));
        twse.Calls.Clear();

        var result = await service.GetAsync(Tsmc, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.Empty(twse.Calls);
        Assert.DoesNotContain(result.Prices, p => p.Date == new DateOnly(2026, 11, 10));
    }

    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task REQ_DAT_4_the_current_month_is_refetched_while_days_are_missing()
    {
        var twse = new FakeProvider("TWSE", 0, Market.Twse) { Skip = [new DateOnly(2026, 12, 1)] };
        var (service, _, _) = Create(AfterClose, twse);
        await service.GetAsync(Tsmc, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1));

        await service.GetAsync(Tsmc, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1));

        Assert.Equal([(2026, 12), (2026, 12)], twse.Calls);
    }

    /// <req>REQ-NFR-1</req>
    [Fact]
    public async Task REQ_NFR_1_cancellation_propagates()
    {
        var (service, _, _) = Create(AfterClose, new FakeProvider("TWSE", 0, Market.Twse));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(Tsmc, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), cts.Token));
    }

    private static DailyPrice Row(string code, DateOnly date, string source) => new(code, date, 1, 1, 1, 1, 1, null, source);

    private sealed class FakeProvider(string name, int priority, params Market[] markets) : IPriceHistoryProvider
    {
        public List<(int, int)> Calls { get; } = [];

        public bool Fail { get; init; }

        public HashSet<DateOnly> Skip { get; init; } = [];

        public string Name => name;

        public int Priority => priority;

        public bool Supports(Market market) => markets.Contains(market);

        public Task<IReadOnlyList<DailyPrice>> GetMonthAsync(string code, Market market, int year, int month, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            Calls.Add((year, month));
            if (Fail)
            {
                throw new MarketDataException(name, "down");
            }

            IReadOnlyList<DailyPrice> rows = TradingDays(year, month, [])
                .Where(d => !Skip.Contains(d) && d <= new DateOnly(2026, 12, 1))
                .Select(d => Row(code, d, name))
                .ToList();
            return Task.FromResult(rows);
        }

        public static IEnumerable<DateOnly> TradingDays(int year, int month, HashSet<DateOnly> holidays)
        {
            for (var d = new DateOnly(year, month, 1); d.Month == month; d = d.AddDays(1))
            {
                if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(d))
                {
                    yield return d;
                }
            }
        }
    }

    private sealed class FakePrices : IPriceRepository
    {
        public List<DailyPrice> Rows { get; } = [];

        public Task<IReadOnlyList<DailyPrice>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DailyPrice>>(Rows.Where(r => r.Code == code && r.Date >= from && r.Date <= to).OrderBy(r => r.Date).ToList());

        public Task<IReadOnlySet<DateOnly>> GetStoredDatesAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlySet<DateOnly>>(Rows.Where(r => r.Code == code && r.Date >= from && r.Date <= to).Select(r => r.Date).ToHashSet());

        public Task<IReadOnlyList<DailyPrice>> GetLatestAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DailyPrice>>(Rows.Where(r => codes.Contains(r.Code)).GroupBy(r => r.Code).Select(g => g.OrderByDescending(r => r.Date).First()).ToList());

        public Task<int> UpsertAsync(IEnumerable<DailyPrice> prices, CancellationToken ct = default)
        {
            var list = prices.ToList();
            Rows.RemoveAll(r => list.Any(p => p.Code == r.Code && p.Date == r.Date));
            Rows.AddRange(list);
            return Task.FromResult(list.Count);
        }
    }

    private sealed class FakeFetchLog : IFetchLogRepository
    {
        private readonly Dictionary<(string, string), DateTimeOffset> _log = [];

        public Task<DateTimeOffset?> GetLastFetchAsync(string provider, string key, CancellationToken ct = default) =>
            Task.FromResult(_log.TryGetValue((provider, key), out var v) ? v : (DateTimeOffset?)null);

        public Task SetLastFetchAsync(string provider, string key, DateTimeOffset fetchedAt, CancellationToken ct = default)
        {
            _log[(provider, key)] = fetchedAt;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeHolidays(params DateOnly[] days) : IHolidayCalendar
    {
        public Task<IReadOnlySet<DateOnly>> GetClosedDaysAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlySet<DateOnly>>(days.ToHashSet());
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
