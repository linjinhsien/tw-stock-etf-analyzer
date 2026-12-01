using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.Core.Tests;

public class HoldingDiffTests
{
    private static Holding Imp(string code, long shares, decimal? cost = null) => new(code, null, shares, cost, HoldingSource.Imported);

    private static Holding Man(string code, long shares) => new(code, null, shares, null, HoldingSource.Manual);

    private static readonly Holding[] Stored =
    [
        Imp("2330", 1_000, 500m),
        Imp("0056", 2_000),
        Imp("1101", 1_208),
        Man("00955", 2_000),
    ];

    /// <req>REQ-PF-17</req>
    [Fact]
    public void REQ_PF_17_diff_lists_added_removed_and_changed()
    {
        var diff = HoldingDiff.Compute(Stored, [Imp("2330", 2_000), Imp("0056", 2_000), Imp("00878", 5_000)]);

        Assert.Equal(["00878"], diff.Added.Select(h => h.Code));
        Assert.Equal(["1101"], diff.Removed.Select(h => h.Code));
        Assert.Equal([new ShareChange("2330", 1_000, 2_000)], diff.Changed);
        Assert.Equal(1, diff.Unchanged);
        Assert.True(diff.HasChanges);
    }

    /// <req>REQ-PF-17</req>
    [Fact]
    public void REQ_PF_17_manual_entries_are_never_removed()
    {
        var diff = HoldingDiff.Compute(Stored, [Imp("2330", 1_000)]);

        Assert.DoesNotContain(diff.Removed, h => h.Code == "00955");
        Assert.Contains(diff.Apply(Stored), h => h.Code == "00955" && h.Source == HoldingSource.Manual && h.Shares == 2_000);
    }

    /// <req>REQ-PF-17</req>
    [Fact]
    public void REQ_PF_17_workbook_row_for_a_manual_code_is_reported_not_applied()
    {
        var diff = HoldingDiff.Compute(Stored, [Imp("00955", 9_000)]);

        Assert.Equal(["00955"], diff.ManualConflicts);
        Assert.DoesNotContain(diff.Changed, c => c.Code == "00955");
        Assert.Equal(2_000, diff.Apply(Stored).Single(h => h.Code == "00955").Shares);
    }

    /// <req>REQ-PF-17</req>
    [Fact]
    public void REQ_PF_17_compute_does_not_modify_stored_holdings()
    {
        var stored = Stored.ToList();

        _ = HoldingDiff.Compute(stored, [Imp("2330", 9_999)]);

        Assert.Equal(Stored, stored);
    }

    /// <req>REQ-PF-17</req>
    [Fact]
    public void REQ_PF_17_apply_keeps_average_cost_and_sorts_by_code()
    {
        var diff = HoldingDiff.Compute(Stored, [Imp("2330", 3_000), Imp("0056", 2_000), Imp("1101", 1_208), Imp("006208", 1_000)]);

        var result = diff.Apply(Stored);

        Assert.Equal(["0056", "006208", "00955", "1101", "2330"], result.Select(h => h.Code));
        var tsmc = result.Single(h => h.Code == "2330");
        Assert.Equal(3_000, tsmc.Shares);
        Assert.Equal(500m, tsmc.AverageCost);
    }

    /// <req>REQ-PF-17</req>
    /// <req>REQ-PF-2</req>
    [Fact]
    public void REQ_PF_17_codes_are_normalized_and_duplicates_keep_the_last_row()
    {
        var diff = HoldingDiff.Compute(Stored, [Imp(" 0056\t", 1_000), Imp("0056", 2_000), Imp("2330", 1_000), Imp("1101", 1_208)]);

        Assert.False(diff.HasChanges);
        Assert.Equal(3, diff.Unchanged);
    }

    /// <req>REQ-PF-17</req>
    [Fact]
    public void REQ_PF_17_identical_import_has_no_changes()
    {
        var diff = HoldingDiff.Compute(Stored, Stored.Where(h => h.Source == HoldingSource.Imported));

        Assert.False(diff.HasChanges);
        Assert.Equal(Stored.OrderBy(h => h.Code, StringComparer.Ordinal), diff.Apply(Stored));
    }
}
