using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Models;
using TwStock.UI.Localization;
using TwStock.UI.Pages;

namespace TwStock.UI.Tests;

/// <summary>Portfolio page with intraday quotes from the QuoteHub (REQ-DAT-9). Values are invented.</summary>
public sealed class PortfolioLiveTests : BunitContext
{
    private static readonly DateTimeOffset Session = new(2026, 12, 1, 10, 15, 0, TimeSpan.FromHours(8));
    private readonly FakeStore _store = FakeStore.Sample();

    public PortfolioLiveTests()
    {
        Services.AddTwStockUi();
        Services.AddSingleton<TwStock.Core.Abstractions.IMarketDataRefresher>(new FakeRefresher());
        Services.AddSingleton(_ => _store.Service());
        Services.AddSingleton(_store.Hub);
        Services.GetRequiredService<CultureState>().Set("en-US");
    }

    private static RealtimeQuote Live(string code, decimal last, decimal prev) =>
        new(code, "live name", Market.Twse, last, prev, null, null, null, 1000, null, null, Session);

    private static string? Cell(IRenderedComponent<Portfolio> cut, string code, int column) =>
        cut.FindAll("tbody tr").Single(r => r.QuerySelector("td")!.TextContent.Trim() == code).QuerySelectorAll("td")[column].TextContent.Trim();

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_without_live_quotes_the_page_says_closing_prices_are_shown()
    {
        var cut = Render<Portfolio>();

        Assert.Contains("Showing the latest closing prices", cut.Find("[data-testid=live-status]").TextContent);
        Assert.Equal("600.00", Cell(cut, "2330", 5));
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_new_live_quotes_update_the_page_without_a_reload()
    {
        var cut = Render<Portfolio>();

        _store.Hub.Publish([Live("2330", 612m, 600m)], Session);

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("612.00", Cell(cut, "2330", 5));
            Assert.Equal("+12.00", Cell(cut, "2330", 6));
            Assert.Equal("612,000", Cell(cut, "2330", 7));
            Assert.Contains("Live prices for 1 holdings", cut.Find("[data-testid=live-status]").TextContent);
        });
        Assert.Equal("Sample Chip", Cell(cut, "2330", 1)); // the instrument-list name, not the feed's
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_a_live_quote_prices_a_holding_that_had_no_stored_price()
    {
        var cut = Render<Portfolio>();
        Assert.Equal("3", cut.Find("[data-testid=priced-count]").TextContent.Trim());

        _store.Hub.Publish([Live("1234", 50m, 49m)], Session);

        cut.WaitForAssertion(() => Assert.Equal("4", cut.Find("[data-testid=priced-count]").TextContent.Trim()));
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_feed_errors_are_shown()
    {
        var cut = Render<Portfolio>();

        _store.Hub.ReportError("TWSE MIS: HTTP 503");

        cut.WaitForAssertion(() => Assert.Contains("Live prices could not be updated: TWSE MIS: HTTP 503", cut.Find("[data-testid=live-status]").TextContent));
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_a_quote_from_an_earlier_day_does_not_replace_a_newer_close()
    {
        var old = new RealtimeQuote("2330", "x", Market.Twse, 1m, 1m, null, null, null, 0, null, null, new DateTimeOffset(2026, 11, 27, 13, 30, 0, TimeSpan.FromHours(8)));
        _store.Hub.Publish([old], Session);

        var cut = Render<Portfolio>();

        Assert.Equal("600.00", Cell(cut, "2330", 5));
    }

    /// <req>REQ-NFR-1</req>
    [Fact]
    public void Leaving_the_page_unsubscribes()
    {
        var cut = Render<Portfolio>();
        cut.Instance.Dispose();

        _store.Hub.Publish([Live("2330", 700m, 600m)], Session); // must not throw or render
    }
}
