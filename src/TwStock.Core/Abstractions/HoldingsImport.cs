using TwStock.Core.Models;

namespace TwStock.Core.Abstractions;

/// <summary>A row the importer did not take, with the reason (REQ-PF-13).</summary>
public sealed record SkippedRow(string Sheet, int Row, string Reason);

/// <summary>Result of reading a workbook (REQ-PF-1, REQ-PF-11, REQ-PF-13). Nothing is saved; the caller applies a diff (REQ-PF-17).</summary>
public sealed record HoldingsImport(
    string Sheet,
    int RowsRead,
    IReadOnlyList<Holding> Holdings,
    IReadOnlyList<AssetHistoryPoint> AssetHistory,
    IReadOnlyList<SkippedRow> Skipped,
    IReadOnlyList<string> Warnings);

public sealed record HoldingsImportOptions
{
    /// <summary>Upload limit checked before parsing (REQ-SEC-4).</summary>
    public const long DefaultMaxBytes = 10 * 1024 * 1024;

    /// <summary>Sheet to read. Null picks the first sheet whose header row has a 「股票代碼」 column.</summary>
    public string? SheetName { get; init; }

    public long MaxBytes { get; init; } = DefaultMaxBytes;
}

/// <summary>The file was refused before parsing: wrong type, too large, no matching sheet, or unreadable (REQ-SEC-4).</summary>
public sealed class HoldingsImportException(string message, Exception? inner = null) : Exception(message, inner);

public interface IHoldingsImporter
{
    Task<HoldingsImport> ImportAsync(Stream workbook, string fileName, HoldingsImportOptions? options = null, CancellationToken ct = default);
}
