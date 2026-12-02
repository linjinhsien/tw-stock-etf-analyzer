using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Services;

namespace TwStock.Core.Tests;

public sealed class PortfolioManagerTests
{
    private sealed class MemoryPortfolio : IPortfolioRepository
    {
        public List<Holding> Holdings { get; } = [];
        public List<AssetHistoryPoint> History { get; } = [];
        public Task<IReadOnlyList<Holding>> GetHoldingsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Holding>>(Holdings.ToList());
        public Task UpsertHoldingAsync(Holding holding, CancellationToken ct = default)
        {
            Holdings.RemoveAll(h => h.Code == holding.Code);
            Holdings.Add(holding);
            return Task.CompletedTask;
        }
        public Task<bool> DeleteHoldingAsync(string code, CancellationToken ct = default) => Task.FromResult(Holdings.RemoveAll(h => h.Code == code) > 0);
        public Task ReplaceHoldingsAsync(IEnumerable<Holding> holdings, CancellationToken ct = default)
        {
            var copy = holdings.ToList();
            Holdings.Clear();
            Holdings.AddRange(copy);
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<AssetHistoryPoint>> GetAssetHistoryAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<AssetHistoryPoint>>(History.ToList());
        public Task<int> UpsertAssetHistoryAsync(IEnumerable<AssetHistoryPoint> points, CancellationToken ct = default)
        {
            History.AddRange(points);
            return Task.FromResult(points.Count());
        }
    }

    private sealed class FakeImporter(HoldingsImport result) : IHoldingsImporter
    {
        public Task<HoldingsImport> ImportAsync(Stream workbook, string fileName, HoldingsImportOptions? options = null, CancellationToken ct = default) => Task.FromResult(result);
    }

    private static HoldingsImport Workbook(params Holding[] holdings) =>
        new("Sheet1", holdings.Length, holdings, [new AssetHistoryPoint(new DateOnly(2026, 11, 30), 1_000_000m)], [], []);

    /// <req>REQ-PF-4</req>
    [Fact]
    public async Task REQ_PF_4_two_lots_of_00955_are_stored_as_2000_manual_shares()
    {
        var repo = new MemoryPortfolio();
        var manager = new PortfolioManager(repo, new FakeImporter(Workbook()));
        var h = await manager.AddManualAsync(" 00955 ", 2, QuantityUnit.Lots);
        Assert.Equal(new Holding("00955", null, 2_000, null, HoldingSource.Manual), h);
        Assert.Equal(h, Assert.Single(repo.Holdings));
    }

    /// <req>REQ-PF-4</req>
    /// <req>REQ-PF-16</req>
    [Fact]
    public async Task REQ_PF_4_shares_unit_and_average_cost_are_kept()
    {
        var repo = new MemoryPortfolio();
        var manager = new PortfolioManager(repo, new FakeImporter(Workbook()));
        var h = await manager.AddManualAsync("2330", 123, QuantityUnit.Shares, 590.5m);
        Assert.Equal(123, h.Shares);
        Assert.Equal(590.5m, h.AverageCost);
    }

    /// <req>REQ-PF-4</req>
    [Theory]
    [InlineData("12", 1, QuantityUnit.Lots)]
    [InlineData("2330", 0, QuantityUnit.Lots)]
    [InlineData("2330", -1, QuantityUnit.Shares)]
    [InlineData("2330", 0.0005, QuantityUnit.Lots)]
    [InlineData("2330", 1.5, QuantityUnit.Shares)]
    public async Task REQ_PF_4_invalid_code_or_quantity_is_rejected_and_nothing_is_saved(string code, decimal qty, QuantityUnit unit)
    {
        var repo = new MemoryPortfolio();
        var manager = new PortfolioManager(repo, new FakeImporter(Workbook()));
        await Assert.ThrowsAsync<ArgumentException>(() => manager.AddManualAsync(code, qty, unit));
        Assert.Empty(repo.Holdings);
    }

    /// <req>REQ-PF-17</req>
    /// <req>REQ-PF-11</req>
    [Fact]
    public async Task REQ_PF_17_reimport_previews_without_saving_then_applies_and_keeps_manual_entries()
    {
        var repo = new MemoryPortfolio();
        repo.Holdings.AddRange(
        [
            new Holding("2330", null, 1_000, null, HoldingSource.Imported),
            new Holding("0050", null, 1_000, null, HoldingSource.Imported),
            new Holding("00955", null, 2_000, null, HoldingSource.Manual),
        ]);
        var manager = new PortfolioManager(repo, new FakeImporter(Workbook(
            new Holding("2330", null, 3_000, null, HoldingSource.Imported),
            new Holding("2412", null, 1_000, null, HoldingSource.Imported))));

        var preview = await manager.PreviewImportAsync(Stream.Null, "a.xlsx");
        Assert.Equal(["2412"], preview.Diff.Added.Select(h => h.Code));
        Assert.Equal(["0050"], preview.Diff.Removed.Select(h => h.Code));
        Assert.Equal(["2330"], preview.Diff.Changed.Select(c => c.Code));
        Assert.Equal(3, repo.Holdings.Count);
        Assert.Equal(1_000, repo.Holdings.Single(h => h.Code == "2330").Shares);
        Assert.Empty(repo.History);

        await manager.ApplyAsync(preview);
        Assert.Equal(["00955", "2330", "2412"], repo.Holdings.Select(h => h.Code).Order(StringComparer.Ordinal));
        var manual = repo.Holdings.Single(h => h.Code == "00955");
        Assert.Equal(HoldingSource.Manual, manual.Source);
        Assert.Equal(2_000, manual.Shares);
        Assert.Equal(3_000, repo.Holdings.Single(h => h.Code == "2330").Shares);
        Assert.Single(repo.History);
    }
}
