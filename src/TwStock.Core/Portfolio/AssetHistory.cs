using TwStock.Core.Models;

namespace TwStock.Core.Portfolio;

/// <summary>One point of the asset chart with its change from the previous point (REQ-PF-11).</summary>
public sealed record AssetChange(DateOnly Date, decimal TotalAssets, decimal? ChangePercent);

public static class AssetHistory
{
    /// <summary>Sorted by date; duplicate dates keep the last value; change % is relative to the previous point.</summary>
    public static IReadOnlyList<AssetChange> WithChanges(IEnumerable<AssetHistoryPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var ordered = points.GroupBy(p => p.Date).Select(g => g.Last()).OrderBy(p => p.Date).ToList();
        var result = new List<AssetChange>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            decimal? change = i > 0 && ordered[i - 1].TotalAssets != 0
                ? (ordered[i].TotalAssets - ordered[i - 1].TotalAssets) / ordered[i - 1].TotalAssets * 100
                : null;
            result.Add(new AssetChange(ordered[i].Date, ordered[i].TotalAssets, change));
        }

        return result;
    }
}
