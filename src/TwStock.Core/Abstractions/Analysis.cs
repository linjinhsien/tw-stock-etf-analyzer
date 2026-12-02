using TwStock.Core.Analysis;
using TwStock.Core.Models;
using TwStock.Core.Reports;

namespace TwStock.Core.Abstractions;

/// <summary>Date range shortcuts of the analysis page (REQ-DAT-8).</summary>
public enum DateRangePreset
{
    OneMonth,
    ThreeMonths,
    SixMonths,
    TwelveMonths,
    Custom,
}

public static class DateRanges
{
    /// <summary>The range ending at <paramref name="today"/> that the preset stands for. <see cref="DateRangePreset.Custom"/> has no fixed range.</summary>
    public static (DateOnly From, DateOnly To) Resolve(DateRangePreset preset, DateOnly today) => preset switch
    {
        DateRangePreset.OneMonth => (today.AddMonths(-1), today),
        DateRangePreset.ThreeMonths => (today.AddMonths(-3), today),
        DateRangePreset.SixMonths => (today.AddMonths(-6), today),
        DateRangePreset.TwelveMonths => (today.AddMonths(-12), today),
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Custom ranges are chosen by the user."),
    };
}

public sealed record AnalysisRequest(string Code, DateOnly From, DateOnly To);

/// <summary>Everything the analysis page shows for one instrument. <see cref="Instrument"/> is null when the code is unknown.</summary>
public sealed record AnalysisResult
{
    public Instrument? Instrument { get; init; }
    public IReadOnlyList<DailyPrice> Prices { get; init; } = [];
    public IndicatorSet? Indicators { get; init; }
    public IndicatorSnapshot? Latest { get; init; }
    public TechnicalScoreResult? Score { get; init; }
    public IReadOnlyList<Alert> Alerts { get; init; } = [];
    public ElliottWaveResult? Wave { get; init; }
    public IReadOnlyList<InstitutionalFlow> Flows { get; init; } = [];
    public ChipRating Chip { get; init; } = ChipAnalysis.Rate([]);
    public AnalysisReport? Report { get; init; }
    /// <summary>Always null for an ETF: TWSE publishes no P/E for ETFs (REQ-INS-9).</summary>
    public StockValuation? Valuation { get; init; }
    /// <summary>Estimated as close / P/E; always null for an ETF (REQ-INS-9).</summary>
    public decimal? Eps { get; init; }
    public RealtimeQuote? Quote { get; init; }
    public decimal? Price { get; init; }
    public decimal? Change { get; init; }
    public decimal? ChangePercent { get; init; }
    public IReadOnlyList<string> Sources { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>Search and analysis for the analysis page (REQ-INS-5, REQ-INS-10, REQ-DAT-8).</summary>
public interface IAnalysisService
{
    Task<IReadOnlyList<Instrument>> SearchAsync(string query, CancellationToken ct = default);

    Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken ct = default);
}
