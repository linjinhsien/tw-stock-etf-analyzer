using Microsoft.Extensions.DependencyInjection;
using TwStock.Query;
using TwStock.UI.Files;
using TwStock.UI.Localization;
using TwStock.UI.Pages;
using QueryPage = TwStock.UI.Pages.Query;
namespace TwStock.UI.Tests;
/// <summary>Query console page against an in-memory data source with invented rows (REQ-TST-2).</summary>
public sealed class QueryPageTests : BunitContext
{
    private readonly FakeQuerySource _data = new();
    private readonly FakeFileDialogService _files = new();
    private readonly FakeQueryRepository _repo = new();
    public QueryPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddTwStockUi();
        Services.AddSingleton(new QueryEngine(_data));
        Services.AddSingleton(new QueryLibrary(_repo));
        Services.AddSingleton<IFileDialogService>(_files);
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
        Assert.Equal(QuerySamples.All.Count + 1, cut.FindAll(".sample-picker select option").Count);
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
    /// <req>REQ-QRY-3</req>
    [Fact]
    public async Task REQ_QRY_3_the_editor_binds_the_F5_and_Ctrl_Enter_keys_and_the_key_callback_runs_the_query()
    {
        // The key detection itself lives in wwwroot/js/query.js and is checked manually in the app (needs a real WebView).
        var module = JSInterop.SetupModule("./_content/TwStock.UI/js/query.js");
        module.Mode = JSRuntimeMode.Loose;
        var cut = Render<QueryPage>();
        module.VerifyInvoke("bindRunShortcut");

        await cut.InvokeAsync(() => cut.Instance.RunFromShortcut());

        await cut.WaitForAssertionAsync(() => Assert.Contains("Done", Status(cut)), TimeSpan.FromSeconds(60));
    }

    /// <req>REQ-QRY-3</req>
    [Fact]
    public void REQ_QRY_3_the_shortcut_script_handles_F5_and_Ctrl_Enter()
    {
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "TwStock.UI", "wwwroot", "js", "query.js"));
        Assert.Contains("e.key === 'F5'", script);
        Assert.Contains("e.ctrlKey && e.key === 'Enter'", script);
        Assert.Contains("RunFromShortcut", script);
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

    private static string Editor(IRenderedComponent<QueryPage> cut) =>
        (cut.Find("textarea").GetAttribute("value") ?? cut.Find("textarea").TextContent).ReplaceLineEndings("\n");

    private static string Message(IRenderedComponent<QueryPage> cut) => cut.Find("[data-testid=library-message]").TextContent;

    /// <req>REQ-QRY-11</req>
    [Fact]
    public async Task REQ_QRY_11_saves_lists_opens_without_running_overwrites_renames_and_deletes()
    {
        var cut = Render<QueryPage>();
        cut.Find("textarea").Input("Holdings.Count()");
        cut.Find("[data-testid=query-name]").Input("My count");
        cut.Find("[data-testid=save]").Click();
        Assert.Contains("My count", Message(cut));
        Assert.Equal(["My count"], cut.FindAll("[data-testid=saved-list] option").Skip(1).Select(o => o.TextContent));

        // Open it into the editor after changing the text: nothing runs.
        cut.Find("textarea").Input("1 + 1");
        cut.Find("[data-testid=saved-list]").Change("1");
        Assert.Equal("Holdings.Count()", Editor(cut));
        Assert.Empty(cut.FindAll("[data-testid=query-status]"));
        Assert.Null(_data.LastInMemory);

        // Overwrite and rename the same saved query.
        cut.Find("textarea").Input("Instruments.Count()");
        cut.Find("[data-testid=query-name]").Input("Renamed");
        cut.Find("[data-testid=save]").Click();
        var all = await _repo.GetAllAsync();
        Assert.Single(all);
        Assert.Equal(("Renamed", "Instruments.Count()"), (all[0].Name, all[0].Text));

        // Save as new keeps the first.
        cut.Find("[data-testid=save-new]").Click();
        Assert.Equal(2, (await _repo.GetAllAsync()).Count);

        cut.Find("[data-testid=delete]").Click();
        Assert.Single(await _repo.GetAllAsync());
        Assert.Contains("Deleted", Message(cut));
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public async Task REQ_QRY_11_saving_needs_a_name()
    {
        var cut = Render<QueryPage>();
        cut.Find("[data-testid=save]").Click();
        Assert.Contains("name", Message(cut));
        Assert.Empty(await _repo.GetAllAsync());
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public async Task REQ_QRY_11_importing_a_linq_file_loads_and_saves_it_without_running()
    {
        _files.NextOpen = new PickedFile("x.linq", QueryLibrary.ToLinqBytes("高殖利率", "Holdings.Count()"));
        var cut = Render<QueryPage>();
        cut.Find("[data-testid=import]").Click();
        Assert.Equal("Holdings.Count()", Editor(cut));
        Assert.Equal("高殖利率", cut.Find("[data-testid=query-name]").GetAttribute("value"));
        Assert.Equal("高殖利率", Assert.Single(await _repo.GetAllAsync()).Name);
        Assert.Empty(cut.FindAll("[data-testid=query-status]"));
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public async Task REQ_QRY_11_a_refused_import_shows_the_reason_and_changes_nothing()
    {
        _files.NextOpen = new PickedFile("x.exe", "Holdings"u8.ToArray());
        var cut = Render<QueryPage>();
        var before = Editor(cut);
        cut.Find("[data-testid=import]").Click();
        Assert.Contains(".linq", Message(cut));
        Assert.Equal(before, Editor(cut));
        Assert.Empty(await _repo.GetAllAsync());
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public void REQ_QRY_11_exports_the_editor_text_as_a_linq_file()
    {
        var cut = Render<QueryPage>();
        cut.Find("textarea").Input("Holdings.Count()");
        cut.Find("[data-testid=query-name]").Input("a/b?");
        cut.Find("[data-testid=export-linq]").Click();
        var saved = Assert.Single(_files.Saved);
        Assert.Equal(("a_b_", "linq"), (saved.Name, saved.Extension));
        Assert.Equal("Holdings.Count()", QueryLibrary.FromLinq(System.Text.Encoding.UTF8.GetString(saved.Content)).Text);
    }

    /// <req>REQ-QRY-12</req>
    [Fact]
    public async Task REQ_QRY_12_exports_the_shown_result_as_csv_with_bom_and_as_json()
    {
        var cut = await RunAsync("QuerySample_HighYield");
        cut.Find("[data-testid=export-csv]").Click();
        cut.Find("[data-testid=export-json]").Click();
        Assert.Equal(["csv", "json"], _files.Saved.Select(s => s.Extension));
        Assert.Equal([0xEF, 0xBB, 0xBF], _files.Saved[0].Content.Take(3));
        var csv = System.Text.Encoding.UTF8.GetString(_files.Saved[0].Content);
        Assert.Contains("DividendYield", csv);
        Assert.Contains("1111", System.Text.Encoding.UTF8.GetString(_files.Saved[1].Content));
        Assert.Empty(cut.FindAll("[data-testid=export-truncated]"));
    }

    /// <req>REQ-QRY-12</req>
    /// <req>REQ-QRY-16</req>
    [Fact]
    public async Task REQ_QRY_16_says_when_the_export_holds_fewer_rows_than_the_result()
    {
        var cut = await RunAsync(text: "Enumerable.Range(1, 10005).Select(i => new { i })");
        Assert.Contains("10000", cut.Find("[data-testid=export-truncated]").TextContent.Replace(",", ""));
        cut.Find("[data-testid=export-csv]").Click();
        await cut.WaitForAssertionAsync(() => Assert.Single(_files.Saved), TimeSpan.FromSeconds(30));
        var lines = System.Text.Encoding.UTF8.GetString(_files.Saved[0].Content).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(10001, lines.Length);
    }

    /// <req>REQ-QRY-12</req>
    [Fact]
    public async Task REQ_QRY_12_a_cancelled_save_dialog_writes_nothing()
    {
        var cut = await RunAsync("QuerySample_HighYield");
        _files.Cancel = true;
        cut.Find("[data-testid=export-csv]").Click();
        Assert.Empty(_files.Saved);
    }
}
