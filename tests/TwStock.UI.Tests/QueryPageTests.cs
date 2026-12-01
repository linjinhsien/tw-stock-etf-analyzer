using Microsoft.Extensions.DependencyInjection;
using TwStock.Query;
using TwStock.UI.Localization;
using TwStock.UI.Pages;
using QueryPage = TwStock.UI.Pages.Query;
namespace TwStock.UI.Tests;
/// <summary>Query console page against an in-memory data source with invented rows (REQ-TST-2).</summary>
public sealed class QueryPageTests : BunitContext
{
    private readonly FakeQuerySource _data = new();
    public QueryPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddTwStockUi();
        Services.AddSingleton(new QueryEngine(_data));
        Services.GetRequiredService<CultureState>().Set("en-US");
    }
    private static int SampleIndex(string titleKey) => QuerySamples.All.ToList().FindIndex(s => s.TitleKey == titleKey);
    private async Task<IRenderedComponent<QueryPage>> RunAsync(string? sampleKey = null, string? text = null)
    {
        var cut = Render<QueryPage>();
        if (sampleKey is not null)
        {
            cut.Find("select").Change(SampleIndex(sampleKey).ToString());
        }
        if (text is not null)
        {
            cut.Find("textarea").Input(text);
        }
        cut.Find("button.action-btn").Click();
        await cut.WaitForAssertionAsync(() => Assert.NotEmpty(cut.FindAll("[data-testid=query-status]")), TimeSpan.FromSeconds(60));
        return cut;
    }
    private static string Status(IRenderedComponent<QueryPage> cut) => cut.Find("[data-testid=query-status]").TextContent;
    /// <req>REQ-QRY-14</req>
    /// <req>REQ-UI-1</req>
    [Fact]
    public void REQ_QRY_14_lists_every_built_in_sample_and_starts_with_the_first_one()
    {
        var cut = Render<QueryPage>();
        Assert.Equal(QuerySamples.All.Count + 1, cut.FindAll("select option").Count);
        // HTML parsing turns CRLF into LF, so compare line endings-insensitively.
        Assert.Equal(QuerySamples.All[0].Code.ReplaceLineEndings("\n"), (cut.Find("textarea").GetAttribute("value") ?? cut.Find("textarea").TextContent).ReplaceLineEndings("\n"));
        Assert.Empty(cut.FindAll("[data-testid=query-status]"));
    }
    /// <req>REQ-QRY-14</req>
    [Fact]
    public void REQ_QRY_14_choosing_a_sample_loads_its_text_into_the_editor()
    {
        var cut = Render<QueryPage>();
        cut.Find("select").Change(SampleIndex("QuerySample_HoldingCount").ToString());
        Assert.Contains("Holdings.Count()", cut.Find("textarea").GetAttribute("value") ?? cut.Find("textarea").TextContent);
    }
    /// <req>REQ-QRY-3</req>
    /// <req>REQ-QRY-7</req>
    [Fact]
    public async Task REQ_QRY_7_a_sequence_is_shown_as_a_table_with_one_column_per_property()
    {
        var cut = await RunAsync("QuerySample_HighYield");
        Assert.Contains("Done", Status(cut));
        Assert.Contains("2 rows", Status(cut));
        var headers = cut.FindAll("th button").Select(b => b.TextContent.Trim().TrimEnd('▲', '▼', ' ')).ToList();
        Assert.Equal(["Date", "Code", "Name", "PEratio", "DividendYield", "PBratio"], headers);
        // Sorted by yield, highest first, by the query itself.
        Assert.Equal(["1111", "2222"], cut.FindAll("tbody tr").Select(r => r.QuerySelectorAll("td")[1].TextContent.Trim()));
    }
    /// <req>REQ-QRY-3</req>
    /// <req>REQ-QRY-15</req>
    [Fact]
    public async Task REQ_QRY_15_the_requirement_example_runs_from_the_editor()
    {
        const string query = "from s in STOCKJSONs where s.PEratio < 30 && s.DividendYield > 5 orderby s.DividendYield descending select s";
        var cut = await RunAsync(text: query);
        Assert.Equal(["1111", "2222"], cut.FindAll("tbody tr").Select(r => r.QuerySelectorAll("td")[1].TextContent.Trim()));
    }
    /// <req>REQ-QRY-3</req>
    /// <req>REQ-PF-12</req>
    [Fact]
    public async Task REQ_QRY_3_result_headers_sort_the_displayed_rows()
    {
        var cut = await RunAsync("QuerySample_HighYield");
        cut.FindAll("th button").Single(b => b.TextContent.Trim().StartsWith("DividendYield", StringComparison.Ordinal)).Click();   // numeric: descending first
        Assert.Equal(["1111", "2222"], cut.FindAll("tbody tr").Select(r => r.QuerySelectorAll("td")[1].TextContent.Trim()));
        cut.FindAll("th button").Single(b => b.TextContent.Trim().StartsWith("DividendYield", StringComparison.Ordinal)).Click();
        Assert.Equal(["2222", "1111"], cut.FindAll("tbody tr").Select(r => r.QuerySelectorAll("td")[1].TextContent.Trim()));
    }
    /// <req>REQ-QRY-7</req>
    [Fact]
    public async Task REQ_QRY_7_a_scalar_is_shown_as_a_single_value()
    {
        var cut = await RunAsync("QuerySample_HoldingCount");
        Assert.Equal("3", cut.Find("[data-testid=query-scalar]").TextContent.Trim());
        Assert.Empty(cut.FindAll("table"));
    }
    /// <req>REQ-QRY-5</req>
    [Fact]
    public async Task REQ_QRY_5_a_compile_error_shows_line_and_column_and_no_table()
    {
        var cut = await RunAsync(text: "var a = 1;\nvar b = missing + a;\nb");
        Assert.Contains("The query has errors", Status(cut));
        Assert.Contains("Line 2, column 9", cut.Markup);
        Assert.Contains("missing", cut.Markup);
        Assert.Empty(cut.FindAll("table"));
        Assert.Null(_data.LastInMemory);   // never ran
    }
    /// <req>REQ-QRY-9</req>
    /// <req>REQ-SEC-1</req>
    [Fact]
    public async Task REQ_QRY_9_blocked_apis_are_reported_and_not_run()
    {
        var cut = await RunAsync(text: "System.IO.File.Exists(\"x\")");
        Assert.Contains("not allowed", Status(cut));
        Assert.Empty(cut.FindAll("[data-testid=query-scalar]"));
        Assert.Null(_data.LastInMemory);
    }
    /// <req>REQ-QRY-6</req>
    [Fact]
    public async Task REQ_QRY_6_a_run_time_error_is_shown_with_its_message()
    {
        var cut = await RunAsync(text: "Holdings.First(h => h.Code == \"0000\")");
        Assert.Contains("failed while running", Status(cut));
        Assert.NotEmpty(cut.FindAll("p.state-error"));
        Assert.Empty(cut.FindAll("table"));
    }
    /// <req>REQ-NFR-5</req>
    [Fact]
    public async Task REQ_NFR_5_an_empty_query_text_gives_a_no_result_state()
    {
        var cut = await RunAsync(text: "   ");
        Assert.Contains("No result", Status(cut));
    }
    /// <req>REQ-STO-5</req>
    [Fact]
    public async Task REQ_STO_5_run_in_memory_checkbox_is_passed_to_the_data_source()
    {
        var cut = Render<QueryPage>();
        await RunWith(cut);
        Assert.False(_data.LastInMemory);
        cut.Find("input[type=checkbox]").Change(true);
        await RunWith(cut);
        // The previous result is still on screen, so wait for the second run to reach the data source.
        await cut.WaitForAssertionAsync(() => Assert.True(_data.LastInMemory), TimeSpan.FromSeconds(60));
    }
    private static async Task RunWith(IRenderedComponent<QueryPage> cut)
    {
        cut.Find("textarea").Input("Holdings.Count()");
        cut.Find("button.action-btn").Click();
        await cut.WaitForAssertionAsync(() => Assert.Equal("3", cut.Find("[data-testid=query-scalar]").TextContent.Trim()), TimeSpan.FromSeconds(60));
    }
    /// <req>REQ-QRY-14</req>
    /// <req>REQ-L10N-2</req>
    [Fact]
    public async Task REQ_L10N_2_status_and_diagnostics_follow_the_chosen_language()
    {
        Services.GetRequiredService<CultureState>().Set("zh-TW");
        var cut = await RunAsync(text: "var a = 1;\nvar b = missing + a;\nb");
        Assert.Contains("查詢有錯誤", Status(cut));
        Assert.Contains("第 2 行第 9 欄", cut.Markup);
    }
    /// <req>REQ-NFR-6</req>
    [Fact]
    public void REQ_NFR_6_run_is_a_labelled_button_and_the_shortcut_is_explained()
    {
        var cut = Render<QueryPage>();
        Assert.Equal("Run", cut.Find("button.action-btn").TextContent.Trim());
        Assert.Contains("F5 or Ctrl+Enter", cut.Markup);
        Assert.False(string.IsNullOrWhiteSpace(cut.Find("textarea").GetAttribute("aria-label")));
    }
}
