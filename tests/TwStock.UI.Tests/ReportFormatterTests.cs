using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using TwStock.Core.Analysis;
using TwStock.Core.Models;
using TwStock.Core.Reports;
using TwStock.UI.Localization;
using TwStock.UI.Reports;

namespace TwStock.UI.Tests;

public sealed class ReportFormatterTests : IDisposable
{
    private static readonly Instrument Etf = new("0050", "元大台灣50", Market.Twse, InstrumentType.Etf);
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().AddTwStockUi().BuildServiceProvider();

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (var culture in new[] { "zh-TW", "en-US" })
        {
            foreach (var shape in new[] { "bull", "bear", "flat" })
            {
                data.Add(culture, shape);
            }
        }

        return data;
    }

    private static AnalysisReport Report(string shape)
    {
        Func<int, decimal> close = shape switch
        {
            "bull" => i => 100m + i + (i * i * 0.01m),
            "bear" => i => 160m - i - (i * i * 0.01m),
            _ => _ => 100m,
        };
        var start = new DateOnly(2026, 9, 1);
        var prices = Enumerable.Range(0, 60).Select(i => new DailyPrice(Etf.Code, start.AddDays(i), close(i), close(i) + 1, close(i) - 1, close(i), 1000, null, "t"));
        var set = IndicatorCalculator.Calculate(PriceSeries.From(prices));
        var flows = Enumerable.Range(0, 5).Select(i => new InstitutionalFlow(Etf.Code, start.AddDays(55 + i), shape == "bear" ? -500_000 : 500_000, 0, 0)).ToList();
        return ReportGenerator.Generate(new ReportInput(Etf, set, flows, ElliottWave.Analyze(set.Series, 0.02m)));
    }

    /// <req>REQ-RPT-2</req>
    /// <req>REQ-RPT-3</req>
    /// <req>REQ-L10N-2</req>
    [Theory]
    [MemberData(nameof(Cases))]
    public void Formatted_report_is_fully_localized_and_ends_with_the_disclaimer(string culture, string shape)
    {
        _services.GetRequiredService<CultureState>().Set(culture);
        var text = _services.GetRequiredService<IStringLocalizer<SharedResource>>();
        var report = Report(shape);

        var output = _services.GetRequiredService<ReportFormatter>().Format(report);

        Assert.EndsWith(text["Disclaimer"].Value, output, StringComparison.Ordinal);
        foreach (var prefix in new[] { "Report_", "Alert_", "AlertKind_", "Chip_", "Wave_" })
        {
            Assert.DoesNotContain(prefix, output, StringComparison.Ordinal);
        }

        Assert.All(ReportFormatter.KeysUsedBy(report), key => Assert.False(text[key].ResourceNotFound, $"Missing resource {key} for {culture}"));
    }

    /// <req>REQ-RPT-1</req>
    /// <req>REQ-L10N-1</req>
    [Fact]
    public void Zh_TW_report_reads_in_traditional_chinese()
    {
        _services.GetRequiredService<CultureState>().Set("zh-TW");

        var output = _services.GetRequiredService<ReportFormatter>().Format(Report("bull"));

        Assert.StartsWith("0050 元大台灣50 分析報告（2026/10/30）", output, StringComparison.Ordinal);
        foreach (var heading in new[] { "趨勢", "動能", "籌碼面", "短線研判", "操作建議", "風險提醒" })
        {
            Assert.Contains(heading + Environment.NewLine, output, StringComparison.Ordinal);
        }

        Assert.Contains("技術分數：", output, StringComparison.Ordinal);
        Assert.Contains("進場：MA20（", output, StringComparison.Ordinal);
        Assert.Contains("近 5 日三大法人合計買超 2,500 張", output, StringComparison.Ordinal);
        Assert.EndsWith("僅供參考，不構成投資建議。", output, StringComparison.Ordinal);
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void En_US_report_uses_english_headings()
    {
        _services.GetRequiredService<CultureState>().Set("en-US");

        var output = _services.GetRequiredService<ReportFormatter>().Format(Report("bear"));

        Assert.StartsWith("0050 元大台灣50 analysis report (2026-10-30)", output, StringComparison.Ordinal);
        Assert.Contains("Institutional flow" + Environment.NewLine, output, StringComparison.Ordinal);
        Assert.EndsWith("For information only. Not investment advice.", output, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _services.GetRequiredService<CultureState>().Set("zh-TW");
        _services.Dispose();
    }
}
