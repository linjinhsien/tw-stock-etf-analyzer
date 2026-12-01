using TwStock.Core.Analysis;
using TwStock.Core.Models;

namespace TwStock.Core.Reports;

public sealed record ReportInput(
    Instrument Instrument,
    IndicatorSet Indicators,
    IReadOnlyList<InstitutionalFlow> Flows,
    ElliottWaveResult? Wave = null,
    AlertOptions? Options = null);

/// <summary>
/// Builds the analysis report from rules only (REQ-RPT-1). No network or external AI service is involved (REQ-RPT-4).
/// The prototype's rules are kept where they were sound; see docs/design.md §7 for the differences.
/// </summary>
public static class ReportGenerator
{
    public const int MaxAlertsInReport = 5;

    /// <summary>Stop loss below support and target above resistance, as in the prototype (±3%).</summary>
    public const decimal StopLossFactor = 0.97m;
    public const decimal TargetFactor = 1.03m;

    public static AnalysisReport Generate(ReportInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var set = input.Indicators;
        if (set.Series.Count == 0)
        {
            throw new ArgumentException("The price series is empty.", nameof(input));
        }

        var o = input.Options ?? AlertOptions.Default;
        var s = IndicatorSnapshot.At(set, set.Series.Count - 1);
        var score = TechnicalScore.Calculate(s, o);
        var stance = StanceFor(score.Total);
        var alerts = set.Series.Count >= 2 ? AlertEngine.Evaluate(s, o) : [];
        var chip = ChipAnalysis.Rate(input.Flows);

        return new AnalysisReport(
            input.Instrument.Code,
            input.Instrument.Name,
            input.Instrument.IsEtf,
            s.Date,
            s.Close,
            score.Total,
            stance,
            s.Resistance,
            s.Support,
            [
                Trend(s, input.Wave),
                Momentum(s, alerts),
                Chip(chip),
                Prediction(s, o),
                Suggestion(s, stance),
                Risks(s, o),
            ]);
    }

    /// <summary>≥ 90 strong bullish, ≥ 70 bullish, ≤ 10 strong bearish, ≤ 30 bearish, otherwise neutral.</summary>
    public static ReportStance StanceFor(int score) => score switch
    {
        >= 90 => ReportStance.StrongBullish,
        >= 70 => ReportStance.Bullish,
        <= 10 => ReportStance.StrongBearish,
        <= 30 => ReportStance.Bearish,
        _ => ReportStance.Neutral,
    };

    private static ReportSection Trend(IndicatorSnapshot s, ElliottWaveResult? wave)
    {
        var lines = new List<ReportLine>();
        if (s.Ma20 is { } ma20)
        {
            lines.Add(s.Close >= ma20
                ? new ReportLine("Report_Trend_AboveMa20", s.Close, ma20)
                : new ReportLine("Report_Trend_BelowMa20", s.Close, ma20));
        }

        if (s is { Ma5: { } m5, Ma10: { } m10, Ma20: { } m20 })
        {
            lines.Add(new ReportLine(
                m5 > m10 && m10 > m20 ? "Report_Trend_BullishAlignment"
                : m5 < m10 && m10 < m20 ? "Report_Trend_BearishAlignment"
                : "Report_Trend_MixedAlignment"));
        }

        if (wave is { Status: WaveStatus.Ok, Current: { } current })
        {
            lines.Add(new ReportLine(
                "Report_Trend_Wave",
                new ResourceRef($"Wave_Label_{current}"),
                new ResourceRef($"Wave_Confidence_{wave.Confidence}")));
        }

        if (lines.Count == 0)
        {
            lines.Add(new ReportLine("Report_InsufficientData"));
        }

        return new ReportSection(ReportSectionKind.Trend, lines);
    }

    private static ReportSection Momentum(IndicatorSnapshot s, IReadOnlyList<Alert> alerts)
    {
        var lines = new List<ReportLine>();
        if (s.Rsi is { } rsi)
        {
            lines.Add(new ReportLine("Report_Momentum_Rsi", rsi));
        }

        if (s is { K: { } k, D: { } d })
        {
            lines.Add(new ReportLine("Report_Momentum_Kd", k, d));
        }

        if (s.Histogram is { } h)
        {
            lines.Add(new ReportLine(h >= 0 ? "Report_Momentum_MacdPositive" : "Report_Momentum_MacdNegative", h));
        }

        foreach (var alert in alerts.OrderBy(a => a.Priority).ThenBy(a => a.Rule).Take(MaxAlertsInReport))
        {
            lines.Add(new ReportLine("Report_Momentum_Alert", new ResourceRef($"AlertKind_{alert.Kind}"), new ResourceRef($"Alert_{alert.Rule}")));
        }

        if (lines.Count == 0)
        {
            lines.Add(new ReportLine("Report_InsufficientData"));
        }

        return new ReportSection(ReportSectionKind.Momentum, lines);
    }

    private static ReportSection Chip(ChipRating chip)
    {
        if (chip.Bias == ChipBias.NoData)
        {
            return new ReportSection(ReportSectionKind.Chip, [new ReportLine("Report_Chip_NoData")]);
        }

        var lines = new List<ReportLine> { new("Report_Chip_Bias", new ResourceRef($"Chip_Bias_{chip.Bias}"), chip.Days) };
        foreach (var reason in chip.Reasons)
        {
            // Totals are in shares; the resource text shows lots (張). Streaks are in days.
            // Both branches are cast to object; otherwise the conditional would convert day counts to decimal.
            var value = reason.Rule is ChipRule.ForeignBuyStreak or ChipRule.ForeignSellStreak or ChipRule.TrustBuyStreak or ChipRule.TrustSellStreak
                ? (object)reason.Value
                : (object)(Math.Abs(reason.Value) / (decimal)Holding.SharesPerLot);
            lines.Add(new ReportLine($"Chip_{reason.Rule}", value));
        }

        return new ReportSection(ReportSectionKind.Chip, lines);
    }

    private static ReportSection Prediction(IndicatorSnapshot s, AlertOptions o)
    {
        var key = (s.Ma5, s.Ma20, s.K) switch
        {
            ({ } m5, { } m20, _) when m5 > m20 && s.Close > m20 => "Report_Prediction_Up",
            ({ } m5, { } m20, _) when m5 < m20 && s.Close < m20 => "Report_Prediction_Down",
            (_, _, { } k) when k < o.KdOversold => "Report_Prediction_Rebound",
            (_, _, { } k) when k > o.KdOverbought => "Report_Prediction_Pullback",
            _ => "Report_Prediction_Range",
        };

        return new ReportSection(ReportSectionKind.Prediction, [new ReportLine(key)]);
    }

    private static ReportSection Suggestion(IndicatorSnapshot s, ReportStance stance)
    {
        var lines = new List<ReportLine>();
        switch (stance)
        {
            case ReportStance.Bullish or ReportStance.StrongBullish:
                lines.Add(new ReportLine("Report_Suggestion_Bullish"));

                // Entry near MA20 (user decision); the prior 20-day low can sit far below the price in an uptrend.
                // Falls back to support when MA20 is not available yet.
                if (s.Ma20 is { } ma20)
                {
                    lines.Add(new ReportLine("Report_Suggestion_EntryMa20", Math.Round(ma20, 2)));
                }
                else if (s.Support is { } entrySupport)
                {
                    lines.Add(new ReportLine("Report_Suggestion_Entry", entrySupport));
                }

                if (s.Support is { } sup)
                {
                    lines.Add(new ReportLine("Report_Suggestion_StopLoss", Math.Round(sup * StopLossFactor, 2)));
                }

                if (s.Resistance is { } res && s.Close > 0)
                {
                    var target = Math.Round(res * TargetFactor, 2);
                    lines.Add(new ReportLine("Report_Suggestion_Target", target, ((target / s.Close) - 1) * 100));
                }

                break;

            case ReportStance.Bearish or ReportStance.StrongBearish:
                lines.Add(new ReportLine("Report_Suggestion_Bearish"));
                lines.Add(new ReportLine("Report_Suggestion_Holders"));
                lines.Add(new ReportLine("Report_Suggestion_Waiting"));
                if (s.Support is { } sup2)
                {
                    lines.Add(new ReportLine("Report_Suggestion_WatchSupport", sup2));
                }

                break;

            default:
                lines.Add(new ReportLine("Report_Suggestion_Neutral"));
                if (s.Resistance is { } r)
                {
                    lines.Add(new ReportLine("Report_Suggestion_Resistance", r));
                }

                if (s.Support is { } su)
                {
                    lines.Add(new ReportLine("Report_Suggestion_Support", su));
                }

                lines.Add(new ReportLine("Report_Suggestion_WaitBreakout"));
                break;
        }

        return new ReportSection(ReportSectionKind.Suggestion, lines);
    }

    private static ReportSection Risks(IndicatorSnapshot s, AlertOptions o)
    {
        var lines = new List<ReportLine> { new("Report_Risk_Market") };
        if (s.K is { } k && k > o.KdOverbought)
        {
            lines.Add(new ReportLine("Report_Risk_KdOverbought"));
        }

        if (s.Rsi is { } rsi && rsi > o.RsiOverbought)
        {
            lines.Add(new ReportLine("Report_Risk_RsiOverbought"));
        }

        if (s.VolumeRatio is { } vr)
        {
            if (vr < o.VolumeDryRatio)
            {
                lines.Add(new ReportLine("Report_Risk_LowVolume"));
            }
            else if (vr > o.VolumeSurgeRatio)
            {
                lines.Add(new ReportLine("Report_Risk_VolumeSpike"));
            }
        }

        lines.Add(new ReportLine("Report_Risk_News"));
        return new ReportSection(ReportSectionKind.Risks, lines);
    }
}
