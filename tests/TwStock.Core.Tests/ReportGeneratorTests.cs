using TwStock.Core.Analysis;
using TwStock.Core.Models;
using TwStock.Core.Reports;

namespace TwStock.Core.Tests;

public class ReportGeneratorTests
{
    internal static readonly Instrument Stock = new("2330", "台積電", Market.Twse, InstrumentType.Stock);

    /// <summary>60 days; high = close + 1, low = close − 1; volume 1,000.</summary>
    internal static IndicatorSet Series(Func<int, decimal> close)
    {
        var start = new DateOnly(2026, 9, 1);
        var prices = Enumerable.Range(0, 60).Select(i =>
        {
            var c = close(i);
            return new DailyPrice(Stock.Code, start.AddDays(i), c, c + 1, c - 1, c, 1000, null, "test");
        });
        return IndicatorCalculator.Calculate(PriceSeries.From(prices));
    }

    internal static readonly Func<int, decimal> Bull = i => 100m + i + (i * i * 0.01m);
    internal static readonly Func<int, decimal> Bear = i => 160m - i - (i * i * 0.01m);
    internal static readonly Func<int, decimal> Flat = _ => 100m;

    private static AnalysisReport Generate(Func<int, decimal> close, IReadOnlyList<InstitutionalFlow>? flows = null) =>
        ReportGenerator.Generate(new ReportInput(Stock, Series(close), flows ?? []));

    private static IEnumerable<string> Keys(AnalysisReport r, ReportSectionKind kind) => r[kind].Lines.Select(l => l.Key);

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_report_has_all_six_sections()
    {
        var report = Generate(Bull);

        Assert.Equal(
            [ReportSectionKind.Trend, ReportSectionKind.Momentum, ReportSectionKind.Chip, ReportSectionKind.Prediction, ReportSectionKind.Suggestion, ReportSectionKind.Risks],
            report.Sections.Select(s => s.Kind));
        Assert.All(report.Sections, s => Assert.NotEmpty(s.Lines));
        Assert.Equal("2330", report.Code);
        Assert.Equal(new DateOnly(2026, 9, 1).AddDays(59), report.Date);
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_uptrend_report()
    {
        var report = Generate(Bull);

        Assert.Contains("Report_Trend_AboveMa20", Keys(report, ReportSectionKind.Trend));
        Assert.Contains("Report_Trend_BullishAlignment", Keys(report, ReportSectionKind.Trend));
        Assert.Equal(["Report_Prediction_Up"], Keys(report, ReportSectionKind.Prediction));
        Assert.Contains(report.Stance, new[] { ReportStance.Bullish, ReportStance.StrongBullish });
        Assert.Equal("Report_Suggestion_Bullish", Keys(report, ReportSectionKind.Suggestion).First());
        Assert.Contains("Report_Suggestion_StopLoss", Keys(report, ReportSectionKind.Suggestion));

        // Entry is near MA20, not the prior 20-day low.
        var entry = Assert.Single(report[ReportSectionKind.Suggestion].Lines, l => l.Key.StartsWith("Report_Suggestion_Entry", StringComparison.Ordinal));
        Assert.Equal("Report_Suggestion_EntryMa20", entry.Key);
        var ma20 = Series(Bull).Ma20[^1]!.Value;
        Assert.Equal(Math.Round(ma20, 2), entry.Args[0]);
        Assert.True((decimal)entry.Args[0] > report.Support);
        Assert.Contains("Report_Risk_RsiOverbought", Keys(report, ReportSectionKind.Risks)); // only gains → RSI 100
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_downtrend_report()
    {
        var report = Generate(Bear);

        Assert.Contains("Report_Trend_BelowMa20", Keys(report, ReportSectionKind.Trend));
        Assert.Contains("Report_Trend_BearishAlignment", Keys(report, ReportSectionKind.Trend));
        Assert.Equal(["Report_Prediction_Down"], Keys(report, ReportSectionKind.Prediction));
        Assert.Contains(report.Stance, new[] { ReportStance.Bearish, ReportStance.StrongBearish });
        Assert.Equal("Report_Suggestion_Bearish", Keys(report, ReportSectionKind.Suggestion).First());
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_flat_market_report()
    {
        var report = Generate(Flat);

        Assert.Equal(ReportStance.Neutral, report.Stance);
        Assert.Contains("Report_Trend_MixedAlignment", Keys(report, ReportSectionKind.Trend));
        Assert.Equal(["Report_Prediction_Range"], Keys(report, ReportSectionKind.Prediction));
        Assert.Equal("Report_Suggestion_Neutral", Keys(report, ReportSectionKind.Suggestion).First());
        Assert.Equal(["Report_Risk_Market", "Report_Risk_News"], Keys(report, ReportSectionKind.Risks));
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_stance_matches_technical_score()
    {
        foreach (var f in new[] { Bull, Bear, Flat })
        {
            var report = Generate(f);
            Assert.Equal(ReportGenerator.StanceFor(report.TechnicalScore), report.Stance);
        }
    }

    /// <req>REQ-RPT-1</req>
    [Theory]
    [InlineData(100, ReportStance.StrongBullish)]
    [InlineData(90, ReportStance.StrongBullish)]
    [InlineData(89, ReportStance.Bullish)]
    [InlineData(70, ReportStance.Bullish)]
    [InlineData(69, ReportStance.Neutral)]
    [InlineData(31, ReportStance.Neutral)]
    [InlineData(30, ReportStance.Bearish)]
    [InlineData(11, ReportStance.Bearish)]
    [InlineData(10, ReportStance.StrongBearish)]
    [InlineData(0, ReportStance.StrongBearish)]
    public void REQ_RPT_1_stance_thresholds(int score, ReportStance expected)
    {
        Assert.Equal(expected, ReportGenerator.StanceFor(score));
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_chip_section_uses_flows_in_lots()
    {
        var day = new DateOnly(2026, 10, 26);
        var flows = Enumerable.Range(0, 5).Select(i => new InstitutionalFlow("2330", day.AddDays(i), 1_000_000, 200_000, 0)).ToList();

        var chip = Generate(Bull, flows)[ReportSectionKind.Chip].Lines;

        Assert.Equal("Report_Chip_Bias", chip[0].Key);
        Assert.Equal(new ResourceRef("Chip_Bias_Bullish"), chip[0].Args[0]);
        var total = Assert.Single(chip, l => l.Key == "Chip_Total5DayBuy");
        Assert.Equal(6000m, total.Args[0]); // 6,000,000 shares = 6,000 lots
        Assert.Equal(5L, Assert.Single(chip, l => l.Key == "Chip_ForeignBuyStreak").Args[0]);
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_no_chip_data_is_stated()
    {
        Assert.Equal(["Report_Chip_NoData"], Keys(Generate(Bull), ReportSectionKind.Chip));
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_wave_reading_is_included_when_available()
    {
        var set = Series(Bull);
        var wave = ElliottWave.Analyze(set.Series, 0.02m);
        var report = ReportGenerator.Generate(new ReportInput(Stock, set, [], wave));

        if (wave.Status == WaveStatus.Ok)
        {
            var line = Assert.Single(report[ReportSectionKind.Trend].Lines, l => l.Key == "Report_Trend_Wave");
            Assert.Equal(new ResourceRef($"Wave_Label_{wave.Current}"), line.Args[0]);
        }
        else
        {
            Assert.DoesNotContain("Report_Trend_Wave", Keys(report, ReportSectionKind.Trend));
        }
    }

    /// <req>REQ-RPT-2</req>
    [Fact]
    public void REQ_RPT_2_report_always_carries_the_disclaimer()
    {
        Assert.Equal("Disclaimer", Generate(Flat).DisclaimerKey);
    }

    /// <req>REQ-RPT-4</req>
    [Fact]
    public void REQ_RPT_4_core_has_no_network_dependency()
    {
        var referenced = typeof(ReportGenerator).Assembly.GetReferencedAssemblies().Select(a => a.Name);

        Assert.DoesNotContain("System.Net.Http", referenced);
        Assert.DoesNotContain("System.Net.Sockets", referenced);
        Assert.DoesNotContain("System.Net.Primitives", referenced);
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_empty_series_throws()
    {
        var empty = IndicatorCalculator.Calculate(PriceSeries.From([]));

        Assert.Throws<ArgumentException>(() => ReportGenerator.Generate(new ReportInput(Stock, empty, [])));
    }

    /// <req>REQ-RPT-1</req>
    [Fact]
    public void REQ_RPT_1_single_day_report_does_not_throw()
    {
        var one = IndicatorCalculator.Calculate(PriceSeries.From([new DailyPrice("2330", new DateOnly(2026, 12, 1), 100, 101, 99, 100, 1000, null, "t")]));

        var report = ReportGenerator.Generate(new ReportInput(Stock, one, []));

        Assert.Equal(["Report_InsufficientData"], Keys(report, ReportSectionKind.Trend));
    }
}
