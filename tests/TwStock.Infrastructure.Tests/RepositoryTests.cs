using Microsoft.EntityFrameworkCore;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Infrastructure.Persistence;

namespace TwStock.Infrastructure.Tests;

/// <summary>Repository tests against an in-memory SQLite database with the real migrations applied (REQ-STO-9).</summary>
public sealed class RepositoryTests : IAsyncLifetime
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private TestDatabase _db = null!;

    public async Task InitializeAsync() => _db = await TestDatabase.InMemoryAsync();

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private static DailyPrice Price(string code, DateOnly date, decimal close, string source = "TWSE") =>
        new(code, date, close - 1, close + 1, close - 2, close, 1_234_567, 0.5m, source);

    /// <req>REQ-STO-1</req>
    [Fact]
    public async Task REQ_STO_1_every_record_type_round_trips_unchanged()
    {
        var instrument = new Instrument("00679B", "元大美債20年", Market.Tpex, InstrumentType.Etf);
        var price = new DailyPrice("0056", Day, 39.5m, 40.25m, 39.1m, 40.05m, 51_210_909, -0.72m, "TWSE STOCK_DAY");
        var valuation = new StockValuation(Day, "1101", "台泥", 73.00m, 3.13m, 0.82m);
        var flow = new InstitutionalFlow("2330", Day, 1_000_000, -250_000, 3_000);
        var nav = new EtfNav("0050", new DateTime(2026, 12, 1, 13, 30, 0), 195.3m, 195.12m, 0.09m, 194.8m);
        var holding = new Holding("00984D", "聯博非收益投資債", 5_000, 9.58m, HoldingSource.Imported);
        var asset = new AssetHistoryPoint(Day, 943_581.9m);
        var watch = new WatchlistEntry("006208", Market.Twse, new DateTime(2026, 11, 30, 8, 0, 0));

        await _db.Get<IInstrumentRepository>().UpsertAsync([instrument]);
        await _db.Get<IPriceRepository>().UpsertAsync([price]);
        await _db.Get<IValuationRepository>().UpsertAsync([valuation]);
        await _db.Get<IInstitutionalRepository>().UpsertAsync([flow]);
        await _db.Get<IEtfNavRepository>().UpsertAsync([nav]);
        await _db.Get<IPortfolioRepository>().UpsertHoldingAsync(holding);
        await _db.Get<IPortfolioRepository>().UpsertAssetHistoryAsync([asset]);
        await _db.Get<IWatchlistRepository>().AddAsync(watch);

        Assert.Equal(instrument, await _db.Get<IInstrumentRepository>().GetAsync("00679b"));
        Assert.Equal([price], await _db.Get<IPriceRepository>().GetAsync("0056", Day, Day));
        Assert.Equal([valuation], await _db.Get<IValuationRepository>().GetLatestAsync());
        Assert.Equal([flow], await _db.Get<IInstitutionalRepository>().GetAsync("2330", Day, Day));
        Assert.Equal([nav], await _db.Get<IEtfNavRepository>().GetLatestAsync());
        Assert.Equal([holding], await _db.Get<IPortfolioRepository>().GetHoldingsAsync());
        Assert.Equal([asset], await _db.Get<IPortfolioRepository>().GetAssetHistoryAsync());
        Assert.Equal([watch], await _db.Get<IWatchlistRepository>().GetAllAsync());
    }

    /// <req>REQ-STO-4</req>
    [Fact]
    public async Task REQ_STO_4_repeated_price_upserts_update_instead_of_duplicating()
    {
        var repo = _db.Get<IPriceRepository>();
        DailyPrice[] first = [Price("2330", Day.AddDays(-1), 600m), Price("2330", Day, 610m)];

        Assert.Equal(2, await repo.UpsertAsync(first));
        Assert.Equal(2, await repo.UpsertAsync(first));
        await repo.UpsertAsync([Price("2330", Day, 615m, "Yahoo")]);

        var stored = await repo.GetAsync("2330", Day.AddDays(-10), Day);
        Assert.Equal(2, stored.Count);
        Assert.Equal(615m, stored[^1].Close);
        Assert.Equal("Yahoo", stored[^1].Source);
        Assert.Equal(Day.AddDays(-1), stored[0].Date); // oldest first
    }

    /// <req>REQ-STO-4</req>
    [Fact]
    public async Task REQ_STO_4_valuation_snapshots_are_keyed_by_date_and_code()
    {
        var repo = _db.Get<IValuationRepository>();
        await repo.UpsertAsync([new(Day.AddDays(-1), "1101", "台泥", 70m, 3m, 0.8m), new(Day.AddDays(-1), "2330", "台積電", 20m, 1.5m, 6m)]);
        await repo.UpsertAsync([new(Day, "1101", "台泥", 73m, 3.13m, 0.82m)]);
        await repo.UpsertAsync([new(Day, "1101", "台泥", 74m, 3.1m, 0.83m)]);

        var latest = await repo.GetLatestAsync();

        Assert.Equal([new StockValuation(Day, "1101", "台泥", 74m, 3.1m, 0.83m)], latest);
    }

    /// <req>REQ-STO-4</req>
    [Fact]
    public async Task REQ_STO_4_instrument_upsert_updates_name_and_type()
    {
        var repo = _db.Get<IInstrumentRepository>();
        await repo.UpsertAsync([new("0050", "old", Market.Twse, InstrumentType.Stock)]);
        await repo.UpsertAsync([new("0050", "元大台灣50", Market.Twse, InstrumentType.Etf), new("2330", "台積電", Market.Twse, InstrumentType.Stock)]);

        var all = await repo.GetAllAsync();

        Assert.Equal(["0050", "2330"], all.Select(i => i.Code));
        Assert.Equal(new Instrument("0050", "元大台灣50", Market.Twse, InstrumentType.Etf), all[0]);
    }

    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task REQ_DAT_4_stored_dates_tell_which_days_are_missing()
    {
        var repo = _db.Get<IPriceRepository>();
        await repo.UpsertAsync([Price("0050", Day.AddDays(-2), 190m), Price("0050", Day, 195m), Price("2330", Day.AddDays(-1), 600m)]);

        var dates = await repo.GetStoredDatesAsync("0050", Day.AddDays(-2), Day);

        Assert.Equal([Day.AddDays(-2), Day], dates.Order());
    }

    /// <req>REQ-STO-5</req>
    [Fact]
    public async Task REQ_STO_5_decimal_filters_and_sorting_translate_to_sql()
    {
        await _db.Get<IValuationRepository>().UpsertAsync(
        [
            new(Day, "1101", "台泥", 73m, 3.13m, 0.82m),
            new(Day, "2886", "兆豐金", 18.67m, 5.2m, 1.4m),
            new(Day, "2834", "臺企銀", 12.59m, 5.9m, 0.9m),
            new(Day, "2330", "台積電", 20m, 1.5m, 6m),
        ]);
        var factory = _db.Get<IDbContextFactory<AppDbContext>>();
        await using var context = await factory.CreateDbContextAsync();

        // The query from the requirements. ToQueryString throws if any part cannot be translated.
        var query =
            from s in context.Valuations
            where s.PEratio < 30 && s.DividendYield > 5
            orderby s.DividendYield descending
            select s;

        Assert.Contains("ORDER BY", query.ToQueryString(), StringComparison.Ordinal);
        Assert.Equal(["2834", "2886"], (await query.ToListAsync()).Select(s => s.Code));
    }

    /// <req>REQ-PF-14</req>
    /// <req>REQ-PF-17</req>
    [Fact]
    public async Task Holdings_replace_is_atomic_and_upsert_and_delete_work_by_code()
    {
        var repo = _db.Get<IPortfolioRepository>();
        await repo.ReplaceHoldingsAsync([new("2330", null, 1_000, null, HoldingSource.Imported), new("00955", null, 2_000, null, HoldingSource.Manual)]);
        await repo.UpsertHoldingAsync(new(" 2330", null, 3_000, 500m, HoldingSource.Imported));
        await repo.ReplaceHoldingsAsync([.. (await repo.GetHoldingsAsync()), new("0056", null, 2_000, null, HoldingSource.Imported)]);

        Assert.True(await repo.DeleteHoldingAsync("0056"));
        Assert.False(await repo.DeleteHoldingAsync("0056"));

        var holdings = await repo.GetHoldingsAsync();
        Assert.Equal(["00955", "2330"], holdings.Select(h => h.Code));
        Assert.Equal(new Holding("2330", null, 3_000, 500m, HoldingSource.Imported), holdings[1]);
    }

    /// <req>REQ-WL-1</req>
    /// <req>REQ-WL-3</req>
    [Fact]
    public async Task REQ_WL_1_watchlist_add_remove_clear()
    {
        var repo = _db.Get<IWatchlistRepository>();

        Assert.True(await repo.AddAsync(new("0050", Market.Twse, new DateTime(2026, 12, 1, 9, 0, 0))));
        Assert.False(await repo.AddAsync(new("0050 ", Market.Twse, new DateTime(2026, 12, 1, 9, 5, 0)))); // already there
        Assert.True(await repo.AddAsync(new("00679B", Market.Tpex, new DateTime(2026, 12, 1, 9, 10, 0))));
        Assert.Equal(["0050", "00679B"], (await repo.GetAllAsync()).Select(w => w.Code));

        Assert.True(await repo.RemoveAsync("0050"));
        Assert.Equal(["00679B"], (await repo.GetAllAsync()).Select(w => w.Code));

        await repo.ClearAsync();
        Assert.Empty(await repo.GetAllAsync());
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public async Task REQ_QRY_11_saved_queries_insert_update_delete()
    {
        var repo = _db.Get<IQueryRepository>();
        var text = "from s in STOCKJSONs\nwhere s.PEratio < 30 && s.DividendYield > 5\norderby s.DividendYield descending\nselect s";

        var saved = await repo.SaveAsync(new SavedQuery(0, "高殖利率", text, new DateTime(2026, 12, 1)));
        Assert.True(saved.Id > 0);

        await repo.SaveAsync(saved with { Name = "高殖利率 v2" });
        Assert.Equal("高殖利率 v2", (await repo.GetAsync(saved.Id))!.Name);
        Assert.Equal(text, (await repo.GetAsync(saved.Id))!.Text);
        Assert.Single(await repo.GetAllAsync());

        Assert.True(await repo.DeleteAsync(saved.Id));
        Assert.Null(await repo.GetAsync(saved.Id));
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public async Task REQ_QRY_11_overwriting_a_saved_query_replaces_text_and_name_but_leaves_others()
    {
        var repo = _db.Get<IQueryRepository>();
        var a = await repo.SaveAsync(new SavedQuery(0, "甲", "Holdings.Count()", new DateTime(2026, 12, 1)));
        var b = await repo.SaveAsync(new SavedQuery(0, "乙", "Instruments.Count()", new DateTime(2026, 12, 1)));
        await repo.SaveAsync(new SavedQuery(a.Id, "甲改名", "Holdings.Count() + 1", new DateTime(2026, 12, 2)));
        var all = await repo.GetAllAsync();
        Assert.Equal(2, all.Count);
        Assert.Equal("Holdings.Count() + 1", (await repo.GetAsync(a.Id))!.Text);
        Assert.Equal("甲改名", (await repo.GetAsync(a.Id))!.Name);
        Assert.Equal("Instruments.Count()", (await repo.GetAsync(b.Id))!.Text);
    }

    /// <req>REQ-UI-5</req>
    [Fact]
    public async Task Settings_are_overwritten_by_key()
    {
        var repo = _db.Get<ISettingsRepository>();
        await repo.SetAsync("Language", "zh-TW");
        await repo.SetAsync("Language", "en-US");
        await repo.SetAsync("RefreshSeconds", "30");

        Assert.Equal("en-US", await repo.GetAsync("Language"));
        Assert.Null(await repo.GetAsync("Missing"));
        Assert.Equal(2, (await repo.GetAllAsync()).Count);
    }

    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task Fetch_log_remembers_the_last_fetch()
    {
        var repo = _db.Get<IFetchLogRepository>();
        var at = new DateTimeOffset(2026, 12, 1, 8, 30, 0, TimeSpan.FromHours(8));

        Assert.Null(await repo.GetLastFetchAsync("TWSE", "BWIBBU_ALL"));
        await repo.SetLastFetchAsync("TWSE", "BWIBBU_ALL", at.AddDays(-1));
        await repo.SetLastFetchAsync("TWSE", "BWIBBU_ALL", at);

        Assert.Equal(at, await repo.GetLastFetchAsync("TWSE", "BWIBBU_ALL"));
    }

    /// <req>REQ-NFR-1</req>
    [Fact]
    public async Task Cancelled_upsert_throws_and_writes_nothing()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _db.Get<IPriceRepository>().UpsertAsync([Price("2330", Day, 600m)], cts.Token));
        Assert.Empty(await _db.Get<IPriceRepository>().GetAsync("2330", Day, Day));
    }
}
