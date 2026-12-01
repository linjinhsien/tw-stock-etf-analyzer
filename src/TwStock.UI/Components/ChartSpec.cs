namespace TwStock.UI.Components;

/// <summary>One line or bar series. <see cref="Kind"/> is a Chart.js dataset type: <c>line</c> or <c>bar</c>.</summary>
public sealed record ChartSeries(string Name, IReadOnlyList<double?> Values, string Color, string Kind = "line", bool Dashed = false);

/// <summary>A horizontal reference line, e.g. support, resistance or the KD 80/20 levels.</summary>
public sealed record ChartLine(double Value, string Label, string Color);

/// <summary>What an <see cref="IndicatorChart"/> draws. Plain data, so it is easy to build in tests.</summary>
public sealed record ChartSpec(IReadOnlyList<string> Labels, IReadOnlyList<ChartSeries> Series, IReadOnlyList<ChartLine>? Lines = null);

/// <summary>Turns a <see cref="ChartSpec"/> into the objects Chart.js expects (serialized by JS interop).</summary>
public static class ChartConfigBuilder
{
    public static Dictionary<string, object?> BuildConfig(ChartSpec spec) => new()
    {
        ["type"] = "line",
        ["data"] = BuildData(spec),
        ["options"] = new Dictionary<string, object?>
        {
            ["responsive"] = true,
            ["maintainAspectRatio"] = false,
            ["animation"] = false,
            ["interaction"] = new Dictionary<string, object?> { ["mode"] = "index", ["intersect"] = false },
            ["plugins"] = new Dictionary<string, object?>
            {
                ["annotation"] = new Dictionary<string, object?> { ["annotations"] = BuildAnnotations(spec) },
            },
        },
    };

    /// <summary>The part that changes when new values arrive: labels, datasets and annotations.</summary>
    public static Dictionary<string, object?> BuildData(ChartSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return new Dictionary<string, object?>
        {
            ["labels"] = spec.Labels,
            ["datasets"] = spec.Series.Select(s => new Dictionary<string, object?>
            {
                ["type"] = s.Kind,
                ["label"] = s.Name,
                ["data"] = s.Values,
                ["borderColor"] = s.Color,
                ["backgroundColor"] = s.Color,
                ["borderWidth"] = s.Kind == "bar" ? 0 : 1.5,
                ["pointRadius"] = 0,
                ["borderDash"] = s.Dashed ? new[] { 6, 4 } : Array.Empty<int>(),
                ["spanGaps"] = false,
            }).ToList(),
            ["annotations"] = BuildAnnotations(spec),
        };
    }

    private static Dictionary<string, object?> BuildAnnotations(ChartSpec spec)
    {
        var result = new Dictionary<string, object?>();
        var i = 0;
        foreach (var line in spec.Lines ?? [])
        {
            result[$"line{i++}"] = new Dictionary<string, object?>
            {
                ["type"] = "line",
                ["yMin"] = line.Value,
                ["yMax"] = line.Value,
                ["borderColor"] = line.Color,
                ["borderWidth"] = 1,
                ["borderDash"] = new[] { 4, 4 },
                ["label"] = new Dictionary<string, object?> { ["display"] = true, ["content"] = line.Label, ["position"] = "end" },
            };
        }
        return result;
    }
}