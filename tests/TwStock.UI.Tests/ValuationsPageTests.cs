using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Abstractions;
using TwStock.UI.Localization;
using TwStock.UI.Pages;

namespace TwStock.UI.Tests;

/// <summary>BWIBBU grid page with invented rows (REQ-DAT-5, REQ-UI-1).</summary>
public sealed class ValuationsPageTests : BunitContext
{
    private readonly FakeStore _store = new();

    public ValuationsPageTests()
    {
        Services.AddTwStockUi();
        Services.AddSingleton<IValuationRepository>(_store);
        Services.AddSingleton<IMarketDataRefresher>(new FakeRefresher());
        Services.GetRequiredService<CultureState>().Set("en-US");
        _store.Valuations.AddRange(
        [
            new TwStock.Core.Models.StockValuation(FakeStore.Day, "1111", "Alpha Foods", 12m, 6.5m, 1.1m),
            new TwStock.Core.Models.StockValuation(FakeStore.Day, "2222", "Beta Bank", 25m, 5.2m, 0.9m),
            new TwStock.Core.Models.StockValuation(FakeStore.Day, "3333", "Delta Tech", null, 8m, 3m),
        ]);
    }

    private static List<string> Codes(IRenderedComponent<Valuations> cut) =>
        cut.FindAll("tbody tr td:first-child").Select(td => td.TextContent.Trim()).ToList();

    /// <req>REQ-DAT-5</req>
    /// <req>REQ-UI-1</req>
    [Fact]
    public void REQ_DAT_5_shows_pe_dividend_yield_and_pb_for_each_stock()
    {
        var cut = Render<Valuations>();

        var headers = cut.FindAll("th button").Select(b => b.TextContent.Trim()).ToList();
        Assert.Contains(headers, h => h.StartsWith("P/E", StringComparison.Ordinal));
        Assert.Contains(headers, h => h.StartsWith("Dividend yield", StringComparison.Ordinal));
        Assert.Contains(headers, h => h.StartsWith("P/B", StringComparison.Ordinal));
        Assert.Equal(["1111", "2222", "3333"], Codes(cut));
        Assert.Contains("12.00", cut.Markup);
        Assert.Contains("3 stocks", cut.Find("[data-testid=valuation-count]").TextContent);
    }

    /// <req>REQ-DAT-5</req>
    [Fact]
    public void REQ_DAT_5_clicking_a_column_header_sorts_the_rows()
    {
        var cut = Render<Valuations>();
        var pb = cut.FindAll("th button").Single(b => b.TextContent.Trim().StartsWith("P/B", StringComparison.Ordinal));

        pb.Click();
        Assert.Equal(["3333", "1111", "2222"], Codes(cut));
        cut.FindAll("th button").Single(b => b.TextContent.Trim().StartsWith("P/B", StringComparison.Ordinal)).Click();
        Assert.Equal(["2222", "1111", "3333"], Codes(cut));
    }

    /// <req>REQ-DAT-5</req>
    [Fact]
    public void REQ_DAT_5_the_filter_box_narrows_the_rows()
    {
        var cut = Render<Valuations>();

        cut.Find("input.grid-filter").Input("bank");

        Assert.Equal(["2222"], Codes(cut));
    }

    /// <req>REQ-DAT-5</req>
    [Fact]
    public void REQ_DAT_5_no_stored_snapshot_shows_the_empty_state()
    {
        _store.Valuations.Clear();
        var cut = Render<Valuations>();

        Assert.Single(cut.FindAll("[data-state=empty]"));
    }

    /// <req>REQ-DAT-5</req>
    /// <req>REQ-NFR-5</req>
    [Fact]
    public void REQ_DAT_5_a_storage_failure_shows_the_error_state_with_its_message()
    {
        _store.Failure = new InvalidOperationException("db unavailable");
        var cut = Render<Valuations>();

        Assert.Contains("db unavailable", cut.Find("[data-state=error]").TextContent);
    }
}