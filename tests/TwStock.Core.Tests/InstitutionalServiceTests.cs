using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Services;

namespace TwStock.Core.Tests;

public class InstitutionalServiceTests
{
    private static readonly Instrument Tsmc = new("2330", "台積電", Market.Twse, InstrumentType.Stock);
    private static readonly Instrument Twii = new("0050", "元大台灣50", Market.Twse, InstrumentType.Etf);
    private static readonly Instrument OtcEtf = new("00679B", "元大美債20年", Market.Tpex, InstrumentType.Etf);
    private static readonly DateTimeOffset Evening = new(2026, 12, 1, 18, 0, 0, TimeSpan.FromHours(8)); // Tuesday

    private static (InstitutionalService Service, FakeFlows Flows, FakeProvider Twse, FakeProvider Tpex) Create(DateTimeOffset now)
    {
        var flows = new FakeFlows();
        var twse = new FakeProvider("T86", Market.Twse, "2330", "0050");
        var tpex = new FakeProvider("TPEx", Market.Tpex, "00679B");
        var service = new InstitutionalService(flows, new FakeLog(), new FakeHolidays(new DateOnly(2026, 11, 20)), [twse, tpex], new FixedTime(now));
        return (service, flows, twse, tpex);
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public async Task REQ_CHP_1_last_n_trading_days_are_fetched_and_returned()
    {
        var (service, _, twse, _) = Create(Evening);

        var result = await service.GetAsync(Tsmc, 5);

        // Back from Tue 12/01: 12/01, 11/30, 11/27, 11/26, 11/25 (weekend skipped).
        DateOnly[] expected = [new(2026, 11, 25), new(2026, 11, 26), new(2026, 11, 27), new(2026, 11, 30), new(2026, 12, 1)];
        Assert.Equal(expected, result.ExpectedDays);
        Assert.Equal(expected.Reverse(), twse.Calls); // Newest day first.
        Assert.Equal(expected, result.Flows.Select(f => f.Date));
        Assert.All(result.Flows, f => Assert.Equal("2330", f.Code));
        Assert.True(result.Complete);
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public async Task REQ_CHP_1_max_fetches_takes_the_newest_days_and_defers_the_rest()
    {
        var (service, _, twse, _) = Create(Evening);

        var result = await service.GetAsync(Tsmc, 5, maxFetches: 2);

        Assert.Equal([new DateOnly(2026, 12, 1), new DateOnly(2026, 11, 30)], twse.Calls);
        Assert.Equal(3, result.Deferred);
        Assert.Equal(2, result.Flows.Count);
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public async Task REQ_CHP_1_whole_market_is_stored_so_other_codes_need_no_fetch()
    {
        var (service, _, twse, _) = Create(Evening);
        await service.GetAsync(Tsmc, 5);
        twse.Calls.Clear();

        var etf = await service.GetAsync(Twii, 5);

        Assert.Empty(twse.Calls);
        Assert.Equal(5, etf.Flows.Count);
    }

    /// <req>REQ-DAT-10</req>
    [Fact]
    public async Task REQ_DAT_10_holidays_are_skipped()
    {
        var (service, _, twse, _) = Create(Evening);

        var result = await service.GetAsync(Tsmc, 10);

        Assert.DoesNotContain(new DateOnly(2026, 11, 20), result.ExpectedDays);
        Assert.DoesNotContain(new DateOnly(2026, 11, 20), twse.Calls);
        Assert.Equal(10, result.ExpectedDays.Count);
    }

    /// <req>REQ-DAT-11</req>
    [Fact]
    public async Task REQ_DAT_11_today_is_not_expected_before_1630()
    {
        var (service, _, _, _) = Create(new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.FromHours(8)));

        var result = await service.GetAsync(Tsmc, 1);

        Assert.Equal([new DateOnly(2026, 11, 30)], result.ExpectedDays);
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public async Task REQ_CHP_1_otc_instruments_use_the_tpex_source()
    {
        var (service, _, twse, tpex) = Create(Evening);

        var result = await service.GetAsync(OtcEtf, 2);

        Assert.Empty(twse.Calls);
        Assert.Equal(2, tpex.Calls.Count);
        Assert.Equal(2, result.Flows.Count);
    }

    /// <req>REQ-DAT-3</req>
    [Fact]
    public async Task REQ_DAT_3_failed_days_are_reported_and_retried_next_time()
    {
        var (service, _, twse, _) = Create(Evening);
        twse.FailOn = new DateOnly(2026, 11, 30);

        var first = await service.GetAsync(Tsmc, 3);
        Assert.False(first.Complete);
        Assert.Contains("2026-11-30", Assert.Single(first.Errors), StringComparison.Ordinal);
        Assert.Equal(2, first.Flows.Count);

        twse.FailOn = null;
        twse.Calls.Clear();
        var second = await service.GetAsync(Tsmc, 3);
        Assert.Equal([new DateOnly(2026, 11, 30)], twse.Calls);
        Assert.True(second.Complete);
        Assert.Equal(3, second.Flows.Count);
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public async Task REQ_CHP_1_empty_day_is_not_marked_as_fetched()
    {
        // E.g. the day's data is not published yet: an empty answer must be retried, not remembered.
        var (service, _, twse, _) = Create(Evening);
        twse.EmptyOn = new DateOnly(2026, 12, 1);

        await service.GetAsync(Tsmc, 1);
        await service.GetAsync(Tsmc, 1);

        Assert.Equal([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1)], twse.Calls);
    }

    private sealed class FakeProvider(string name, Market market, params string[] codes) : IInstitutionalProvider
    {
        public List<DateOnly> Calls { get; } = [];

        public DateOnly? FailOn { get; set; }

        public DateOnly? EmptyOn { get; set; }

        public string Name => name;

        public Market Market => market;

        public Task<IReadOnlyList<InstitutionalFlow>> GetDayAsync(DateOnly date, CancellationToken ct = default)
        {
            Calls.Add(date);
            if (date == FailOn)
            {
                throw new MarketDataException(name, "HTTP 503");
            }

            IReadOnlyList<InstitutionalFlow> rows = date == EmptyOn ? [] : codes.Select(c => new InstitutionalFlow(c, date, 1000, 100, 10)).ToList();
            return Task.FromResult(rows);
        }
    }

    private sealed class FakeFlows : IInstitutionalRepository
    {
        private readonly Dictionary<(string, DateOnly), InstitutionalFlow> _rows = [];

        public Task<IReadOnlyList<InstitutionalFlow>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<InstitutionalFlow>>(_rows.Values.Where(r => r.Code == code && r.Date >= from && r.Date <= to).OrderBy(r => r.Date).ToList());

        public Task<int> UpsertAsync(IEnumerable<InstitutionalFlow> flows, CancellationToken ct = default)
        {
            var n = 0;
            foreach (var f in flows)
            {
                _rows[(f.Code, f.Date)] = f;
                n++;
            }

            return Task.FromResult(n);
        }
    }

    private sealed class FakeLog : IFetchLogRepository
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
