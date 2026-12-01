using System.Globalization;
using ClosedXML.Excel;
using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Parsing;

namespace TwStock.Infrastructure.Excel;

/// <summary>
/// Reads holdings and the asset history from an .xlsx workbook such as a Google Sheets export (REQ-PF-1, REQ-PF-11).
/// <list type="bullet">
/// <item>Holdings: the header row has 「股票名稱」「股票代碼」「持有股數」. Rows are read until the first empty row. The price column is ignored (REQ-PF-5).</item>
/// <item>Asset history: a row with 「日期」 and 「資產」 side by side; dates may be Excel serial numbers.</item>
/// <item>Cells are read from their cached values, so formulas such as GOOGLEFINANCE are never evaluated.</item>
/// <item>Error values (#N/A, #REF!) and blanks become null and never stop the import (REQ-PF-7).</item>
/// </list>
/// </summary>
public sealed class HoldingsWorkbookImporter : IHoldingsImporter
{
    public const string CodeHeader = "股票代碼";
    public const string NameHeader = "股票名稱";
    public static readonly string[] SharesHeaders = ["持有股數", "股數"];
    public const string DateHeader = "日期";
    public const string AssetsHeader = "資產";
    private const int HeaderSearchRows = 10;

    public async Task<HoldingsImport> ImportAsync(Stream workbook, string fileName, HoldingsImportOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var o = options ?? new HoldingsImportOptions();

        if (!string.Equals(Path.GetExtension(fileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new HoldingsImportException($"Only .xlsx files can be imported (got '{Path.GetExtension(fileName)}').");
        }

        // Copy with a size cap before handing the bytes to the parser (REQ-SEC-4).
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await workbook.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > o.MaxBytes)
            {
                throw new HoldingsImportException($"The file is larger than {o.MaxBytes / (1024 * 1024)} MB.");
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        XLWorkbook book;
        try
        {
            book = new XLWorkbook(buffer);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new HoldingsImportException("The file is not a readable .xlsx workbook.", e);
        }

        using (book)
        {
            ct.ThrowIfCancellationRequested();
            var sheet = FindSheet(book, o.SheetName);
            return Read(sheet);
        }
    }

    private static IXLWorksheet FindSheet(XLWorkbook book, string? name)
    {
        if (name is not null)
        {
            return book.Worksheets.FirstOrDefault(w => w.Name == name)
                ?? throw new HoldingsImportException($"Sheet '{name}' was not found. Sheets: {string.Join(", ", book.Worksheets.Select(w => w.Name))}.");
        }

        return book.Worksheets.FirstOrDefault(w => FindHeader(w, CodeHeader) is not null)
            ?? throw new HoldingsImportException($"No sheet has a '{CodeHeader}' column.");
    }

    private static HoldingsImport Read(IXLWorksheet sheet)
    {
        var skipped = new List<SkippedRow>();
        var warnings = new List<string>();
        var holdings = new Dictionary<string, Holding>(StringComparer.Ordinal);
        var rowsRead = 0;

        var header = FindHeader(sheet, CodeHeader) ?? throw new HoldingsImportException($"Sheet '{sheet.Name}' has no '{CodeHeader}' column.");
        var codeCol = header.Column;
        var nameCol = FindInRow(sheet, header.Row, NameHeader);
        var sharesCol = SharesHeaders.Select(h => FindInRow(sheet, header.Row, h)).FirstOrDefault(c => c is not null)
            ?? throw new HoldingsImportException($"Sheet '{sheet.Name}' has no '{SharesHeaders[0]}' column.");

        for (var row = header.Row + 1; row <= sheet.LastRowUsed()?.RowNumber(); row++)
        {
            var codeCell = sheet.Cell(row, codeCol).CachedValue;
            var sharesCell = sheet.Cell(row, sharesCol).CachedValue;
            var nameCell = nameCol is { } nc ? sheet.Cell(row, nc).CachedValue : Blank.Value;
            if (IsEmpty(codeCell) && IsEmpty(sharesCell) && IsEmpty(nameCell))
            {
                break; // the holdings table ends at the first empty row
            }

            rowsRead++;
            var code = Code(codeCell, out var codeWarning);
            if (code is null)
            {
                skipped.Add(new SkippedRow(sheet.Name, row, codeCell.IsError ? $"code is an error value ({codeCell})" : "no valid code"));
                continue;
            }

            if (codeWarning is not null)
            {
                warnings.Add($"Row {row}: {codeWarning}");
            }

            var shares = Number(sharesCell);
            if (shares is not { } s || s <= 0 || s != decimal.Truncate(s))
            {
                skipped.Add(new SkippedRow(sheet.Name, row, $"{code}: shares missing or not a positive whole number ({sharesCell})"));
                continue;
            }

            if (holdings.ContainsKey(code))
            {
                warnings.Add($"Row {row}: {code} appears more than once; the last row is used.");
            }

            holdings[code] = new Holding(code, Text(nameCell), (long)s, null, HoldingSource.Imported);
        }

        var history = ReadAssetHistory(sheet, skipped, warnings);
        return new HoldingsImport(sheet.Name, rowsRead, holdings.Values.ToList(), history, skipped, warnings);
    }

    private static List<AssetHistoryPoint> ReadAssetHistory(IXLWorksheet sheet, List<SkippedRow> skipped, List<string> warnings)
    {
        var points = new List<AssetHistoryPoint>();
        var undated = new List<int>();
        foreach (var cell in sheet.CellsUsed(c => c.CachedValue.IsText && c.CachedValue.GetText().Trim() == DateHeader))
        {
            var row = cell.Address.RowNumber;
            var dateCol = cell.Address.ColumnNumber;
            if (Text(sheet.Cell(row, dateCol + 1).CachedValue) != AssetsHeader)
            {
                continue;
            }

            for (var r = row + 1; r <= sheet.LastRowUsed()!.RowNumber(); r++)
            {
                var d = sheet.Cell(r, dateCol).CachedValue;
                var a = sheet.Cell(r, dateCol + 1).CachedValue;
                if (IsEmpty(d) && IsEmpty(a))
                {
                    continue; // the sample sheet has blank rows inside the history
                }

                if (Date(d) is { } date && Number(a) is { } assets)
                {
                    points.Add(new AssetHistoryPoint(date, assets));
                }
                else if (IsEmpty(d))
                {
                    undated.Add(r); // an amount without a date cannot be placed on the chart; reported once below
                }
                else
                {
                    skipped.Add(new SkippedRow(sheet.Name, r, $"asset history: date or amount not readable ({d}, {a})"));
                }
            }

            break;
        }

        if (undated.Count > 0)
        {
            warnings.Add($"Asset history: {undated.Count} rows have an amount but no date (rows {undated[0]}–{undated[^1]}) and were not imported.");
        }

        return points;
    }

    /// <summary>Text codes are kept as is. A numeric cell lost its leading zeros, so it is padded to 4 digits with a warning (REQ-PF-2).</summary>
    private static string? Code(XLCellValue v, out string? warning)
    {
        warning = null;
        string? code = null;
        if (v.IsText)
        {
            code = InstrumentClassifier.Normalize(v.GetText());
        }
        else if (v.IsNumber && v.GetNumber() is var n && n >= 0 && n == Math.Floor(n) && n < 1_000_000)
        {
            code = ((long)n).ToString(CultureInfo.InvariantCulture);
            if (code.Length < 4)
            {
                warning = $"code {code} is stored as a number; read as {code.PadLeft(4, '0')}. Store codes as text to keep leading zeros.";
                code = code.PadLeft(4, '0');
            }
        }

        return InstrumentClassifier.IsValidCode(code) ? code : null;
    }

    private static decimal? Number(XLCellValue v) =>
        v.IsNumber ? (decimal)v.GetNumber() : v.IsText ? MarketNumber.ParseDecimal(v.GetText()) : null;

    private static DateOnly? Date(XLCellValue v) =>
        v.IsDateTime ? DateOnly.FromDateTime(v.GetDateTime())
        : v.IsNumber && v.GetNumber() is var n && n is > 1 and < 2_958_466 ? DateOnly.FromDateTime(DateTime.FromOADate(n))
        : v.IsText && DateOnly.TryParse(v.GetText(), CultureInfo.InvariantCulture, out var d) ? d
        : null;

    private static string? Text(XLCellValue v) =>
        v.IsText && v.GetText().Trim() is { Length: > 0 } t ? t : v.IsNumber ? v.GetNumber().ToString(CultureInfo.InvariantCulture) : null;

    private static bool IsEmpty(XLCellValue v) => v.IsBlank || (v.IsText && string.IsNullOrWhiteSpace(v.GetText()));

    private static (int Row, int Column)? FindHeader(IXLWorksheet sheet, string header)
    {
        for (var row = 1; row <= HeaderSearchRows; row++)
        {
            if (FindInRow(sheet, row, header) is { } col)
            {
                return (row, col);
            }
        }

        return null;
    }

    private static int? FindInRow(IXLWorksheet sheet, int row, string header)
    {
        var last = sheet.Row(row).LastCellUsed()?.Address.ColumnNumber ?? 0;
        for (var col = 1; col <= last; col++)
        {
            var v = sheet.Cell(row, col).CachedValue;
            if (v.IsText && v.GetText().Trim() == header)
            {
                return col;
            }
        }

        return null;
    }
}
