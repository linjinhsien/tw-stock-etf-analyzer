using Microsoft.EntityFrameworkCore;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Services;
using TwStock.Infrastructure.Persistence;
namespace TwStock.Infrastructure.Tests;
/// <summary>
/// Latest-price lookup and the query-console data source against an in-memory SQLite database (REQ-STO-9, REQ-TST-2).
/// All codes, names and numbers are invented.
/// </summary>
public sealed class QueryDataSourceTests : IAsyncLifetime
{
    private static readonly DateOnly Old = new(2026, 11, 27);
    private static readonly DateOnly Day = new(2026, 11, 30);
    private TestDatabase _db = null!;
    public async Task InitializeAsync() => _db = await TestDatabase.InMemoryAsync();
    public async Task DisposeAsync() => await _db.DisposeAsync();
    private static DailyPrice Price(string code, DateOnly date, decimal close) =>
        new(code, date, close - 1, close + 1, close - 2, close, 1_000, 0.5m, "test");
    private EfQueryDataSourceFactory Factory() => new(
        _db.Get<IDbContextFactory<AppDbContext>>(),
        new PortfolioService(
            _db.Get<IPortfolioRepository>(), _db.Get<IPriceRepository>(), _db.Get<IInstrumentRepository>(), _db.Get<IValuationRepository>()));
    private async Task SeedAsync()
    {
        await _db.Get<IInstrumentRepository>().UpsertAsync(
        [
            new Instrument("1111", "Alpha Foods", Market.Twse, InstrumentType.Stock),
            new Instrument("2222", "Beta Bank", Market.Twse, InstrumentType.Stock),
            new Instrument("00900", "Gamma Dividend ETF", Market.Twse, InstrumentType.Etf),
        ]);
        await _db.Get<IPriceRepository>().UpsertAsync(
        [
            Price("1111", Old, 20m), Price("1111", Day, 21m),
            Price("2222", Day, 50m),
            Price("00900", Day, 15m),
        ]);
        await _db.Get<IValuationRepository>().UpsertAsync(
        [
            new StockValuation(Old, "1111", "Alpha Foods", 10m, 9m, 1m),          // older snapshot: must be ignored
            new StockValuation(Day, "1111", "Alpha Foods", 12m, 6.5m, 1.1m),      // matches the example query
            new StockValuation(Day, "2222", "Beta Bank", 25m, 5.2m, 0.9m),        // matches, lower yield
            new StockValuation(Day, "3333", "Delta Tech", 45m, 8m, 3m),           // P/E too high
            new StockValuation(Day, "4444", "Epsilon Steel", 15m, 2m, 0.7m),      // yield too low
            new StockValuation(Day, "5555", "Zeta Loss", null, 7m, 0.5m),         // no P/E
        ]);
        var portfolio = _db.Get<IPortfolioRepository>();
        await portfolio.UpsertHoldingAsync(new Holding("1111", null, 3_000, null, HoldingSource.Imported));
        await portfolio.UpsertHoldingAsync(new Holding("00900", null, 2_000, null, HoldingSource.Manual));
        await portfolio.UpsertHoldingAsync(new Holding("9999", null, 1_000, null, HoldingSource.Manual));
    }
    /// <req>REQ-PF-5</req>
    /// <req>REQ-PF-8</req>
    [Fact]
    public async Task REQ_PF_5_latest_price_is_returned_once_per_code()
    {
        await SeedAsync();
        var latest = await _db.Get<IPriceRepository>().GetLatestAsync(["1111", "2222", "00900"]);
        Assert.Equal(3, latest.Count);
        Assert.Equal(Day, latest.Single(p => p.Code == "1111").Date);
        Assert.Equal(21m, latest.Single(p => p.Code == "1111").Close);
        Assert.Equal(50m, latest.Single(p => p.Code == "2222").Close);
    }
    /// <req>REQ-PF-6</req>
    [Fact]
    public async Task REQ_PF_6_codes_without_prices_are_omitted_and_empty_input_gives_nothing()
    {
        await SeedAsync();
        var repo = _db.Get<IPriceRepository>();
        Assert.Equal(["1111"], (await repo.GetLatestAsync(["1111", "9999"])).Select(p => p.Code));
        Assert.Empty(await repo.GetLatestAsync([]));
    }
    /// <req>REQ-PF-2</req>
    [Fact]
    public async Task REQ_PF_2_latest_price_normalizes_code_case_and_duplicates()
    {
        await SeedAsync();
        var latest = await _db.Get<IPriceRepository>().GetLatestAsync(["00900", " 00900 ", "00900"]);
        Assert.Equal("00900", Assert.Single(latest).Code);
    }
    /// <req>REQ-STO-9</req>
    [Fact]
    public async Task REQ_STO_9_latest_price_rejects_null_codes()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _db.Get<IPriceRepository>().GetLatestAsync(null!));
    }
    /// <req>REQ-STO-5</req>
    /// <req>REQ-QRY-15</req>
    [Fact]
    public async Task REQ_STO_5_example_query_translates_to_sql_and_sorts_in_the_database()
    {
        await SeedAsync();
        await using var source = await Factory().CreateAsync(inMemory: false);
        var query =
            from s in source.STOCKJSONs
            where s.PEratio < 30 && s.DividendYield > 5
            orderby s.DividendYield descending
            select s;
        var sql = query.ToQueryString();
        Assert.Contains("WHERE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ORDER BY", sql, StringComparison.OrdinalIgnoreCase);
        var rows = await query.ToListAsync();
        Assert.Equal(["1111", "2222"], rows.Select(r => r.Code));
        Assert.All(rows, r => Assert.Equal(Day, r.Date));
    }
    /// <req>REQ-QRY-2</req>
    /// <req>REQ-QRY-8</req>
    [Fact]
    public async Task REQ_QRY_2_stock_valuations_use_only_the_latest_snapshot()
    {
        await SeedAsync();
        await using var source = await Factory().CreateAsync(inMemory: false);
        var all = await source.STOCKJSONs.ToListAsync();
        Assert.Equal(5, all.Count);
        Assert.DoesNotContain(all, v => v.Date == Old);
    }
    /// <req>REQ-STO-5</req>
    [Fact]
    public async Task REQ_STO_5_in_memory_source_runs_the_same_query_without_a_database()
    {
        await SeedAsync();
        await using var source = await Factory().CreateAsync(inMemory: true);
        var rows = (from s in source.STOCKJSONs
                    where s.PEratio < 30 && s.DividendYield > 5
                    orderby s.DividendYield descending
                    select s).ToList();
        Assert.Equal(["1111", "2222"], rows.Select(r => r.Code));
        Assert.Equal(3, source.Instruments.Count());
        Assert.Equal(4, source.Prices.Count());
    }
    /// <req>REQ-STO-5</req>
    [Fact]
    public async Task REQ_STO_5_code_that_sql_cannot_translate_fails_there_but_works_in_memory()
    {
        await SeedAsync();
        await using (var sql = await Factory().CreateAsync(inMemory: false))
        {
            var query = sql.STOCKJSONs.Where(s => Shout(s.Name) == "ALPHA FOODS");
            await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
        }
        await using var memory = await Factory().CreateAsync(inMemory: true);
        Assert.Equal(["1111"], memory.STOCKJSONs.Where(s => Shout(s.Name) == "ALPHA FOODS").Select(s => s.Code));
    }
    private static string Shout(string text) => text.ToUpperInvariant();
    /// <req>REQ-PF-12</req>
    /// <req>REQ-QRY-2</req>
    [Fact]
    public async Task REQ_PF_12_holdings_join_valuations_by_code()
    {
        await SeedAsync();
        await using var source = await Factory().CreateAsync(inMemory: false);
        var joined = await (from h in source.Holdings
                            join s in source.STOCKJSONs on h.Code equals s.Code
                            select new { h.Code, h.Shares, s.DividendYield }).ToListAsync();
        var row = Assert.Single(joined);
        Assert.Equal("1111", row.Code);
        Assert.Equal(3_000, row.Shares);
        Assert.Equal(6.5m, row.DividendYield);
    }
    /// <req>REQ-PF-6</req>
    /// <req>REQ-PF-8</req>
    [Fact]
    public async Task REQ_PF_6_positions_are_priced_holdings_and_leave_out_codes_with_no_quote()
    {
        await SeedAsync();
        await using var source = await Factory().CreateAsync(inMemory: false);
        Assert.Equal(3, await source.Holdings.CountAsync());
        Assert.Equal(["00900", "1111"], source.Positions.Select(p => p.Code).Order(StringComparer.Ordinal));
        var stock = source.Positions.Single(p => p.Code == "1111");
        Assert.Equal(21m * 3_000, stock.MarketValue);
        Assert.Equal(12m, stock.PEratio);
    }
    /// <req>REQ-STO-5</req>
    [Fact]
    public async Task REQ_STO_5_empty_database_gives_empty_sets()
    {
        await using var source = await Factory().CreateAsync(inMemory: false);
        Assert.Empty(await source.STOCKJSONs.ToListAsync());
        Assert.Empty(source.Positions);
        await using var memory = await Factory().CreateAsync(inMemory: true);
        Assert.Empty(memory.STOCKJSONs);
    }
}
