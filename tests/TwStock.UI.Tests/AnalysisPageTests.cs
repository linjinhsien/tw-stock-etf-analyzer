using System.Globalization;
using System.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using TwStock.Core.Abstractions;
using TwStock.Core.Analysis;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Reports;
using TwStock.UI.Localization;
using TwStock.UI.Pages;
using TwStock.UI.Reports;

namespace TwStock.UI.Tests;

/// <summary>Analysis page: search, date range, eight tabs, charts, ETF fundamentals and report copy.</summary>
public sealed class AnalysisPageTests : BunitContext
{
    private const string ModulePath = "./_content/TwStock.UI/js/chartInterop.js";
    private readonly FakeAnalysisService _service = new();
    private readonly CultureState _culture;

    public AnalysisPageTests()
    {
        Services.AddTwStockUi();
        Services.AddSingleton<TimeProvider>(new FixedTime(new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.FromHours(8))));
        Services.AddSingleton<IAnalysisService>(_service);
        JSInterop.Mode = JSRuntimeMode.Loose;
        _culture = Services.GetRequiredService<CultureState>();
        _culture.Set("en-US");
    }

    private IRenderedComponent<Analysis> Open(string? code = null) =>
        Render<Analysis>(p => p.Add(x => x.Code, code));

    private static string Text(IRenderedComponent<Analysis> cut, string testId) =>
        cut.Find($"[data-testid={testId}]").TextContent.Trim();

    // ---------- tabs (REQ-UI-2) ----------

    /// <req>REQ-UI-2</req>
    [Theory]
    [InlineData("en-US", new[] { "Overview", "Technical table", "KD", "MACD", "Elliott wave", "Alerts", "Chip analysis", "Report" })]
    [InlineData("zh-TW", new[] { "總覽", "技術指標表", "KD", "MACD", "艾略特波浪", "智慧警示", "籌碼分析", "分析報告" })]
    public void REQ_UI_2_page_has_eight_tabs_in_order(string culture, string[] labels)
    {
        _culture.Set(culture);
        var cut = Open("2330");
        Assert.Equal(labels, cut.FindAll("[role=tab]").Select(t => t.TextContent.Trim()));
    }

    /// <req>REQ-UI-2</req>
    [Fact]
    public void REQ_UI_2_clicking_a_tab_shows_its_panel_and_marks_only_that_tab_selected()
    {
        var cut = Open("2330");
        foreach (var tab in Enum.GetValues<AnalysisTab>())
        {
            cut.Find($"[data-testid=tab-{tab}]").Click();
            Assert.Single(cut.FindAll($"[data-testid=panel-{tab}]"));
            var selected = cut.FindAll("[role=tab]").Where(t => t.GetAttribute("aria-selected") == "true").ToList();
            var only = Assert.Single(selected);
            Assert.Equal($"tab-{tab}", only.GetAttribute("data-testid"));
            Assert.Contains("active", only.ClassList);
            Assert.Single(cut.FindAll(".tab-btn.active[role=tab]"));
        }
    }

    // ---------- ETF (REQ-INS-9, REQ-INS-5) ----------

    /// <req>REQ-INS-9</req>
    /// <req>REQ-INS-5</req>
    [Theory]
    [InlineData("0050")]
    [InlineData("00679B")]
    public void REQ_INS_9_an_etf_shows_not_applicable_for_pe_and_eps_and_keeps_every_tab(string code)
    {
        var cut = Open(code);
        Assert.Equal("N/A for ETF", Text(cut, "pe"));
        Assert.Equal("N/A for ETF", Text(cut, "eps"));
        Assert.Empty(cut.FindAll("[data-testid=pb]"));
        Assert.Single(cut.FindAll(".price-card .etf-tag"));
        Assert.Equal(8, cut.FindAll("[role=tab]").Count);

        cut.Find("[data-testid=tab-Kd]").Click();
        Assert.Single(cut.FindAll("[data-testid=panel-Kd] canvas"));
        cut.Find("[data-testid=tab-Alerts]").Click();
        Assert.NotEmpty(cut.FindAll(".alert-item"));
        cut.Find("[data-testid=tab-Chip]").Click();
        Assert.NotEmpty(cut.FindAll("[data-testid=panel-Chip] tbody tr"));
        cut.Find("[data-testid=tab-Report]").Click();
        Assert.Contains(code, Text(cut, "report-text"), StringComparison.Ordinal);
    }

    /// <req>REQ-INS-9</req>
    [Fact]
    public void REQ_INS_9_a_stock_shows_pe_and_estimated_eps()
    {
        var cut = Open("2330");
        Assert.Equal("20.00", Text(cut, "pe"));
        Assert.Equal(_service.Results["2330"].Eps!.Value.ToString("N2", CultureInfo.CurrentCulture), Text(cut, "eps"));
        Assert.DoesNotContain("N/A for ETF", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".price-card .etf-tag"));
    }

    // ---------- search (REQ-INS-10) ----------

    /// <req>REQ-INS-10</req>
    [Fact]
    public void REQ_INS_10_empty_search_shows_the_hint_and_no_analysis()
    {
        var cut = Open();
        Assert.Contains("Type a code", Text(cut, "search-hint"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[role=tab]"));
        Assert.Empty(_service.Requests);
    }

    /// <req>REQ-INS-10</req>
    [Fact]
    public void REQ_INS_10_typing_shows_suggestions_with_the_market_and_choosing_one_navigates()
    {
        var cut = Open();
        cut.Find("[data-testid=search-input]").Input("00");
        Assert.Contains("TWSE", Text(cut, "suggest-0050"), StringComparison.Ordinal);
        Assert.Contains("TPEx", Text(cut, "suggest-00679B"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=suggest-2330]"));

        cut.Find("[data-testid=suggest-00679B]").Click();
        Assert.EndsWith("/analysis/00679B", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    /// <req>REQ-INS-10</req>
    [Fact]
    public void REQ_INS_10_enter_picks_the_exact_code_match()
    {
        var cut = Open();
        var input = cut.Find("[data-testid=search-input]");
        input.Input("2330");
        cut.Find("[data-testid=search-input]").KeyDown("Enter");
        Assert.EndsWith("/analysis/2330", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    /// <req>REQ-INS-10</req>
    [Fact]
    public void REQ_INS_10_unknown_code_shows_not_found()
    {
        var cut = Open("9999");
        Assert.Contains("No stock or ETF with code 9999 was found.", cut.Find("[data-state=empty]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[role=tab]"));
    }

    // ---------- date range (REQ-DAT-8) ----------

    /// <req>REQ-DAT-8</req>
    [Fact]
    public void REQ_DAT_8_presets_ask_for_the_expected_range_and_six_months_is_the_default()
    {
        var today = new DateOnly(2026, 12, 1);
        var cut = Open("2330");
        Assert.Equal(new AnalysisRequest("2330", new DateOnly(2026, 6, 1), today), _service.Requests[^1]);
        Assert.Contains("active", cut.Find("[data-testid=range-SixMonths]").ClassList);

        (DateRangePreset Preset, DateOnly From)[] expected =
        [
            (DateRangePreset.OneMonth, new DateOnly(2026, 11, 1)),
            (DateRangePreset.ThreeMonths, new DateOnly(2026, 9, 1)),
            (DateRangePreset.SixMonths, new DateOnly(2026, 6, 1)),
            (DateRangePreset.TwelveMonths, new DateOnly(2025, 12, 1)),
        ];
        foreach (var (preset, from) in expected)
        {
            cut.Find($"[data-testid=range-{preset}]").Click();
            Assert.Equal(new AnalysisRequest("2330", from, today), _service.Requests[^1]);
            Assert.Contains("active", cut.Find($"[data-testid=range-{preset}]").ClassList);
        }
    }

    /// <req>REQ-DAT-8</req>
    [Fact]
    public void REQ_DAT_8_custom_range_is_applied_and_an_inverted_range_is_rejected()
    {
        var cut = Open("2330");
        var before = _service.Requests.Count;
        cut.Find("[data-testid=range-Custom]").Click();
        Assert.Equal(before, _service.Requests.Count);

        cut.Find("[data-testid=range-from]").Change("2026-11-10");
        cut.Find("[data-testid=range-to]").Change("2026-11-01");
        cut.Find("[data-testid=range-apply]").Click();
        Assert.Equal("The end date is before the start date.", Text(cut, "range-invalid"));
        Assert.Equal(before, _service.Requests.Count);

        cut.Find("[data-testid=range-to]").Change("2026-11-30");
        cut.Find("[data-testid=range-apply]").Click();
        Assert.Empty(cut.FindAll("[data-testid=range-invalid]"));
        Assert.Equal(new AnalysisRequest("2330", new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 30)), _service.Requests[^1]);
    }

    // ---------- charts and table (REQ-TA-7, REQ-TA-8) ----------

    /// <req>REQ-TA-7</req>
    [Fact]
    public void REQ_TA_7_overview_kd_and_macd_tabs_each_draw_a_chart()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("render", _ => true).SetVoidResult();
        module.SetupVoid("destroy", _ => true).SetVoidResult();
        var cut = Open("2330");
        Assert.Single(cut.FindAll("[data-testid=panel-Overview] canvas"));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["render"]));

        cut.Find("[data-testid=tab-Kd]").Click();
        Assert.Single(cut.FindAll("[data-testid=panel-Kd] canvas"));
        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["render"].Count));

        cut.Find("[data-testid=tab-Macd]").Click();
        Assert.Single(cut.FindAll("[data-testid=panel-Macd] canvas"));
        cut.WaitForAssertion(() => Assert.Equal(3, module.Invocations["render"].Count));
    }

    /// <req>REQ-TA-8</req>
    [Fact]
    public void REQ_TA_8_table_tab_lists_indicators_newest_first()
    {
        var cut = Open("2330");
        cut.Find("[data-testid=tab-Table]").Click();
        var headers = cut.FindAll("[data-testid=panel-Table] th").Select(h => h.TextContent.Trim()).ToList();
        Assert.Equal("Date", headers[0]);
        Assert.Contains("MA20", headers);
        Assert.Contains("K", headers);
        var dates = cut.FindAll("[data-testid=panel-Table] tbody tr td:first-child").Select(td => td.TextContent.Trim()).ToList();
        Assert.Equal("2026/08/19", dates[0]);
        Assert.True(string.CompareOrdinal(dates[0], dates[1]) > 0);
    }

    /// <req>REQ-TA-7</req>
    /// <req>REQ-TA-2</req>
    [Fact]
    public void REQ_TA_7_a_short_series_states_the_minimum_points()
    {
        var cut = Open("1101");
        Assert.Contains("MA20: needs at least 20 points, have 10.", cut.FindAll("[data-testid=insufficient]").Select(p => p.TextContent.Trim()));
    }

    // ---------- report (REQ-RPT-3) ----------

    /// <req>REQ-RPT-3</req>
    /// <req>REQ-RPT-2</req>
    [Fact]
    public void REQ_RPT_3_copy_puts_exactly_the_displayed_report_on_the_clipboard()
    {
        var clipboard = JSInterop.SetupVoid("navigator.clipboard.writeText", _ => true);
        clipboard.SetVoidResult();
        var cut = Open("2330");
        cut.Find("[data-testid=tab-Report]").Click();
        var expected = Services.GetRequiredService<ReportFormatter>().Format(_service.Results["2330"].Report!);
        var shown = cut.Find("[data-testid=report-text]").TextContent;
        Assert.Equal(expected.ReplaceLineEndings("\n"), shown.ReplaceLineEndings("\n"));
        Assert.EndsWith("Not investment advice.", shown.TrimEnd(), StringComparison.Ordinal);

        cut.Find("[data-testid=report-copy]").Click();
        var call = Assert.Single(clipboard.Invocations);
        Assert.Equal(expected, call.Arguments[0]);
        Assert.Equal("Report copied to the clipboard.", Text(cut, "copy-status"));
    }

    /// <req>REQ-RPT-3</req>
    [Fact]
    public void REQ_RPT_3_a_failing_clipboard_shows_an_error_instead_of_throwing()
    {
        JSInterop.SetupVoid("navigator.clipboard.writeText", _ => true).SetException(new JSException("denied"));
        var cut = Open("2330");
        cut.Find("[data-testid=tab-Report]").Click();
        cut.Find("[data-testid=report-copy]").Click();
        Assert.Equal("Could not copy to the clipboard.", Text(cut, "copy-status"));
    }

    // ---------- language and formats (REQ-L10N-4) ----------

    /// <req>REQ-L10N-4</req>
    [Fact]
    public void REQ_L10N_4_zh_tw_uses_slash_dates_grouped_prices_and_chinese_labels()
    {
        _culture.Set("zh-TW");
        var cut = Open("2330");
        Assert.Equal("1,234.50", cut.Find(".price-card .card-value").TextContent.Trim());
        Assert.Equal("上市（TWSE）", Text(cut, "market"));
        cut.Find("[data-testid=tab-Table]").Click();
        Assert.Equal("日期", cut.FindAll("[data-testid=panel-Table] th")[0].TextContent.Trim());
        Assert.Equal("2026/08/19", cut.Find("[data-testid=panel-Table] tbody tr td").TextContent.Trim());
        cut.Find("[data-testid=tab-Report]").Click();
        Assert.Contains("複製報告", Text(cut, "report-copy"), StringComparison.Ordinal);
    }

    // ---------- loading order ----------

    /// <req>REQ-INS-10</req>
    [Fact]
    public void A_slow_earlier_analysis_does_not_overwrite_a_newer_one()
    {
        var slow = new TaskCompletionSource<AnalysisResult>();
        _service.Pending["2330"] = slow;
        var cut = Open("2330");
        cut.Render(p => p.Add(x => x.Code, "0050"));
        cut.WaitForAssertion(() => Assert.Equal("N/A for ETF", Text(cut, "pe")));
        slow.SetResult(_service.Results["2330"]);
        cut.WaitForAssertion(() => Assert.Equal("N/A for ETF", Text(cut, "pe")));
        Assert.Contains("0050", cut.Find(".price-card .card-title").TextContent, StringComparison.Ordinal);
    }

    // ---------- resources ----------

    public static TheoryData<string> PageKeys()
    {
        var keys = new TheoryData<string>();
        foreach (var tab in Enum.GetNames<AnalysisTab>())
        {
            keys.Add($"Analysis_Tab_{tab}");
        }

        foreach (var preset in Enum.GetNames<DateRangePreset>())
        {
            keys.Add($"Analysis_Range_{preset}");
        }

        foreach (var market in Enum.GetNames<Market>())
        {
            keys.Add($"Market_{market}");
        }

        foreach (var stance in Enum.GetNames<ReportStance>())
        {
            keys.Add($"Report_Stance_{stance}");
        }

        string[] fixedKeys =
        [
            "Analysis_SearchPlaceholder", "Analysis_SearchHint", "Analysis_NoSuggestion", "Analysis_NotFound", "Analysis_Run",
            "Analysis_Market", "Analysis_Range", "Analysis_From", "Analysis_To", "Analysis_Apply", "Analysis_RangeInvalid",
            "Analysis_Insufficient", "Analysis_Score", "Analysis_Stance", "Analysis_Sources", "Analysis_Warnings",
            "Analysis_Eps", "Analysis_EpsEstimated", "Analysis_Pb", "Analysis_Yield", "Etf_NotApplicable",
            "Analysis_Resistance", "Analysis_Support", "Analysis_Chart_Price", "Analysis_Chart_Kd", "Analysis_Chart_Macd",
            "Analysis_Chip_Foreign", "Analysis_Chip_Trust", "Analysis_Chip_Dealer", "Analysis_Chip_Total", "Analysis_Chip_Score",
            "Analysis_Wave_Trend", "Analysis_Wave_Current", "Analysis_Wave_Start", "Analysis_Wave_End", "Analysis_Wave_Rules",
            "Report_Copy", "Report_Copied", "Report_CopyFailed", "Nav_Analysis", "Col_PE",
            "Col_Date", "Col_High", "Col_Low", "Col_Close", "Col_Volume", "Col_Ma5", "Col_Ma10", "Col_Ma20", "Col_Ma60",
            "Col_Rsi", "Col_K", "Col_D", "Col_Dif", "Col_Signal", "Col_Histogram", "Col_Upper", "Col_Lower",
        ];
        foreach (var key in fixedKeys)
        {
            keys.Add(key);
        }

        return keys;
    }

    /// <req>REQ-L10N-4</req>
    /// <req>REQ-L10N-10</req>
    [Theory]
    [MemberData(nameof(PageKeys))]
    public void Analysis_page_text_exists_in_both_languages(string key)
    {
        var manager = new ResourceManager(SharedResource.BaseName, typeof(SharedResource).Assembly);
        Assert.Contains(key, ResourceKeyAudit.ReadKeys(manager, CultureInfo.InvariantCulture));
        Assert.Contains(key, ResourceKeyAudit.ReadKeys(manager, CultureInfo.GetCultureInfo("zh-TW")));
    }

    // ---------- fakes ----------

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }

    private sealed class FakeAnalysisService : IAnalysisService
    {
        private static readonly Instrument[] All =
        [
            new("2330", "TSMC", Market.Twse, InstrumentType.Stock),
            new("1101", "Taiwan Cement", Market.Twse, InstrumentType.Stock),
            new("0050", "Yuanta Taiwan 50", Market.Twse, InstrumentType.Etf),
            new("00679B", "Yuanta US Treasury 20+", Market.Tpex, InstrumentType.Etf),
        ];

        public FakeAnalysisService()
        {
            Results = new Dictionary<string, AnalysisResult>(StringComparer.Ordinal)
            {
                ["2330"] = Build(All[0], 80),
                ["1101"] = Build(All[1], 10),
                ["0050"] = Build(All[2], 80),
                ["00679B"] = Build(All[3], 80),
            };
        }

        public Dictionary<string, AnalysisResult> Results { get; }

        public Dictionary<string, TaskCompletionSource<AnalysisResult>> Pending { get; } = new(StringComparer.Ordinal);

        public List<AnalysisRequest> Requests { get; } = [];

        public Task<IReadOnlyList<Instrument>> SearchAsync(string query, CancellationToken ct = default) =>
            Task.FromResult(InstrumentSearch.Suggest(All, query));

        public Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);
            if (Pending.Remove(request.Code, out var pending))
            {
                return pending.Task;
            }

            return Task.FromResult(Results.TryGetValue(request.Code, out var r) ? r : new AnalysisResult());
        }

        private static AnalysisResult Build(Instrument instrument, int days)
        {
            var start = new DateOnly(2026, 6, 1);
            var prices = Enumerable.Range(0, days).Select(i =>
            {
                var close = 1200m + (i % 11 * 6) - (i % 5 * 4) + i;
                return new DailyPrice(instrument.Code, start.AddDays(i), close - 3, close + 8, close - 8, close, 20_000 + (i % 7 * 3_000), 2m, "TWSE");
            }).ToList();
            var series = PriceSeries.From(prices);
            var set = IndicatorCalculator.Calculate(series);
            var latest = IndicatorSnapshot.At(set, series.Count - 1);
            var flows = Enumerable.Range(0, 20)
                .Select(i => new InstitutionalFlow(instrument.Code, new DateOnly(2026, 8, 1).AddDays(i), 1_000_000 - i * 70_000, 50_000, -10_000))
                .ToList();
            var wave = ElliottWave.Analyze(series);
            var alerts = AlertEngine.EvaluateHistory(set);
            if (alerts.Count == 0)
            {
                alerts = [new Alert(series.Dates[^1], AlertRule.KdOverbought, AlertKind.Warning, 1, [85m, 82m])];
            }

            var valuation = instrument.IsEtf ? null : new StockValuation(new DateOnly(2026, 8, 19), instrument.Code, instrument.Name, 20m, 2.1m, 5.5m);
            return new AnalysisResult
            {
                Instrument = instrument,
                Prices = prices,
                Indicators = set,
                Latest = latest,
                Score = TechnicalScore.Calculate(latest),
                Alerts = alerts,
                Wave = wave,
                Flows = flows,
                Chip = ChipAnalysis.Rate(flows),
                Report = ReportGenerator.Generate(new ReportInput(instrument, set, flows, wave)),
                Valuation = valuation,
                Eps = valuation is null ? null : prices[^1].Close / 20m,
                Price = 1234.5m,
                Change = 12m,
                ChangePercent = 0.98m,
                Sources = ["TWSE"],
            };
        }
    }
}
