using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.UI.Localization;
using TwStock.UI.Pages;

namespace TwStock.UI.Tests;

/// <summary>ETF page (quick-pick categories, NAV flag) and ranking page (metric, type and market filters, row link).</summary>
public sealed class EtfRankingPageTests : BunitContext
{
    private static readonly DateOnly Day = new(2026, 11, 30);
    private readonly FakeStore _store = new();
    private readonly FakeNav _nav = new();

    public EtfRankingPageTests()
    {
        Services.AddTwStockUi();
        Services.AddSingleton<IInstrumentRepository>(_store);
        Services.AddSingleton<IPriceRepository>(_store);
        Services.AddSingleton<IEtfNavRepository>(_nav);
        Services.GetRequiredService<CultureState>().Set("en-US");
        // Close, change, volume. Percent: 2330 +1.69, 2317 -2.00, 6488 +5.00, 0050 +0.67, 00679B -1.00.
        Add("2330", "Sample Chip", Market.Twse, InstrumentType.Stock, 600, 10, 9_000);
        Add("2317", "Sample Assembly", Market.Twse, InstrumentType.Stock, 98, -2, 5_000);
        Add("6488", "Sample Wafer", Market.Tpex, InstrumentType.Stock, 105, 5, 1_000);
        Add("0050", "Sample Top 50", Market.Twse, InstrumentType.Etf, 150, 1, 7_000);
        Add("00679B", "Sample Bond ETF", Market.Tpex, InstrumentType.Etf, 99, -1, 3_000);
        Add("00999", "Sample No Quote ETF", Market.Twse, InstrumentType.Etf, null, null, 0);
    }

    private void Add(string code, string name, Market market, InstrumentType type, decimal? close, decimal? change, long volume)
    {
        _store.Instruments.Add(new Instrument(code, name, market, type));
        if (close is not null)
        {
            _store.Prices.Add(new DailyPrice(code, Day, close, close, close, close, volume, change, "test"));
        }
    }

    private static IEnumerable<string> Codes(IRenderedComponent<Ranking> cut) =>
        cut.FindAll("[data-testid=ranking-table] tbody tr").Select(r => r.GetAttribute("data-code")!).ToList();

    private static void Pick(IRenderedComponent<Ranking> cut, string group, string value) =>
        cut.Find($"[data-filter={group}] [data-value={value}]").Click();

    /// <req>REQ-INS-8</req>
    /// <req>REQ-L10N-8</req>
    [Fact]
    public void REQ_INS_8_quick_pick_lists_the_designated_codes_per_category()
    {
        var cut = Render<Etf>();
        string[] Category(string id) => cut.FindAll($"[data-category={id}] a").Select(a => a.TextContent.Trim()).ToArray();
        Assert.Equal(["0050", "006208"], Category("market-cap"));
        Assert.Equal(["0056", "00878", "00919", "00929"], Category("high-dividend"));
        Assert.Equal(["00679B", "00720B"], Category("bond"));
        Assert.Contains("High dividend", cut.Find("[data-category=high-dividend]").TextContent);
        Assert.Equal("analysis/00878", cut.Find("[data-category=high-dividend] [data-code=\"00878\"]").GetAttribute("href"));
    }

    /// <req>REQ-L10N-8</req>
    [Fact]
    public void REQ_L10N_8_quick_pick_and_nav_labels_are_zh_TW()
    {
        Services.GetRequiredService<CultureState>().Set("zh-TW");
        var cut = Render<Etf>();
        Assert.Contains("高股息", cut.Markup);
        Assert.Contains("債券型", cut.Markup);
        Assert.Contains("溢價", cut.Markup);
        Assert.Contains("折價", cut.Markup);
    }

    /// <req>REQ-INS-4</req>
    /// <req>REQ-INS-6</req>
    [Fact]
    public void REQ_INS_4_lists_only_etfs_and_REQ_INS_6_flags_premium_beyond_one_percent()
    {
        _nav.Rows.Add(new EtfNav("0050", DateTime.Now, 150m, 147.8m, 1.49m, null));
        _nav.Rows.Add(new EtfNav("00679B", DateTime.Now, 99m, 99.3m, -0.30m, null));
        var cut = Render<Etf>();
        var codes = cut.FindAll("tbody tr td:first-child").Select(td => td.TextContent.Trim()).ToList();
        Assert.Equal(["0050", "00679B", "00999"], codes);
        var flagged = cut.FindAll("td.premium-flag");
        var single = Assert.Single(flagged);
        Assert.Contains("+1.49%", single.TextContent);
        Assert.Contains("-0.30%", cut.Markup);
        Assert.Contains("+0.67%", cut.Markup);
    }

    /// <req>REQ-INS-6</req>
    [Fact]
    public void REQ_INS_6_without_nav_data_the_page_still_lists_the_etfs()
    {
        _nav.Failure = new InvalidOperationException("no nav");
        var cut = Render<Etf>();
        Assert.Equal(3, cut.FindAll("tbody tr td:first-child").Count);
        Assert.Empty(cut.FindAll("td.premium-flag"));
    }

    /// <req>REQ-RNK-1</req>
    [Fact]
    public void REQ_RNK_1_ranks_by_volume_gain_and_loss()
    {
        var cut = Render<Ranking>();
        Assert.Equal(["2330", "0050", "2317", "00679B", "6488"], Codes(cut));
        Pick(cut, "metric", "Gain");
        Assert.Equal(["6488", "2330", "0050"], Codes(cut));
        Pick(cut, "metric", "Loss");
        Assert.Equal(["2317", "00679B"], Codes(cut));
    }

    /// <req>REQ-RNK-1</req>
    [Fact]
    public void REQ_RNK_1_filters_stocks_etfs_and_all()
    {
        var cut = Render<Ranking>();
        Pick(cut, "type", "Stock");
        Assert.Equal(["2330", "2317", "6488"], Codes(cut));
        Pick(cut, "type", "Etf");
        Assert.Equal(["0050", "00679B"], Codes(cut));
        Pick(cut, "type", "All");
        Assert.Equal(5, Codes(cut).Count());
    }

    /// <req>REQ-RNK-1</req>
    [Fact]
    public void REQ_RNK_1_filters_twse_and_tpex_and_combines_with_type()
    {
        var cut = Render<Ranking>();
        Pick(cut, "market", "Twse");
        Assert.Equal(["2330", "0050", "2317"], Codes(cut));
        Pick(cut, "market", "Tpex");
        Assert.Equal(["00679B", "6488"], Codes(cut));
        Pick(cut, "type", "Etf");
        Assert.Equal(["00679B"], Codes(cut));
    }

    /// <req>REQ-RNK-2</req>
    [Fact]
    public void REQ_RNK_2_each_row_links_to_that_instruments_analysis()
    {
        var cut = Render<Ranking>();
        Assert.Equal("analysis/2330", cut.Find("tr[data-code=\"2330\"] a").GetAttribute("href"));
        Assert.Equal("analysis/00679B", cut.Find("tr[data-code=\"00679B\"] a").GetAttribute("href"));
    }

    private sealed class FakeNav : IEtfNavRepository
    {
        public List<EtfNav> Rows { get; } = [];
        public Exception? Failure { get; set; }
        public Task<IReadOnlyList<EtfNav>> GetLatestAsync(CancellationToken ct = default) =>
            Failure is null ? Task.FromResult<IReadOnlyList<EtfNav>>(Rows.ToList()) : throw Failure;
        public Task<int> UpsertAsync(IEnumerable<EtfNav> navs, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
