using Microsoft.Extensions.DependencyInjection;
using TwStock.UI.Localization;
using TwStock.UI.Pages;
namespace TwStock.UI.Tests;
/// <summary>Portfolio page: holding count, stock/ETF split, priced/unpriced counts, sorting, empty and error states.</summary>
public sealed class PortfolioPageTests : BunitContext
{
    private readonly FakeStore _store = FakeStore.Sample();
    private readonly FakeRefresher _refresher = new();
    public PortfolioPageTests()
    {
        Services.AddTwStockUi();
        Services.AddSingleton<TwStock.Core.Abstractions.IMarketDataRefresher>(_refresher);
        Services.AddSingleton(_ => _store.Service());
        Services.AddSingleton(_store.Hub);
        Services.GetRequiredService<CultureState>().Set("en-US");
    }
    private IRenderedComponent<Portfolio> Open() => Render<Portfolio>();
    private static IEnumerable<string> FirstColumn(IRenderedComponent<Portfolio> cut) =>
        cut.FindAll("tbody tr td:first-child").Select(td => td.TextContent.Trim()).ToList();
    private static AngleSharp.Dom.IElement Header(IRenderedComponent<Portfolio> cut, string text) =>
        cut.FindAll("th button").Single(b => b.TextContent.Trim().StartsWith(text, StringComparison.Ordinal));
    /// <req>REQ-PF-10</req>
    /// <req>REQ-UI-1</req>
    [Fact]
    public void REQ_PF_10_shows_the_number_of_holdings_with_the_stock_and_etf_split()
    {
        var cut = Open();
        Assert.Equal("5", cut.Find("[data-testid=holding-count]").TextContent.Trim());
        Assert.Contains("3 stocks · 2 ETFs", cut.Markup);
    }
    /// <req>REQ-PF-6</req>
    /// <req>REQ-PF-10</req>
    [Fact]
    public void REQ_PF_6_shows_priced_and_unpriced_counts_and_lists_the_unpriced_codes()
    {
        var cut = Open();
        Assert.Equal("3", cut.Find("[data-testid=priced-count]").TextContent.Trim());
        Assert.Contains("2 without a quote", cut.Markup);
        Assert.Contains("Holdings without a quote", cut.Markup);
        Assert.Contains("1234 Sample Foods (5 lots)", cut.Markup);
        Assert.Contains("00999 Sample Bond ETF (3 lots)", cut.Markup);
        // Excluded from the table.
        Assert.DoesNotContain("1234", FirstColumn(cut));
    }
    /// <req>REQ-PF-8</req>
    [Fact]
    public void REQ_PF_8_table_starts_sorted_by_market_value_descending()
    {
        // 2330: 600,000; 0050: 300,000; 2886: 30,000.
        Assert.Equal(["2330", "0050", "2886"], FirstColumn(Open()));
    }
    /// <req>REQ-PF-8</req>
    [Fact]
    public void REQ_PF_8_clicking_a_header_sorts_and_clicking_again_reverses()
    {
        var cut = Open();
        Header(cut, "Code").Click();
        Assert.Equal(["0050", "2330", "2886"], FirstColumn(cut));
        Header(cut, "Code").Click();
        Assert.Equal(["2886", "2330", "0050"], FirstColumn(cut));
        Header(cut, "Market value").Click();
        Assert.Equal(["2330", "0050", "2886"], FirstColumn(cut));
        Header(cut, "Market value").Click();
        Assert.Equal(["2886", "0050", "2330"], FirstColumn(cut));
    }
    /// <req>REQ-PF-8</req>
    /// <req>REQ-NFR-6</req>
    [Fact]
    public void REQ_NFR_6_sort_controls_are_buttons_and_report_the_sort_direction()
    {
        var cut = Open();
        var sortedHeader = cut.FindAll("th").Single(th => th.GetAttribute("aria-sort") == "descending");
        Assert.StartsWith("Market value", sortedHeader.TextContent.Trim(), StringComparison.Ordinal);
        Assert.All(cut.FindAll("th button"), b => Assert.Equal("button", b.GetAttribute("type")));
    }
    /// <req>REQ-PF-8</req>
    /// <req>REQ-PF-9</req>
    [Fact]
    public void REQ_PF_9_missing_values_show_a_dash_and_numbers_are_grouped()
    {
        var cut = Open();
        var rows = cut.FindAll("tbody tr");
        var chip = rows.Single(r => r.QuerySelector("td")!.TextContent.Trim() == "2330").QuerySelectorAll("td").Select(td => td.TextContent.Trim()).ToList();
        var bank = rows.Single(r => r.QuerySelector("td")!.TextContent.Trim() == "2886").QuerySelectorAll("td").Select(td => td.TextContent.Trim()).ToList();
        Assert.Contains("600,000", chip);
        Assert.Contains("20.00", chip);   // P/E
        Assert.Contains("—", bank);       // no change and no P/E
    }
    /// <req>REQ-NFR-5</req>
    /// <req>REQ-PF-1</req>
    [Fact]
    public void REQ_NFR_5_empty_portfolio_shows_the_empty_state_instead_of_numbers()
    {
        _store.Holdings.Clear();
        var cut = Open();
        Assert.Contains("No holdings yet", cut.Markup);
        Assert.Empty(cut.FindAll("[data-testid=holding-count]"));
        Assert.Empty(cut.FindAll("table"));
    }
    /// <req>REQ-NFR-5</req>
    [Fact]
    public void REQ_NFR_5_load_failure_shows_an_error_state()
    {
        _store.Failure = new InvalidOperationException("database is locked");
        var cut = Open();
        Assert.Contains("database is locked", cut.Find("[role=alert]").TextContent);
        Assert.Empty(cut.FindAll("table"));
    }
    /// <req>REQ-PF-6</req>
    [Fact]
    public void REQ_PF_6_when_nothing_has_a_price_the_page_says_to_update_prices()
    {
        _store.Prices.Clear();
        var cut = Open();
        Assert.Equal("5", cut.Find("[data-testid=holding-count]").TextContent.Trim());
        Assert.Equal("0", cut.Find("[data-testid=priced-count]").TextContent.Trim());
        Assert.Contains("No prices are stored yet", cut.Markup);
    }
    /// <req>REQ-L10N-2</req>
    [Fact]
    public void REQ_L10N_2_count_and_split_follow_the_chosen_language()
    {
        Services.GetRequiredService<CultureState>().Set("zh-TW");
        var cut = Open();
        Assert.Contains("個股 3 檔 · ETF 2 檔", cut.Markup);
        Assert.Contains("無報價 2 檔", cut.Markup);
        Assert.Contains("持股檔數", cut.Markup);
    }
    /// <req>REQ-NFR-5</req>
    [Fact]
    public void REQ_NFR_5_refresh_button_asks_for_a_normal_refresh_and_is_disabled_while_running()
    {
        var cut = Open();
        cut.Find("button.action-btn").Click();
        Assert.Equal(1, _refresher.Calls);
        Assert.False(_refresher.LastForce);
        _refresher.IsRunning = true;
        cut.Render();
        Assert.True(cut.Find("button.action-btn").HasAttribute("disabled"));
    }
    /// <req>REQ-PF-5</req>
    [Fact]
    public void REQ_PF_5_page_reloads_when_a_refresh_finishes()
    {
        var cut = Open();
        _store.Prices.Add(new TwStock.Core.Models.DailyPrice("1234", FakeStore.Day, 10, 10, 10, 10, 1, 0m, "test"));
        _refresher.RaiseChanged();
        cut.WaitForAssertion(() => Assert.Equal("4", cut.Find("[data-testid=priced-count]").TextContent.Trim()));
    }
}
