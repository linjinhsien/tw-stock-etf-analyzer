using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.UI.Localization;
using TwStock.UI.Pages;

namespace TwStock.UI.Tests;

/// <summary>Watchlist page: quotes per entry and confirmation before removing (REQ-WL-2, REQ-WL-3).</summary>
public sealed class WatchlistPageTests : BunitContext
{
    private sealed class Store : IWatchlistRepository, IPriceRepository, IInstrumentRepository
    {
        public List<WatchlistEntry> Entries { get; } = [];
        public Task<IReadOnlyList<WatchlistEntry>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<WatchlistEntry>>(Entries.ToList());
        public Task<bool> AddAsync(WatchlistEntry entry, CancellationToken ct = default) { Entries.Add(entry); return Task.FromResult(true); }
        public Task<bool> RemoveAsync(string code, CancellationToken ct = default) => Task.FromResult(Entries.RemoveAll(e => e.Code == code) > 0);
        public Task ClearAsync(CancellationToken ct = default) { Entries.Clear(); return Task.CompletedTask; }
        public Task<IReadOnlyList<DailyPrice>> GetLatestAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DailyPrice>>(codes.Contains("2330") ? [new DailyPrice("2330", new DateOnly(2026, 11, 30), 600, 610, 590, 600, 1, 10m, "t")] : []);
        Task<IReadOnlyList<Instrument>> IInstrumentRepository.GetAllAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Instrument>>([new Instrument("2330", "Sample Chip", Market.Twse, InstrumentType.Stock)]);
        public Task<IReadOnlyList<DailyPrice>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlySet<DateOnly>> GetStoredDatesAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> UpsertAsync(IEnumerable<DailyPrice> prices, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Instrument?> GetAsync(string code, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> UpsertAsync(IEnumerable<Instrument> instruments, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private readonly Store _store = new();

    public WatchlistPageTests()
    {
        Services.AddTwStockUi();
        Services.AddSingleton<IWatchlistRepository>(_store);
        Services.AddSingleton<IPriceRepository>(_store);
        Services.AddSingleton<IInstrumentRepository>(_store);
        Services.GetRequiredService<CultureState>().Set("en-US");
        _store.Entries.Add(new WatchlistEntry("2330", Market.Twse, DateTime.UnixEpoch));
        _store.Entries.Add(new WatchlistEntry("00955", Market.Twse, DateTime.UnixEpoch));
    }

    /// <req>REQ-WL-2</req>
    [Fact]
    public void REQ_WL_2_lists_each_entry_with_its_latest_quote_and_a_dash_when_there_is_none()
    {
        var cut = Render<Watchlist>();
        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);
        Assert.Contains("Sample Chip", rows[0].TextContent);
        Assert.Contains("600.00", rows[0].TextContent);
        Assert.Contains("+10.00", rows[0].TextContent);
        Assert.Contains("—", rows[1].TextContent);
        Assert.Contains("ETF", rows[1].TextContent);
    }

    /// <req>REQ-WL-3</req>
    [Fact]
    public void REQ_WL_3_removing_an_entry_asks_first_and_cancel_keeps_it()
    {
        var cut = Render<Watchlist>();
        cut.FindAll("[data-testid=wl-remove]")[0].Click();
        Assert.Contains("2330", cut.Find("[data-testid=confirm-dialog]").TextContent);
        Assert.Equal(2, _store.Entries.Count);
        cut.Find("[data-testid=confirm-no]").Click();
        Assert.Equal(2, _store.Entries.Count);
        Assert.Empty(cut.FindAll("[data-testid=confirm-dialog]"));
    }

    /// <req>REQ-WL-3</req>
    [Fact]
    public void REQ_WL_3_confirming_removes_only_that_entry()
    {
        var cut = Render<Watchlist>();
        cut.FindAll("[data-testid=wl-remove]")[0].Click();
        cut.Find("[data-testid=confirm-yes]").Click();
        Assert.Equal(["00955"], _store.Entries.Select(e => e.Code));
        Assert.Single(cut.FindAll("tbody tr"));
    }

    /// <req>REQ-WL-3</req>
    [Fact]
    public void REQ_WL_3_clear_all_needs_confirmation_then_empties_the_list()
    {
        var cut = Render<Watchlist>();
        cut.Find("[data-testid=wl-clear]").Click();
        Assert.Equal(2, _store.Entries.Count);
        cut.Find("[data-testid=confirm-yes]").Click();
        Assert.Empty(_store.Entries);
        Assert.Contains("empty", cut.Markup, StringComparison.OrdinalIgnoreCase);
    }
}
