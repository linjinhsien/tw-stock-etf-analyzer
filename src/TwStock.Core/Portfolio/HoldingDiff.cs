using TwStock.Core.Instruments;
using TwStock.Core.Models;

namespace TwStock.Core.Portfolio;

public sealed record ShareChange(string Code, long OldShares, long NewShares);

/// <summary>
/// Differences between stored holdings and a re-imported workbook (REQ-PF-17). Nothing changes until <see cref="Apply"/>.
/// Manual holdings are never added, removed or changed by an import. When the workbook also contains a manual code,
/// the manual entry is kept and the code is listed in <see cref="ManualConflicts"/>.
/// </summary>
public sealed record HoldingDiff(
    IReadOnlyList<Holding> Added,
    IReadOnlyList<Holding> Removed,
    IReadOnlyList<ShareChange> Changed,
    int Unchanged,
    IReadOnlyList<string> ManualConflicts)
{
    public bool HasChanges => Added.Count > 0 || Removed.Count > 0 || Changed.Count > 0;

    public static HoldingDiff Compute(IEnumerable<Holding> stored, IEnumerable<Holding> imported)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(imported);

        var current = stored.ToDictionary(h => InstrumentClassifier.Normalize(h.Code), StringComparer.Ordinal);
        var incoming = imported
            .GroupBy(h => InstrumentClassifier.Normalize(h.Code), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Last() with { Code = g.Key, Source = HoldingSource.Imported }, StringComparer.Ordinal);

        var added = new List<Holding>();
        var changed = new List<ShareChange>();
        var conflicts = new List<string>();
        var unchanged = 0;

        foreach (var (code, row) in incoming.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (!current.TryGetValue(code, out var existing))
            {
                added.Add(row);
            }
            else if (existing.Source == HoldingSource.Manual)
            {
                conflicts.Add(code);
            }
            else if (existing.Shares != row.Shares)
            {
                changed.Add(new ShareChange(code, existing.Shares, row.Shares));
            }
            else
            {
                unchanged++;
            }
        }

        var removed = current
            .Where(kv => kv.Value.Source == HoldingSource.Imported && !incoming.ContainsKey(kv.Key))
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => kv.Value)
            .ToList();

        return new HoldingDiff(added, removed, changed, unchanged, conflicts);
    }

    /// <summary>
    /// Applies the diff to <paramref name="stored"/> after the user confirms. Manual entries stay as they are.
    /// An existing average cost is kept, because the workbook has no cost column.
    /// </summary>
    public IReadOnlyList<Holding> Apply(IEnumerable<Holding> stored)
    {
        ArgumentNullException.ThrowIfNull(stored);

        var result = stored.ToDictionary(h => InstrumentClassifier.Normalize(h.Code), StringComparer.Ordinal);
        foreach (var h in Removed)
        {
            result.Remove(h.Code);
        }

        foreach (var c in Changed)
        {
            result[c.Code] = result[c.Code] with { Shares = c.NewShares };
        }

        foreach (var h in Added)
        {
            result[h.Code] = h;
        }

        return result.Values.OrderBy(h => h.Code, StringComparer.Ordinal).ToList();
    }
}
