using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;
using TwStock.Core.Services;
namespace TwStock.UI.Tests;
// In-memory stand-ins for the repositories and the query data source. All values are invented.
internal sealed class FakeStore : IPortfolioRepository, IPriceRepository, IInstrumentRepository, IValuationRepository
{
    public static readonly DateOnly Day = new(2026, 11, 30);
    public List<Holding> Holdings { get; } = [];
    public List<DailyPrice> Prices { get; } = [];
    public List<Instrument> Instruments { get; } = [];
    public List<StockValuation> Valuations { get; } = [];
    public Exception? Failure { get; set; }
    public QuoteHub Hub { get; } = new();

    public PortfolioService Service() => new(this, this, this, this, Hub);
    /// <summary>Three priced holdings (2 stocks, 1 ETF) and two without a quote (1 stock, 1 ETF).</summary>
    public static FakeStore Sample()
    {
        var s = new FakeStore();
        s.Holdings.AddRange(
        [
            new Holding("2330", null, 1_000, null, HoldingSource.Imported),
            new Holding("0050", null, 2_000, null, HoldingSource.Imported),
            new Holding("2886", null, 1_000, null, HoldingSource.Manual),
            new Holding("1234", "Sample Foods", 5_000, null, HoldingSource.Imported),
            new Holding("00999", "Sample Bond ETF", 3_000, null, HoldingSource.Manual),
        ]);
        s.Instruments.AddRange(
        [
            new Instrument("2330", "Sample Chip", Market.Twse, InstrumentType.Stock),
            new Instrument("0050", "Sample Top 50", Market.Twse, InstrumentType.Etf),
            new Instrument("2886", "Sample Bank", Market.Twse, InstrumentType.Stock),
            new Instrument("1234", "Sample Foods", Market.Twse, InstrumentType.Stock),
            new Instrument("00999", "Sample Bond ETF", Market.Tpex, InstrumentType.Etf),
        ]);
        s.Prices.AddRange(
        [
            new DailyPrice("2330", Day, 600, 610, 590, 600, 1, -5m, "test"),
            new DailyPrice("0050", Day, 150, 152, 149, 150, 1, 1m, "test"),
            new DailyPrice("2886", Day, 30, 31, 29, 30, 1, null, "test"),
        ]);
        s.Valuations.Add(new StockValuation(Day, "2330", "Sample Chip", 20m, 2m, 5m));
        return s;
    }
    private T Check<T>(T value) => Failure is null ? value : throw Failure;
    // IPortfolioRepository
    public Task<IReadOnlyList<Holding>> GetHoldingsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Holding>>(Check(Holdings.ToList()));
    public Task UpsertHoldingAsync(Holding holding, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<bool> DeleteHoldingAsync(string code, CancellationToken ct = default) => throw new NotSupportedException();
    public Task ReplaceHoldingsAsync(IEnumerable<Holding> holdings, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<AssetHistoryPoint>> GetAssetHistoryAsync(CancellationToken ct = default) => throw new NotSupportedException();
    public Task<int> UpsertAssetHistoryAsync(IEnumerable<AssetHistoryPoint> points, CancellationToken ct = default) => throw new NotSupportedException();
    // IPriceRepository
    public Task<IReadOnlyList<DailyPrice>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<DailyPrice>> GetLatestAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DailyPrice>>(Prices.Where(p => codes.Contains(p.Code)).ToList());
    public Task<IReadOnlySet<DateOnly>> GetStoredDatesAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<int> UpsertAsync(IEnumerable<DailyPrice> prices, CancellationToken ct = default) => throw new NotSupportedException();
    // IInstrumentRepository
    public Task<IReadOnlyList<Instrument>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Instrument>>(Instruments.ToList());
    public Task<Instrument?> GetAsync(string code, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<int> UpsertAsync(IEnumerable<Instrument> instruments, CancellationToken ct = default) => throw new NotSupportedException();
    // IValuationRepository
    Task<IReadOnlyList<StockValuation>> IValuationRepository.GetLatestAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<StockValuation>>(Check(Valuations.ToList()));
    public Task<int> UpsertAsync(IEnumerable<StockValuation> valuations, CancellationToken ct = default) => throw new NotSupportedException();
}
internal sealed class FakeRefresher : IMarketDataRefresher
{
    public bool IsRunning { get; set; }
    public DateTimeOffset? LastCompleted { get; set; }
    public IReadOnlyList<string> LastErrors { get; set; } = [];
    public int Calls { get; private set; }
    public bool? LastForce { get; private set; }
    public event Action? Changed;
    public Task RefreshAsync(bool force, CancellationToken ct = default)
    {
        Calls++;
        LastForce = force;
        return Task.CompletedTask;
    }
    public void RaiseChanged() => Changed?.Invoke();
}
internal sealed class FakeQuerySource : IQueryDataSource, IQueryDataSourceFactory
{
    private static readonly DateOnly Day = FakeStore.Day;
    public IQueryable<StockValuation> STOCKJSONs { get; } = new List<StockValuation>
    {
        new(Day, "1111", "Alpha Foods", 12m, 6.5m, 1.1m),
        new(Day, "2222", "Beta Bank", 25m, 5.2m, 0.9m),
        new(Day, "3333", "Delta Tech", 45m, 8m, 3m),
    }.AsQueryable();
    public IQueryable<Instrument> Instruments { get; } = new List<Instrument>().AsQueryable();
    public IQueryable<DailyPrice> Prices { get; } = new List<DailyPrice>().AsQueryable();
    public IQueryable<WatchlistEntry> Watchlist { get; } = new List<WatchlistEntry>().AsQueryable();
    public IQueryable<Holding> Holdings { get; } = new List<Holding>
    {
        new("1111", null, 3_000, null, HoldingSource.Imported),
        new("2222", null, 2_000, null, HoldingSource.Imported),
        new("00900", null, 1_000, null, HoldingSource.Manual),
    }.AsQueryable();
    public IQueryable<InstitutionalFlow> InstitutionalFlows { get; } = new List<InstitutionalFlow>().AsQueryable();
    public IReadOnlyList<PositionValuation> Positions { get; } = PortfolioValuator.Value(
        [new("1111", null, 3_000, null, HoldingSource.Imported), new("2222", null, 2_000, null, HoldingSource.Imported)],
        new Dictionary<string, MarketQuote>
        {
            ["1111"] = new("1111", "Alpha Foods", Market.Twse, 21m, 0.5m, Day, "test"),
            ["2222"] = new("2222", "Beta Bank", Market.Twse, 50m, 0m, Day, "test"),
        }).Positions;
    public bool? LastInMemory { get; private set; }
    public Task<IQueryDataSource> CreateAsync(bool inMemory, CancellationToken ct = default)
    {
        LastInMemory = inMemory;
        return Task.FromResult<IQueryDataSource>(this);
    }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
