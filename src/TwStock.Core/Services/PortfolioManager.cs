using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.Core.Services;

/// <summary>How the quantity typed by the user is counted (REQ-PF-3, REQ-PF-4).</summary>
public enum QuantityUnit
{
    /// <summary>張; 1 lot = 1,000 shares.</summary>
    Lots,
    Shares,
}

/// <summary>A parsed workbook and its difference from the stored holdings. Nothing is saved yet (REQ-PF-17).</summary>
public sealed record ImportPreview(HoldingsImport Import, HoldingDiff Diff);

/// <summary>
/// Manual entry and workbook re-import of holdings (REQ-PF-4, REQ-PF-11, REQ-PF-17).
/// Everything is stored through <see cref="IPortfolioRepository"/> only; no data leaves the machine (REQ-PF-14).
/// </summary>
public sealed class PortfolioManager(IPortfolioRepository portfolio, IHoldingsImporter importer)
{
    /// <summary>
    /// Saves a manual holding. Lots are converted to shares (2 lots = 2,000 shares). An existing holding with the same
    /// code is replaced and becomes a manual entry, so a later import no longer touches it (REQ-PF-4, REQ-PF-17).
    /// </summary>
    /// <exception cref="ArgumentException">Invalid code, or a quantity that is not a positive whole number of shares.</exception>
    public async Task<Holding> AddManualAsync(string code, decimal quantity, QuantityUnit unit, decimal? averageCost = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(code);
        var normalized = InstrumentClassifier.Normalize(code);
        if (!InstrumentClassifier.IsValidCode(normalized))
        {
            throw new ArgumentException($"'{code}' is not a valid stock code.", nameof(code));
        }
        var shares = unit == QuantityUnit.Lots ? quantity * Holding.SharesPerLot : quantity;
        if (shares <= 0 || shares != decimal.Truncate(shares) || shares > long.MaxValue)
        {
            throw new ArgumentException("Quantity must be a positive whole number of shares.", nameof(quantity));
        }
        if (averageCost is <= 0)
        {
            throw new ArgumentException("Average cost must be greater than zero.", nameof(averageCost));
        }
        var holding = new Holding(normalized, null, (long)shares, averageCost, HoldingSource.Manual);
        await portfolio.UpsertHoldingAsync(holding, ct);
        return holding;
    }

    public async Task<ImportPreview> PreviewImportAsync(Stream workbook, string fileName, CancellationToken ct = default)
    {
        var import = await importer.ImportAsync(workbook, fileName, null, ct);
        var stored = await portfolio.GetHoldingsAsync(ct);
        return new ImportPreview(import, HoldingDiff.Compute(stored, import.Holdings));
    }

    /// <summary>Applies a confirmed preview: manual entries are kept, and the asset history is merged (REQ-PF-11, REQ-PF-17).</summary>
    public async Task ApplyAsync(ImportPreview preview, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(preview);
        var stored = await portfolio.GetHoldingsAsync(ct);
        await portfolio.ReplaceHoldingsAsync(preview.Diff.Apply(stored), ct);
        if (preview.Import.AssetHistory.Count > 0)
        {
            await portfolio.UpsertAssetHistoryAsync(preview.Import.AssetHistory, ct);
        }
    }

    public Task<IReadOnlyList<AssetHistoryPoint>> GetAssetHistoryAsync(CancellationToken ct = default) =>
        portfolio.GetAssetHistoryAsync(ct);
}
