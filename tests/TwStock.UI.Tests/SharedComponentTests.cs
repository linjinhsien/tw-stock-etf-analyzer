using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;
using TwStock.UI.Components;
using TwStock.UI.Localization;
using TwStock.UI.Pages;

namespace TwStock.UI.Tests;

// CultureState changes process-wide default cultures, so these tests must not run in parallel (see xunit.runner.json).
/// <summary>bUnit tests for the shared components in every state and both languages (REQ-CMP-2, REQ-CMP-3, REQ-CMP-6).</summary>
public sealed class SharedComponentTests : BunitContext
{
    private const string ModulePath = "./_content/TwStock.UI/js/chartInterop.js";
    private readonly CultureState _culture;

    public SharedComponentTests()
    {
        Services.AddTwStockUi();
        JSInterop.Mode = JSRuntimeMode.Loose;
        _culture = Services.GetRequiredService<CultureState>();
    }

    private void Use(string culture) => _culture.Set(culture);

    // ---------- StatePanel (REQ-NFR-5) ----------

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-5</req>
    [Theory]
    [InlineData("zh-TW", ViewState.Loading, "載入中…", "status")]
    [InlineData("zh-TW", ViewState.Empty, "沒有資料。", "status")]
    [InlineData("zh-TW", ViewState.Error, "發生錯誤。", "alert")]
    [InlineData("en-US", ViewState.Loading, "Loading…", "status")]
    [InlineData("en-US", ViewState.Empty, "No data.", "status")]
    [InlineData("en-US", ViewState.Error, "Something went wrong.", "alert")]
    public void REQ_CMP_6_state_panel_shows_loading_empty_and_error(string culture, ViewState state, string text, string role)
    {
        Use(culture);
        var cut = Render<StatePanel>(p => p.Add(x => x.State, state));
        var panel = cut.Find(".state-panel");
        Assert.Contains(text, panel.TextContent);
        Assert.Equal(role, panel.GetAttribute("role"));
    }

    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-5</req>
    /// <req>REQ-NFR-6</req>
    [Fact]
    public void REQ_NFR_5_error_panel_shows_detail_and_retry_button_that_raises_the_callback()
    {
        var retried = 0;
        var cut = Render<StatePanel>(p => p
            .Add(x => x.State, ViewState.Error)
            .Add(x => x.Message, "boom")
            .Add(x => x.OnRetry, EventCallback.Factory.Create(this, () => retried++)));
        Assert.Contains("boom", cut.Find(".state-detail").TextContent);
        cut.Find("button").Click();
        Assert.Equal(1, retried);
    }

    /// <req>REQ-CMP-6</req>
    [Fact]
    public void REQ_CMP_6_ready_state_panel_renders_nothing()
    {
        var cut = Render<StatePanel>(p => p.Add(x => x.State, ViewState.Ready));
        Assert.Empty(cut.Markup.Trim());
    }

    // ---------- ChangeBadge (REQ-TA-4) ----------

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-TA-4</req>
    [Theory]
    [InlineData("zh-TW", "15.00", "1.52", "up", "上漲", "+15.00")]
    [InlineData("zh-TW", "-8.00", "-0.79", "down", "下跌", "-8.00")]
    [InlineData("zh-TW", "0", "0", "flat", "持平", "0.00")]
    [InlineData("en-US", "15.00", "1.52", "up", "Up", "+15.00")]
    [InlineData("en-US", "-8.00", "-0.79", "down", "Down", "-8.00")]
    [InlineData("en-US", "0", "0", "flat", "Unchanged", "0.00")]
    public void REQ_CMP_6_change_badge_up_is_red_down_is_green_flat_is_neutral(
        string culture, string change, string percent, string css, string title, string text)
    {
        Use(culture);
        var cut = Render<ChangeBadge>(p => p
            .Add(x => x.Change, decimal.Parse(change, CultureInfo.InvariantCulture))
            .Add(x => x.Percent, decimal.Parse(percent, CultureInfo.InvariantCulture)));
        var badge = cut.Find(".change-badge");
        Assert.Contains(css, badge.ClassList);
        Assert.Equal(title, badge.GetAttribute("title"));
        Assert.Contains(text, badge.TextContent);
        Assert.Contains("%", badge.TextContent);
    }

    /// <req>REQ-CMP-6</req>
    /// <req>REQ-TA-4</req>
    [Fact]
    public void REQ_TA_4_change_badge_without_values_is_flat_and_shows_a_dash()
    {
        var cut = Render<ChangeBadge>();
        Assert.Contains("flat", cut.Find(".change-badge").ClassList);
        Assert.Contains("—", cut.Markup);
    }

    /// <req>REQ-CMP-6</req>
    [Fact]
    public void REQ_CMP_6_change_badge_uses_percent_alone_when_there_is_no_amount()
    {
        var cut = Render<ChangeBadge>(p => p.Add(x => x.Percent, -2.5m));
        Assert.Contains("down", cut.Find(".change-badge").ClassList);
        Assert.Contains("-2.50%", cut.Markup);
    }

    // ---------- EtfTag ----------

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    [Theory]
    [InlineData("zh-TW")]
    [InlineData("en-US")]
    public void REQ_CMP_6_etf_tag_shows_for_etf_and_not_for_stock(string culture)
    {
        Use(culture);
        var etf = Render<EtfTag>(p => p.Add(x => x.Type, InstrumentType.Etf));
        Assert.Equal("ETF", etf.Find(".etf-tag").TextContent);
        var stock = Render<EtfTag>(p => p.Add(x => x.Type, InstrumentType.Stock));
        Assert.Empty(stock.FindAll(".etf-tag"));
    }

    // ---------- PriceCard ----------

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-TA-4</req>
    [Theory]
    [InlineData("zh-TW", "up")]
    [InlineData("zh-TW", "down")]
    [InlineData("zh-TW", "flat")]
    [InlineData("en-US", "up")]
    [InlineData("en-US", "down")]
    [InlineData("en-US", "flat")]
    public void REQ_CMP_6_price_card_colors_price_by_direction(string culture, string direction)
    {
        Use(culture);
        var (change, percent) = direction switch
        {
            "up" => (SampleData.Up, SampleData.UpPercent),
            "down" => (SampleData.Down, SampleData.DownPercent),
            _ => (0m, 0m),
        };
        var cut = Render<PriceCard>(p => p
            .Add(x => x.Code, "2330").Add(x => x.Name, "台積電")
            .Add(x => x.Price, SampleData.Price).Add(x => x.Change, change).Add(x => x.ChangePercent, percent));
        Assert.Contains(direction, cut.Find(".card-value").ClassList);
        Assert.Contains("1,000.00", cut.Find(".card-value").TextContent);
        Assert.Contains(direction, cut.Find(".change-badge").ClassList);
        Assert.Empty(cut.FindAll(".etf-tag"));
    }

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    [Fact]
    public void REQ_CMP_6_price_card_shows_etf_tag_for_etf()
    {
        var cut = Render<PriceCard>(p => p
            .Add(x => x.Code, "0050").Add(x => x.Type, InstrumentType.Etf).Add(x => x.Price, 40m));
        Assert.Single(cut.FindAll(".etf-tag"));
    }

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-5</req>
    [Theory]
    [InlineData("zh-TW", ViewState.Loading, "載入中")]
    [InlineData("zh-TW", ViewState.Empty, "沒有資料")]
    [InlineData("zh-TW", ViewState.Error, "發生錯誤")]
    [InlineData("en-US", ViewState.Loading, "Loading")]
    [InlineData("en-US", ViewState.Empty, "No data")]
    [InlineData("en-US", ViewState.Error, "Something went wrong")]
    public void REQ_CMP_6_price_card_shows_state_panel_when_not_ready(string culture, ViewState state, string text)
    {
        Use(culture);
        var cut = Render<PriceCard>(p => p.Add(x => x.Code, "2330").Add(x => x.State, state));
        Assert.Contains(text, cut.Find(".state-panel").TextContent);
        Assert.Empty(cut.FindAll(".card-value"));
    }

    // ---------- HoldingRow (REQ-PF-8) ----------

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-PF-8</req>
    [Theory]
    [InlineData("zh-TW", "個股", "ETF")]
    [InlineData("en-US", "Stock", "ETF")]
    public void REQ_PF_8_holding_row_shows_code_name_type_shares_price_change_value_and_weight(string culture, string stockType, string etfType)
    {
        Use(culture);
        var stock = RenderTable(p => p.Add(x => x.Position, SampleData.StockPosition));
        var cells = stock.FindAll("td").Select(c => c.TextContent.Trim()).ToList();
        Assert.Equal(HoldingRow.ColumnCount, cells.Count);
        Assert.Equal("2330", cells[0]);
        Assert.Contains("台積電", cells[1]);
        Assert.Equal(stockType, cells[2]);
        Assert.Equal("2,000", cells[3]);
        Assert.Equal("1,000.00", cells[4]);
        Assert.Contains("+15.00", cells[5]);
        Assert.Equal("2,000,000", cells[6]);
        Assert.Equal("80.0%", cells[7].Replace(" ", string.Empty));
        Assert.Empty(stock.FindAll(".etf-tag"));

        var etf = RenderTable(p => p.Add(x => x.Position, SampleData.EtfPosition));
        Assert.Equal(etfType, etf.FindAll("td")[2].TextContent.Trim());
        Assert.Single(etf.FindAll(".etf-tag"));
        Assert.Contains("down", etf.Find(".change-badge").ClassList);
    }

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-5</req>
    [Theory]
    [InlineData(ViewState.Loading, "loading")]
    [InlineData(ViewState.Empty, "empty")]
    [InlineData(ViewState.Error, "error")]
    public void REQ_CMP_6_holding_row_spans_the_table_for_loading_empty_and_error(ViewState state, string name)
    {
        var cut = RenderTable(p => p.Add(x => x.State, state));
        Assert.Equal(HoldingRow.ColumnCount.ToString(CultureInfo.InvariantCulture), cut.Find("td").GetAttribute("colspan"));
        Assert.Equal(name, cut.Find("tr.holding-row").GetAttribute("data-state"));
    }

    /// <summary>Renders a row inside a table body, as the pages do.</summary>
    private IRenderedComponent<HoldingRow> RenderTable(Action<ComponentParameterCollectionBuilder<HoldingRow>> parameters) =>
        Render<HoldingRow>(parameters);

    // ---------- AlertList (REQ-TA-3) ----------

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-TA-3</req>
    [Theory]
    [InlineData("zh-TW", "KD 超買", "K=85.2，D=80.1")]
    [InlineData("en-US", "KD overbought", "K=85.2, D=80.1")]
    public void REQ_TA_3_alert_list_shows_date_kind_title_and_reason(string culture, string title, string reason)
    {
        Use(culture);
        var cut = Render<AlertList>(p => p.Add(x => x.Alerts, SampleData.Alerts));
        var items = cut.FindAll("li.alert-item");
        Assert.Equal(SampleData.Alerts.Count, items.Count);
        var kd = items.Single(i => i.GetAttribute("data-rule") == "KdOverbought");
        Assert.Contains("kind-warning", kd.ClassList);
        Assert.Contains("priority-2", kd.ClassList);
        Assert.Contains("2025/01/15", kd.TextContent);
        Assert.Contains(title, kd.TextContent);
        Assert.Contains(reason, kd.TextContent);
        Assert.Contains("kind-bullish", items.Single(i => i.GetAttribute("data-rule") == "MaGoldenCross").ClassList);
        Assert.Contains("kind-bearish", items.Single(i => i.GetAttribute("data-rule") == "MacdDeathCross").ClassList);
    }

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-5</req>
    [Theory]
    [InlineData(ViewState.Loading, "loading")]
    [InlineData(ViewState.Error, "error")]
    [InlineData(ViewState.Empty, "empty")]
    [InlineData(ViewState.Ready, "empty")]
    public void REQ_CMP_6_alert_list_shows_panel_when_loading_error_or_no_alerts(ViewState state, string expected)
    {
        var cut = Render<AlertList>(p => p
            .Add(x => x.State, state)
            .Add(x => x.Alerts, state == ViewState.Ready ? [] : SampleData.Alerts));
        Assert.Equal(expected, cut.Find(".state-panel").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll("li"));
    }

    // ---------- DataGrid ----------

    private IRenderedComponent<DataGrid<PositionValuation>> RenderGrid(Action<ComponentParameterCollectionBuilder<DataGrid<PositionValuation>>>? extra = null) =>
        Render<DataGrid<PositionValuation>>(p =>
        {
            p.Add(x => x.Columns, SampleData.GridColumns);
            extra?.Invoke(p);
        });

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    [Theory]
    [InlineData("zh-TW", "輸入文字篩選…")]
    [InlineData("en-US", "Type to filter…")]
    public void REQ_CMP_6_data_grid_renders_headers_rows_and_filter_box(string culture, string placeholder)
    {
        Use(culture);
        var cut = RenderGrid(p => p.Add(x => x.Items, SampleData.Positions));
        Assert.Equal(SampleData.GridColumns.Count, cut.FindAll("th").Count);
        Assert.Contains("2330", cut.Markup);
        Assert.Contains("0050", cut.Markup);
        Assert.Equal(placeholder, cut.Find("input.grid-filter").GetAttribute("placeholder"));
    }

    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-6</req>
    [Fact]
    public void REQ_CMP_6_data_grid_sorts_by_header_button_and_reverses_on_second_click()
    {
        var cut = RenderGrid(p => p.Add(x => x.Items, SampleData.Positions));
        var buttons = cut.FindAll("th button.sort-btn");
        buttons[0].Click(); // text column: ascending
        Assert.Equal("ascending", cut.FindAll("th")[0].GetAttribute("aria-sort"));
        Assert.Equal("0050", FirstCode(cut));
        cut.FindAll("th button.sort-btn")[0].Click();
        Assert.Equal("descending", cut.FindAll("th")[0].GetAttribute("aria-sort"));
        Assert.Equal("2330", FirstCode(cut));
        cut.FindAll("th button.sort-btn")[4].Click(); // numeric column: descending first
        Assert.Equal("2330", FirstCode(cut));
    }

    /// <req>REQ-CMP-6</req>
    [Fact]
    public void REQ_CMP_6_data_grid_filters_rows_and_reports_when_none_match()
    {
        var cut = RenderGrid(p => p.Add(x => x.Items, SampleData.Positions));
        cut.Find("input.grid-filter").Input("0050");
        Assert.Equal("0050", FirstCode(cut));
        Assert.DoesNotContain("2330", cut.Find("tbody").TextContent);
        cut.Find("input.grid-filter").Input("zzz");
        Assert.Equal("nomatch", cut.Find("[data-state=nomatch]").GetAttribute("data-state"));
    }

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-5</req>
    [Theory]
    [InlineData(ViewState.Loading, "loading")]
    [InlineData(ViewState.Error, "error")]
    [InlineData(ViewState.Empty, "empty")]
    public void REQ_CMP_6_data_grid_shows_panel_for_loading_error_and_empty(ViewState state, string expected)
    {
        var cut = RenderGrid(p => p.Add(x => x.State, state));
        Assert.Equal(expected, cut.Find(".state-panel").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll("table"));
    }

    /// <req>REQ-CMP-6</req>
    [Fact]
    public void REQ_CMP_6_data_grid_with_empty_items_shows_the_empty_panel()
    {
        var cut = RenderGrid(p => p.Add(x => x.Items, new List<PositionValuation>()));
        Assert.Equal("empty", cut.Find(".state-panel").GetAttribute("data-state"));
    }

    private static string FirstCode(IRenderedComponent<DataGrid<PositionValuation>> cut) =>
        cut.Find("tbody tr td").TextContent.Trim();

    // ---------- IndicatorChart (REQ-PLT-6, REQ-TA-7) ----------

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-TA-7</req>
    [Theory]
    [InlineData("zh-TW", "圖表：範例價格")]
    [InlineData("en-US", "Chart: Sample prices")]
    public void REQ_TA_7_indicator_chart_renders_a_canvas_and_asks_the_module_to_draw_it(string culture, string label)
    {
        Use(culture);
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("render", _ => true).SetVoidResult();
        var cut = Render<IndicatorChart>(p => p.Add(x => x.Title, culture == "zh-TW" ? "範例價格" : "Sample prices").Add(x => x.Spec, SampleData.Chart));
        var canvas = cut.Find("canvas");
        Assert.Equal(label, canvas.GetAttribute("aria-label"));
        var call = Assert.Single(module.Invocations["render"]);
        Assert.Equal(canvas.Id, call.Arguments[0]);
    }

    /// <req>REQ-CMP-6</req>
    /// <req>REQ-TA-7</req>
    [Fact]
    public async Task REQ_TA_7_indicator_chart_updates_in_place_when_the_spec_changes_and_destroys_on_dispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("render", _ => true).SetVoidResult();
        module.SetupVoid("update", _ => true).SetVoidResult();
        module.SetupVoid("destroy", _ => true).SetVoidResult();
        var cut = Render<IndicatorChart>(p => p.Add(x => x.Spec, SampleData.Chart));
        var changed = SampleData.Chart with { Labels = SampleData.Chart.Labels.Take(10).ToList() };
        cut.Render(p => p.Add(x => x.Spec, changed));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["update"]));
        Assert.Single(module.Invocations["render"]);
        await DisposeComponentsAsync();
        Assert.Single(module.Invocations["destroy"]);
    }

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-5</req>
    [Theory]
    [InlineData(ViewState.Loading, "loading")]
    [InlineData(ViewState.Empty, "empty")]
    [InlineData(ViewState.Error, "error")]
    public void REQ_CMP_6_indicator_chart_shows_panel_instead_of_canvas_when_not_ready(ViewState state, string expected)
    {
        var cut = Render<IndicatorChart>(p => p.Add(x => x.State, state));
        Assert.Equal(expected, cut.Find(".state-panel").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll("canvas"));
    }

    /// <req>REQ-CMP-6</req>
    [Fact]
    public void REQ_CMP_6_indicator_chart_without_series_counts_as_empty()
    {
        var cut = Render<IndicatorChart>(p => p.Add(x => x.Spec, new ChartSpec([], [])));
        Assert.Equal("empty", cut.Find(".state-panel").GetAttribute("data-state"));
    }

    /// <req>REQ-TA-7</req>
    [Fact]
    public void REQ_TA_7_chart_config_has_one_dataset_per_series_and_one_annotation_per_line()
    {
        var config = ChartConfigBuilder.BuildConfig(SampleData.Chart);
        var data = (Dictionary<string, object?>)config["data"]!;
        var datasets = (List<Dictionary<string, object?>>)data["datasets"]!;
        Assert.Equal(["Close", "MA5"], datasets.Select(d => (string)d["label"]!));
        Assert.Equal(30, ((IReadOnlyList<double?>)datasets[0]["data"]!).Count);
        Assert.Equal(4, ((int[])datasets[1]["borderDash"]!)[1]);
        var annotations = (Dictionary<string, object?>)data["annotations"]!;
        Assert.Single(annotations);
    }

    // ---------- QueryEditor (REQ-QRY-3) ----------

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-6</req>
    /// <req>REQ-QRY-3</req>
    [Theory]
    [InlineData("zh-TW", "執行", "取消", "執行中…")]
    [InlineData("en-US", "Run", "Cancel", "Running…")]
    public void REQ_QRY_3_query_editor_ready_empty_running_and_error_states(string culture, string run, string cancel, string running)
    {
        Use(culture);
        var ready = Render<QueryEditor>(p => p.Add(x => x.Code, SampleData.QueryCode));
        Assert.Equal("ready", ready.Find("section").GetAttribute("data-state"));
        Assert.Contains(run, ready.Find("button.action-btn").TextContent);
        Assert.False(ready.Find("button.action-btn").HasAttribute("disabled"));

        var empty = Render<QueryEditor>();
        Assert.Equal("empty", empty.Find("section").GetAttribute("data-state"));
        Assert.True(empty.Find("button.action-btn").HasAttribute("disabled"));

        var busy = Render<QueryEditor>(p => p.Add(x => x.Code, SampleData.QueryCode).Add(x => x.Running, true));
        Assert.Equal("running", busy.Find("section").GetAttribute("data-state"));
        Assert.Contains(running, busy.Find("button.action-btn").TextContent);
        Assert.True(busy.Find("button.action-btn").HasAttribute("disabled"));
        Assert.Contains(cancel, busy.Find("button.lang-btn").TextContent);

        var failed = Render<QueryEditor>(p => p.Add(x => x.Code, SampleData.QueryCode).Add(x => x.Error, SampleData.QueryError));
        Assert.Equal("error", failed.Find("section").GetAttribute("data-state"));
        Assert.Equal(SampleData.QueryError, failed.Find("[role=alert]").TextContent);
    }

    /// <req>REQ-CMP-6</req>
    /// <req>REQ-NFR-6</req>
    /// <req>REQ-QRY-3</req>
    [Fact]
    public void REQ_QRY_3_query_editor_runs_on_button_and_ctrl_enter_and_reports_edits()
    {
        var runs = new List<string>();
        var edits = new List<string>();
        var cut = Render<QueryEditor>(p => p
            .Add(x => x.Code, "Positions")
            .Add(x => x.OnRun, EventCallback.Factory.Create<string>(this, runs.Add))
            .Add(x => x.CodeChanged, EventCallback.Factory.Create<string>(this, edits.Add)));
        cut.Find("button.action-btn").Click();
        cut.Find("textarea").KeyDown(new KeyboardEventArgs { Key = "Enter", CtrlKey = true });
        cut.Find("textarea").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        cut.Find("textarea").Input("Etfs");
        Assert.Equal(["Positions", "Positions"], runs);
        Assert.Equal(["Etfs"], edits);
    }

    /// <req>REQ-CMP-6</req>
    [Fact]
    public void REQ_CMP_6_query_editor_cancel_button_raises_the_callback_while_running()
    {
        var cancelled = 0;
        var cut = Render<QueryEditor>(p => p
            .Add(x => x.Code, "x").Add(x => x.Running, true)
            .Add(x => x.OnCancel, EventCallback.Factory.Create(this, () => cancelled++)));
        cut.Find("button.lang-btn").Click();
        Assert.Equal(1, cancelled);
    }

    // ---------- Catalog (REQ-CMP-1 to REQ-CMP-4) ----------

    /// <req>REQ-CMP-1</req>
    /// <req>REQ-CMP-3</req>
    /// <req>REQ-CMP-6</req>
    [Theory]
    [InlineData("zh-TW", "元件目錄")]
    [InlineData("en-US", "Component catalog")]
    public void REQ_CMP_1_catalog_lists_every_shared_component_in_both_languages(string culture, string title)
    {
        Use(culture);
        var cut = Render<Catalog>();
        Assert.Equal(title, cut.Find("h1").TextContent);
        Assert.Equal(Catalog.ComponentNames.Count, cut.FindAll(".catalog-nav button").Count);
        Assert.Equal(9, Catalog.ComponentNames.Count);
        Assert.Equal(2, cut.FindAll("button[data-culture]").Count);
    }

    /// <summary>REQ-CMP-2: the stories each component must show, by component.</summary>
    public static TheoryData<string, string[]> ExpectedStories => new()
    {
        { "PriceCard", ["up", "down", "flat", "stock", "etf", "loading", "empty", "error"] },
        { "ChangeBadge", ["up", "down", "flat"] },
        { "IndicatorChart", ["ready", "loading", "empty", "error"] },
        { "DataGrid", ["ready", "loading", "empty", "error"] },
        { "AlertList", ["ready", "loading", "empty", "error"] },
        { "EtfTag", ["etf", "stock"] },
        { "HoldingRow", ["stock", "etf", "loading", "empty", "error"] },
        { "QueryEditor", ["ready", "empty", "running", "error"] },
        { "StatePanel", ["loading", "empty", "error"] },
    };

    /// <req>REQ-CMP-2</req>
    /// <req>REQ-CMP-4</req>
    /// <req>REQ-CMP-6</req>
    [Theory]
    [MemberData(nameof(ExpectedStories))]
    public void REQ_CMP_2_catalog_shows_each_component_in_its_states_from_sample_data_only(string component, string[] stories)
    {
        // No provider or repository is registered in this context; rendering would throw if a story needed one.
        var cut = Render<Catalog>();
        cut.Find($".catalog-nav button[data-component={component}]").Click();
        Assert.Equal(stories, cut.FindAll(".catalog-story").Select(s => s.GetAttribute("data-story")));
    }

    /// <req>REQ-CMP-1</req>
    /// <req>REQ-CMP-3</req>
    [Fact]
    public void REQ_CMP_3_every_catalog_component_name_is_localized_in_both_languages()
    {
        var localizer = Services.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>();
        foreach (var culture in new[] { "zh-TW", "en-US" })
        {
            Use(culture);
            foreach (var name in Catalog.ComponentNames)
            {
                Assert.False(localizer[$"Catalog_Component_{name}"].ResourceNotFound, $"{culture}: {name}");
            }
        }
    }

    // ---------- Bundled chart assets (REQ-PLT-6, REQ-SEC-1) ----------

    /// <req>REQ-PLT-6</req>
    [Fact]
    public void REQ_PLT_6_chart_js_and_annotation_plugin_are_bundled_and_the_module_loads_nothing_remote()
    {
        var root = Path.Combine(RepoRoot(), "src", "TwStock.UI", "wwwroot");
        Assert.True(File.Exists(Path.Combine(root, "lib", "chart.umd.js")));
        Assert.True(File.Exists(Path.Combine(root, "lib", "chartjs-plugin-annotation.min.js")));
        Assert.True(File.Exists(Path.Combine(root, "lib", "chart.js.LICENSE.md")));
        var module = File.ReadAllText(Path.Combine(root, "js", "chartInterop.js"));
        Assert.Contains("import '../lib/chart.umd.js'", module, StringComparison.Ordinal);
        Assert.DoesNotContain("http://", module, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://", module, StringComparison.OrdinalIgnoreCase);
        foreach (var name in new[] { "render", "update", "destroy" })
        {
            Assert.Contains($"export function {name}(", module, StringComparison.Ordinal);
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TwStock.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("TwStock.sln not found.");
    }
}