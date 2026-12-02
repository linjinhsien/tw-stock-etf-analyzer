using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Services;

namespace TwStock.Core.Tests;

public class AnalysisServiceTests
{
    private static readonly Instrument Tsmc = new("2330", "台積電", Market.Twse, InstrumentType.Stock);
    private static readonly Instrument Yuanta50 = new("0050", "元大台灣50", Market.Twse, InstrumentType.Etf);
    private static readonly Instrument BondEtf = new("00679B", "元大美債20年", Market.Tpex, InstrumentType.Etf);

    // Tuesday 2026-12-01.
    private static readonly DateTimeOffset MarketOpen = new(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(8));
    private static readonly DateTimeOffset AfterClose = new(2026, 12, 1, 15, 0, 0, TimeSpan.FromHours(8));
    private static readonly DateOnly From = new(2026, 6, 1);
    private static readonly DateOnly To = new(2026, 12, 1);

    private sealed record Harness(AnalysisService Service, FakeValuations Valuations, FakeQuotes Quotes);

    private static Harness Create(DateTimeOffset now, FakeQuotes? quotes = null, FakeValuations? valuations = null)
    {
        quotes ??= new FakeQuotes();
        valuations ??= new FakeValuations(new StockValuation(new DateOnly(2026, 11, 30), "2330", "台積電", 20m, 2m, 5m));
        var time = new FixedTime(now);
        var holidays = new FakeHolidays();
        var history = new PriceHistoryService(new FakePrices(), new FakeLog(), holidays, [new FakePriceProvider()], time);
        var flows = new InstitutionalService(new FakeFlows(), new FakeLog(), holidays, [new FakeFlowProvider(Market.Twse), new FakeFlowProvider(Market.Tpex)], time);
        var service = new AnalysisService(new FakeInstruments(Tsmc, Yuanta50, BondEtf), valuations, history, flows, quotes, holidays, time);
        return new Harness(service, valuations, quotes);
    }

    private static Task<AnalysisResult> Analyze(Harness h, string code) => h.Service.AnalyzeAsync(new AnalysisRequest(code, From, To));

    /// <req>REQ-INS-10</req>
    [Fact]
    public async Task REQ_INS_10_search_returns_suggestions_with_their_market()
    {
        var found = await Create(AfterClose).Service.SearchAsync("00");
        Assert.Equal([("0050", Market.Twse), ("00679B", Market.Tpex)], found.Select(i => (i.Code, i.Market)));
    }

    /// <req>REQ-INS-10</req>
    [Fact]
    public async Task REQ_INS_10_unknown_code_gives_no_instrument()
    {
        var result = await Analyze(Create(AfterClose), "9999");
        Assert.Null(result.Instrument);
        Assert.Empty(result.Prices);
    }

    /// <req>REQ-TA-7</req>
    /// <req>REQ-TA-8</req>
    [Fact]
    public async Task REQ_TA_7_indicators_are_aligned_with_the_prices_and_the_score_and_alerts_are_set()
    {
        var result = await Analyze(Create(AfterClose), "2330");
        Assert.NotNull(result.Indicators);
        Assert.Equal(result.Prices.Count, result.Indicators.Series.Count);
        Assert.Equal(result.Prices.Count, result.Indicators.Ma20.Length);
        Assert.NotNull(result.Latest);
        Assert.NotNull(result.Score);
        Assert.NotNull(result.Wave);
        Assert.NotNull(result.Report);
        Assert.Equal(["Fake"], result.Sources);
    }

    /// <summary>Measures the analysis computation over one year of stored daily data; it does not include rendering.</summary>
    /// <req>REQ-NFR-4</req>
    [Fact]
    public async Task REQ_NFR_4_one_year_of_daily_data_is_analyzed_within_2_seconds()
    {
        var h = Create(AfterClose);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var result = await h.Service.AnalyzeAsync(new AnalysisRequest("2330", To.AddYears(-1), To));
        stopwatch.Stop();
        Assert.True(result.Prices.Count >= 200, $"Expected about a year of prices, got {result.Prices.Count}.");
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"Analysis took {stopwatch.Elapsed.TotalMilliseconds:F0} ms.");
    }

    /// <req>REQ-INS-5</req>
    [Theory]
    [InlineData("0050")]
    [InlineData("00679B")]
    public async Task REQ_INS_5_an_etf_gets_the_same_analysis_as_a_stock(string code)
    {
        var result = await Analyze(Create(AfterClose), code);
        Assert.True(result.Instrument!.IsEtf);
        Assert.NotNull(result.Indicators);
        Assert.NotNull(result.Score);
        Assert.NotNull(result.Report);
        Assert.NotEmpty(result.Flows);
        Assert.NotEqual(TwStock.Core.Analysis.ChipBias.NoData, result.Chip.Bias);
    }

    /// <req>REQ-INS-9</req>
    [Fact]
    public async Task REQ_INS_9_an_etf_has_no_valuation_or_eps_and_the_valuation_store_is_not_read()
    {
        var h = Create(AfterClose);
        var result = await Analyze(h, "0050");
        Assert.Null(result.Valuation);
        Assert.Null(result.Eps);
        Assert.Equal(0, h.Valuations.Reads);
    }

    /// <req>REQ-INS-9</req>
    [Fact]
    public async Task REQ_INS_9_a_stock_gets_its_pe_and_an_estimated_eps()
    {
        var result = await Analyze(Create(AfterClose), "2330");
        Assert.Equal(20m, result.Valuation!.PEratio);
        var close = result.Prices[^1].Close!.Value;
        Assert.Equal(close / 20m, result.Eps);
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public async Task REQ_DAT_9_an_open_market_uses_one_realtime_quote_for_the_header_price()
    {
        var quotes = new FakeQuotes(new RealtimeQuote("2330", "台積電", Market.Twse, 1010m, 1000m, 1000m, 1012m, 998m, 5000, 1009m, 1010m, MarketOpen));
        var h = Create(MarketOpen, quotes);
        var result = await Analyze(h, "2330");
        Assert.Equal(1, quotes.Calls);
        Assert.Equal(1010m, result.Price);
        Assert.Equal(10m, result.Change);
        Assert.Equal(1m, result.ChangePercent);
    }

    /// <req>REQ-DAT-9</req>
    /// <req>REQ-DAT-3</req>
    [Fact]
    public async Task REQ_DAT_3_a_failing_quote_becomes_a_warning_and_the_stored_close_is_used()
    {
        var quotes = new FakeQuotes { Failure = new MarketDataException("MIS", "down") };
        var result = await Analyze(Create(MarketOpen, quotes), "2330");
        Assert.Contains(result.Warnings, w => w.Contains("MIS", StringComparison.Ordinal));
        Assert.Null(result.Quote);
        Assert.Equal(result.Prices[^1].Close, result.Price);
        Assert.Equal(result.Prices[^1].Change, result.Change);
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public async Task REQ_DAT_9_a_closed_market_never_calls_the_realtime_provider()
    {
        var quotes = new FakeQuotes();
        var result = await Analyze(Create(AfterClose, quotes), "2330");
        Assert.Equal(0, quotes.Calls);
        Assert.Equal(result.Prices[^1].Close, result.Price);
        Assert.NotNull(result.ChangePercent);
    }

    // ---- fakes ----

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }

    private sealed class FakeHolidays : IHolidayCalendar
    {
        public Task<IReadOnlySet<DateOnly>> GetClosedDaysAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlySet<DateOnly>>(new HashSet<DateOnly>());
    }

    private sealed class FakeLog : IFetchLogRepository
    {
        private readonly Dictionary<string, DateTimeOffset> _rows = [];

        public Task<DateTimeOffset?> GetLastFetchAsync(string provider, string key, CancellationToken ct = default) =>
            Task.FromResult<DateTimeOffset?>(_rows.TryGetValue(provider + "|" + key, out var v) ? v : null);

        public Task SetLastFetchAsync(string provider, string key, DateTimeOffset fetchedAt, CancellationToken ct = default)
        {
            _rows[provider + "|" + key] = fetchedAt;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeInstruments(params Instrument[] all) : IInstrumentRepository
    {
        public Task<IReadOnlyList<Instrument>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Instrument>>(all);

        public Task<Instrument?> GetAsync(string code, CancellationToken ct = default) =>
            Task.FromResult(all.FirstOrDefault(i => i.Code == code));

        public Task<int> UpsertAsync(IEnumerable<Instrument> instruments, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeValuations(params StockValuation[] rows) : IValuationRepository
    {
        public int Reads { get; private set; }

        public Task<IReadOnlyList<StockValuation>> GetLatestAsync(CancellationToken ct = default)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<StockValuation>>(rows);
        }

        public Task<int> UpsertAsync(IEnumerable<StockValuation> valuations, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakePrices : IPriceRepository
    {
        private readonly List<DailyPrice> _rows = [];

        public Task<IReadOnlyList<DailyPrice>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DailyPrice>>(_rows.Where(r => r.Code == code && r.Date >= from && r.Date <= to).OrderBy(r => r.Date).ToList());

        public Task<IReadOnlyList<DailyPrice>> GetLatestAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<IReadOnlySet<DateOnly>> GetStoredDatesAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlySet<DateOnly>>(_rows.Where(r => r.Code == code && r.Date >= from && r.Date <= to).Select(r => r.Date).ToHashSet());

        public Task<int> UpsertAsync(IEnumerable<DailyPrice> prices, CancellationToken ct = default)
        {
            foreach (var p in prices)
            {
                _rows.RemoveAll(r => r.Code == p.Code && r.Date == p.Date);
                _rows.Add(p);
            }

            return Task.FromResult(0);
        }
    }

    /// <summary>One row per weekday with a gently rising, wavy close.</summary>
    private sealed class FakePriceProvider : IPriceHistoryProvider
    {
        public string Name => "Fake";

        public int Priority => 0;

        public bool Supports(Market market) => true;

        public Task<IReadOnlyList<DailyPrice>> GetMonthAsync(string code, Market market, int year, int month, CancellationToken ct = default)
        {
            var rows = new List<DailyPrice>();
            for (var day = 1; day <= DateTime.DaysInMonth(year, month); day++)
            {
                var date = new DateOnly(year, month, day);
                if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                {
                    continue;
                }

                var close = 100m + (date.DayNumber % 400) / 10m + (date.DayNumber % 7);
                rows.Add(new DailyPrice(code, date, close - 1, close + 2, close - 2, close, 1000 + date.DayNumber % 50, 1m, "Fake"));
            }

            return Task.FromResult<IReadOnlyList<DailyPrice>>(rows);
        }
    }

    private sealed class FakeFlows : IInstitutionalRepository
    {
        private readonly List<InstitutionalFlow> _rows = [];

        public Task<IReadOnlyList<InstitutionalFlow>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<InstitutionalFlow>>(_rows.Where(r => r.Code == code && r.Date >= from && r.Date <= to).OrderBy(r => r.Date).ToList());

        public Task<int> UpsertAsync(IEnumerable<InstitutionalFlow> flows, CancellationToken ct = default)
        {
            _rows.AddRange(flows);
            return Task.FromResult(0);
        }
    }

    private sealed class FakeFlowProvider(Market market) : IInstitutionalProvider
    {
        public string Name => "FakeFlow";

        public Market Market => market;

        public Task<IReadOnlyList<InstitutionalFlow>> GetDayAsync(DateOnly day, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<InstitutionalFlow>>(
                new[] { "2330", "0050", "00679B" }.Select(c => new InstitutionalFlow(c, day, 1_000_000, 200_000, 50_000)).ToList());
    }

    private sealed class FakeQuotes(params RealtimeQuote[] quotes) : IRealtimeQuoteProvider
    {
        public int Calls { get; private set; }

        public Exception? Failure { get; init; }

        public Task<IReadOnlyList<RealtimeQuote>> GetAsync(IReadOnlyCollection<(string Code, Market Market)> instruments, CancellationToken ct = default)
        {
            Calls++;
            return Failure is null ? Task.FromResult<IReadOnlyList<RealtimeQuote>>(quotes) : throw Failure;
        }
    }
}
