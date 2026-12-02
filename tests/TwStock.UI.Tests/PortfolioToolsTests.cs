using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;
using TwStock.Core.Services;
using TwStock.UI.Components;
using TwStock.UI.Localization;
using TwStock.UI.Pages;

namespace TwStock.UI.Tests;

/// <summary>Manual entry, re-import diff, asset chart and P/L components, with in-memory repositories.</summary>
public sealed class PortfolioToolsTests : BunitContext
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

    private sealed class FakeImporter : IHoldingsImporter
    {
        public HoldingsImport Result { get; set; } = new("S", 0, [], [], [], []);
        public Task<HoldingsImport> ImportAsync(Stream workbook, string fileName, HoldingsImportOptions? options = null, CancellationToken ct = default) => Task.FromResult(Result);
    }

    private readonly MemoryPortfolio _repo = new();
    private readonly FakeImporter _importer = new();

    public PortfolioToolsTests()
    {
        Services.AddTwStockUi();
        Services.AddSingleton(new PortfolioManager(_repo, _importer));
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.GetRequiredService<CultureState>().Set("en-US");
    }

    /// <req>REQ-PF-4</req>
    [Fact]
    public void REQ_PF_4_typing_2_lots_of_00955_saves_2000_manual_shares()
    {
        var cut = Render<HoldingAddForm>();
        cut.Find("[data-testid=add-code]").Input("00955");
        cut.Find("[data-testid=add-qty]").Input("2");
        cut.Find("[data-testid=add-unit]").Change(QuantityUnit.Lots.ToString());
        cut.Find("[data-testid=add-submit]").Click();
        Assert.Equal(new Holding("00955", null, 2_000, null, HoldingSource.Manual), Assert.Single(_repo.Holdings));
        Assert.Contains("2,000", cut.Find("[data-testid=add-message]").TextContent);
    }

    /// <req>REQ-PF-4</req>
    [Fact]
    public void REQ_PF_4_an_invalid_quantity_shows_an_error_and_saves_nothing()
    {
        var cut = Render<HoldingAddForm>();
        cut.Find("[data-testid=add-code]").Input("00955");
        cut.Find("[data-testid=add-qty]").Input("abc");
        cut.Find("[data-testid=add-submit]").Click();
        Assert.Equal("alert", cut.Find("[data-testid=add-message]").GetAttribute("role"));
        Assert.Empty(_repo.Holdings);
    }

    /// <req>REQ-PF-17</req>
    /// <req>REQ-PF-11</req>
    [Fact]
    public void REQ_PF_17_reimport_shows_the_diff_and_applies_it_only_after_confirming_keeping_manual_entries()
    {
        _repo.Holdings.AddRange(
        [
            new Holding("2330", null, 1_000, null, HoldingSource.Imported),
            new Holding("0050", null, 1_000, null, HoldingSource.Imported),
            new Holding("00955", null, 2_000, null, HoldingSource.Manual),
        ]);
        _importer.Result = new HoldingsImport("S", 3,
            [new Holding("2330", null, 3_000, null, HoldingSource.Imported), new Holding("2412", null, 1_000, null, HoldingSource.Imported), new Holding("00955", null, 9_000, null, HoldingSource.Imported)],
            [new AssetHistoryPoint(new DateOnly(2026, 11, 30), 1_000_000m)], [], []);
        var applied = 0;
        var cut = Render<HoldingsImportPanel>(p => p.Add(x => x.OnApplied, () => { applied++; }));

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("x", "holdings.xlsx"));

        var diff = cut.Find("[data-testid=import-diff]").TextContent;
        Assert.Contains("1 added, 1 removed, 1 changed", diff);
        Assert.Contains("2412", diff);
        Assert.Contains("0050", diff);
        Assert.Contains("2330 1,000 → 3,000", diff);
        Assert.Contains("00955", cut.Find("[data-testid=import-kept]").TextContent);
        Assert.Equal(3, _repo.Holdings.Count);
        Assert.Equal(1_000, _repo.Holdings.Single(h => h.Code == "2330").Shares);

        cut.Find("[data-testid=import-confirm]").Click();

        Assert.Equal(1, applied);
        Assert.Equal(["00955", "2330", "2412"], _repo.Holdings.Select(h => h.Code).Order(StringComparer.Ordinal));
        var manual = _repo.Holdings.Single(h => h.Code == "00955");
        Assert.Equal((2_000L, HoldingSource.Manual), (manual.Shares, manual.Source));
        Assert.Single(_repo.History);
        Assert.Empty(cut.FindAll("[data-testid=import-diff]"));
    }

    /// <req>REQ-PF-17</req>
    [Fact]
    public void REQ_PF_17_cancel_leaves_stored_holdings_untouched()
    {
        _repo.Holdings.Add(new Holding("2330", null, 1_000, null, HoldingSource.Imported));
        _importer.Result = new HoldingsImport("S", 1, [new Holding("2330", null, 5_000, null, HoldingSource.Imported)], [], [], []);
        var cut = Render<HoldingsImportPanel>();
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("x", "holdings.xlsx"));
        cut.Find("[data-testid=import-cancel]").Click();
        Assert.Equal(1_000, Assert.Single(_repo.Holdings).Shares);
    }

    /// <req>REQ-PF-11</req>
    [Fact]
    public void REQ_PF_11_asset_history_shows_the_latest_daily_change()
    {
        _repo.History.AddRange([new(new DateOnly(2026, 11, 27), 1_000_000m), new(new DateOnly(2026, 11, 30), 1_050_000m)]);
        var cut = Render<AssetHistoryChart>();
        var text = cut.Find("[data-testid=history-latest]").TextContent;
        Assert.Contains("1,050,000", text);
        Assert.Contains("+5.00%", text);
        Assert.NotEmpty(cut.FindAll("canvas"));
    }

    /// <req>REQ-PF-16</req>
    [Fact]
    public void REQ_PF_16_pnl_card_appears_only_when_an_average_cost_exists()
    {
        PositionValuation Pos(decimal? cost, decimal? pnl, decimal? ret) =>
            new("2330", "Chip", InstrumentType.Stock, Market.Twse, 1_000, 600m, null, 600_000m, 1m, null, cost, pnl, ret, null, null, HoldingSource.Manual, new DateOnly(2026, 11, 30), "t");
        PortfolioValuation Val(PositionValuation p, decimal? cost, decimal? pnl) =>
            new([p], [], 600_000m, 0m, null, 600_000m, 0m, 1m, 0m, cost, pnl);

        var none = Render<PositionPnlSummary>(p => p.Add(x => x.Valuation, Val(Pos(null, null, null), null, null)));
        Assert.Empty(none.FindAll("[data-testid=pnl-summary]"));

        var some = Render<PositionPnlSummary>(p => p.Add(x => x.Valuation, Val(Pos(500m, 100_000m, 20m), 500_000m, 100_000m)));
        Assert.Equal("+100,000", some.Find("[data-testid=pnl-total]").TextContent);
        Assert.Equal("+20.00%", some.Find("[data-testid=pnl-return]").TextContent);
    }

    /// <req>REQ-PF-14</req>
    [Fact]
    public void REQ_PF_14_portfolio_manager_depends_only_on_the_repository_and_importer()
    {
        var ctor = Assert.Single(typeof(PortfolioManager).GetConstructors());
        Assert.Equal([typeof(IPortfolioRepository), typeof(IHoldingsImporter)], ctor.GetParameters().Select(p => p.ParameterType));
    }
}
