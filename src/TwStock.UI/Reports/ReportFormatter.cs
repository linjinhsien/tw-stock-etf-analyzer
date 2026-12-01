using System.Globalization;
using System.Text;
using Microsoft.Extensions.Localization;
using TwStock.Core.Reports;

namespace TwStock.UI.Reports;

/// <summary>
/// Turns an <see cref="AnalysisReport"/> into localized plain text, used for display and for Copy (REQ-RPT-3).
/// The disclaimer is always the last line (REQ-RPT-2).
/// </summary>
public sealed class ReportFormatter(IStringLocalizer<SharedResource> text)
{
    public string Format(AnalysisReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var culture = CultureInfo.CurrentCulture;
        var sb = new StringBuilder();

        sb.AppendLine(Line("Report_Title", report.Code, report.Name ?? string.Empty, report.Date.ToDateTime(TimeOnly.MinValue)));
        sb.AppendLine(Line("Report_Close", report.Close));
        sb.AppendLine(Line("Report_Score", report.TechnicalScore));
        sb.AppendLine(Line("Report_StanceLine", new ResourceRef($"Report_Stance_{report.Stance}")));
        if (report.Resistance is { } r)
        {
            sb.AppendLine(Line("Report_KeyResistance", r));
        }

        if (report.Support is { } s)
        {
            sb.AppendLine(Line("Report_KeySupport", s));
        }

        foreach (var section in report.Sections)
        {
            sb.AppendLine();
            sb.AppendLine(Line($"Report_Section_{section.Kind}"));
            foreach (var line in section.Lines)
            {
                sb.Append("• ").AppendLine(Line(line.Key, [.. line.Args]));
            }
        }

        sb.AppendLine();
        sb.Append(text[report.DisclaimerKey].Value);
        return sb.ToString();

        string Line(string key, params object[] args)
        {
            var template = text[key].Value;
            var resolved = args.Select(a => a is ResourceRef rr ? text[rr.Key].Value : a).ToArray();
            return resolved.Length == 0 ? template : string.Format(culture, template, resolved);
        }
    }

    /// <summary>Every resource key the report needs, including keys referenced through <see cref="ResourceRef"/>.</summary>
    public static IEnumerable<string> KeysUsedBy(AnalysisReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        string[] fixedKeys = ["Report_Title", "Report_Close", "Report_Score", "Report_StanceLine", "Report_KeyResistance", "Report_KeySupport", $"Report_Stance_{report.Stance}", report.DisclaimerKey];
        return fixedKeys
            .Concat(report.Sections.Select(s => $"Report_Section_{s.Kind}"))
            .Concat(report.Sections.SelectMany(s => s.Lines).SelectMany(l => l.Args.OfType<ResourceRef>().Select(r => r.Key).Prepend(l.Key)))
            .Distinct(StringComparer.Ordinal);
    }
}
