namespace TwStock.Core.Reports;

public enum ReportStance
{
    StrongBearish,
    Bearish,
    Neutral,
    Bullish,
    StrongBullish,
}

public enum ReportSectionKind
{
    Trend,
    Momentum,
    Chip,
    Prediction,
    Suggestion,
    Risks,
}

/// <summary>A report argument that is itself a resource key, e.g. an alert title. The formatter localizes it.</summary>
public sealed record ResourceRef(string Key);

/// <summary>
/// One sentence: a resource key plus format arguments. Arguments are numbers, dates, strings or <see cref="ResourceRef"/>.
/// Core stays language-neutral; TwStock.UI turns lines into zh-TW or en-US text (REQ-L10N-2).
/// </summary>
public sealed record ReportLine(string Key, IReadOnlyList<object> Args)
{
    public ReportLine(string key, params object[] args)
        : this(key, (IReadOnlyList<object>)args)
    {
    }
}

public sealed record ReportSection(ReportSectionKind Kind, IReadOnlyList<ReportLine> Lines);

/// <summary>
/// Rule-based analysis report (REQ-RPT-1), generated locally (REQ-RPT-4). <see cref="DisclaimerKey"/> is always set (REQ-RPT-2).
/// </summary>
public sealed record AnalysisReport(
    string Code,
    string? Name,
    bool IsEtf,
    DateOnly Date,
    decimal Close,
    int TechnicalScore,
    ReportStance Stance,
    decimal? Resistance,
    decimal? Support,
    IReadOnlyList<ReportSection> Sections)
{
    public string DisclaimerKey => "Disclaimer";

    public ReportSection this[ReportSectionKind kind] => Sections.Single(s => s.Kind == kind);
}
