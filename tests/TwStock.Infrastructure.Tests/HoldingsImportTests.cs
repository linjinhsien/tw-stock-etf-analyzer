using ClosedXML.Excel;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;
using TwStock.Infrastructure.Excel;

namespace TwStock.Infrastructure.Tests;

/// <summary>
/// Import tests against a workbook built here with the same layout as a Google Sheets export of a holdings sheet.
/// The holdings are invented sample data, not anyone's real portfolio (REQ-PF-15, REQ-SEC-3).
/// </summary>
public class HoldingsImportTests
{
    private const string Sheet = "工作表2";

    /// <summary>
    /// Layout: A 股票名稱, B 股票代碼, C 股價 (ignored), D 持有股數, E market value (no header), F EPS, G PE, then an unrelated
    /// table to the right. Holdings end at the first empty row; the asset history follows below with Excel serial dates.
    /// </summary>
    internal static MemoryStream SampleWorkbook(Action<IXLWorksheet>? change = null)
    {
        using var book = new XLWorkbook();
        book.AddWorksheet("及時損益").Cell(1, 1).Value = "other sheet without a code column";
        var ws = book.AddWorksheet(Sheet);
        string[] headers = ["股票名稱", "股票代碼", "股價", "持有股數", "", "EPS", "PE", "占比", "股票名稱"];
        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
        }

        object[][] rows =
        [
            ["範例高股息", "0056", 48.96, 2000.0, 97920, XLError.NoValueAvailable, XLError.NoValueAvailable],
            ["範例債券", "00984D", 9.58, 3000.0, 28740, XLError.NoValueAvailable, XLError.NoValueAvailable],
            ["範例水泥", "1101", 25.3, 1208.0, 30562.4, 0.28, 89.18],
            ["範例數字代碼", 56, 48.96, 1000, 48960, "", ""],          // number-formatted code: leading zeros lost
            ["範例錯誤", XLError.CellReference, 10, 1000, 10000, "", ""], // #REF! code: skipped
            ["範例無股數", "2330", 2280, XLError.NoValueAvailable, 0, "", ""],
            ["\t範例前置Tab", "1712", 39.35, 1000.0, 39350, 2.62, 15.02],
            ["範例重複", "1101", 25.3, 2000.0, 50600, "", ""],
        ];
        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                ws.Cell(r + 2, c + 1).Value = rows[r][c] switch
                {
                    string s => s,
                    int n => n,
                    double d => d,
                    XLError e => e,
                    _ => Blank.Value,
                };
            }
        }

        // Row 10 empty, then a stray value above the history header (as in real exports), then the history.
        ws.Cell(11, 2).Value = 44222.0;
        ws.Cell(12, 2).Value = "日期";
        ws.Cell(12, 3).Value = "資產";
        ws.Cell(12, 4).Value = "增減百分比";
        ws.Cell(13, 2).Value = 44222.0; ws.Cell(13, 3).Value = 1000000.0;
        ws.Cell(14, 2).Value = 44223.0; ws.Cell(14, 3).Value = 1010000.0; ws.Cell(14, 5).Value = "note text";
        ws.Cell(16, 2).Value = 44224.0; ws.Cell(16, 3).Value = 999900.0;  // blank row 15 inside the history
        ws.Cell(17, 2).Value = "not a date"; ws.Cell(17, 3).Value = 5.0;
        ws.Cell(18, 3).Value = 1_020_000.0;  // amount without a date (real sheets stop filling dates)
        ws.Cell(19, 3).Value = 1_030_000.0;
        ws.Cell(20, 5).Value = "a note in another column only";

        change?.Invoke(ws);
        var stream = new MemoryStream();
        book.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }

    private static Task<HoldingsImport> Import(Stream s, HoldingsImportOptions? o = null) =>
        new HoldingsWorkbookImporter().ImportAsync(s, "holdings.xlsx", o);

    /// <req>REQ-PF-1</req>
    /// <req>REQ-PF-2</req>
    [Fact]
    public async Task REQ_PF_1_holdings_are_read_from_the_sheet_with_a_code_column()
    {
        var result = await Import(SampleWorkbook());

        Assert.Equal(Sheet, result.Sheet);
        // 0056 appears twice (text, then a number-formatted cell); the dictionary keeps its first position.
        Assert.Equal(["0056", "00984D", "1101", "1712"], result.Holdings.Select(h => h.Code));
        Assert.All(result.Holdings, h => Assert.Equal(HoldingSource.Imported, h.Source));
        Assert.All(result.Holdings, h => Assert.Null(h.AverageCost));
    }

    /// <req>REQ-PF-2</req>
    [Fact]
    public async Task REQ_PF_2_text_codes_keep_leading_zeros_and_suffixes()
    {
        var holdings = (await Import(SampleWorkbook())).Holdings.ToDictionary(h => h.Code);

        Assert.Equal(3000, holdings["00984D"].Shares);
        Assert.Equal("範例債券", holdings["00984D"].Name);
    }

    /// <req>REQ-PF-2</req>
    [Fact]
    public async Task REQ_PF_2_numeric_code_is_padded_with_a_warning()
    {
        var result = await Import(SampleWorkbook());

        Assert.Contains(result.Warnings, w => w.Contains("Row 5", StringComparison.Ordinal) && w.Contains("0056", StringComparison.Ordinal));
        Assert.Equal(1000, result.Holdings.Single(h => h.Code == "0056").Shares); // row 5 (1,000) is the last 0056 row
        Assert.Contains(result.Warnings, w => w.Contains("0056 appears more than once", StringComparison.Ordinal));
    }

    /// <req>REQ-PF-7</req>
    /// <req>REQ-PF-13</req>
    [Fact]
    public async Task REQ_PF_7_error_values_are_skipped_with_reasons_and_do_not_stop_the_import()
    {
        var result = await Import(SampleWorkbook());

        Assert.Equal(8, result.RowsRead);
        Assert.Contains(result.Skipped, s => s.Row == 6 && s.Reason.Contains("#REF!", StringComparison.Ordinal));
        Assert.Contains(result.Skipped, s => s.Row == 7 && s.Reason.Contains("2330", StringComparison.Ordinal));
        Assert.Contains(result.Holdings, h => h.Code == "1712"); // rows after the errors are still read
    }

    /// <req>REQ-PF-1</req>
    [Fact]
    public async Task REQ_PF_1_names_are_trimmed_and_duplicates_keep_the_last_row()
    {
        var holdings = (await Import(SampleWorkbook())).Holdings.ToDictionary(h => h.Code);

        Assert.Equal("範例前置Tab", holdings["1712"].Name);
        Assert.Equal(2000, holdings["1101"].Shares);
        Assert.Equal("範例重複", holdings["1101"].Name);
    }

    /// <req>REQ-PF-5</req>
    [Fact]
    public async Task REQ_PF_5_the_price_column_is_not_imported()
    {
        var result = await Import(SampleWorkbook(ws => ws.Cell(2, 3).Value = XLError.NoValueAvailable));

        Assert.Contains(result.Holdings, h => h.Code == "0056"); // a broken price does not matter
    }

    /// <req>REQ-PF-11</req>
    [Fact]
    public async Task REQ_PF_11_asset_history_with_excel_serial_dates_and_daily_change()
    {
        var result = await Import(SampleWorkbook());

        Assert.Equal(
            [new AssetHistoryPoint(new DateOnly(2021, 1, 26), 1_000_000m), new(new DateOnly(2021, 1, 27), 1_010_000m), new(new DateOnly(2021, 1, 28), 999_900m)],
            result.AssetHistory);
        Assert.Contains(result.Skipped, s => s.Row == 17 && s.Reason.StartsWith("asset history", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Skipped, s => s.Row is 18 or 19 or 20);
        Assert.Contains("2 rows have an amount but no date (rows 18–19)", Assert.Single(result.Warnings, w => w.StartsWith("Asset history", StringComparison.Ordinal)), StringComparison.Ordinal);

        var changes = AssetHistory.WithChanges(result.AssetHistory);
        Assert.Null(changes[0].ChangePercent);
        Assert.Equal(1m, changes[1].ChangePercent);
        Assert.Equal(-1m, changes[2].ChangePercent);
    }

    /// <req>REQ-PF-1</req>
    [Fact]
    public async Task REQ_PF_1_a_named_sheet_can_be_chosen()
    {
        var e = await Assert.ThrowsAsync<HoldingsImportException>(() => Import(SampleWorkbook(), new HoldingsImportOptions { SheetName = "工作表9" }));

        Assert.Contains("工作表2", e.Message, StringComparison.Ordinal);
        Assert.Equal(Sheet, (await Import(SampleWorkbook(), new HoldingsImportOptions { SheetName = Sheet })).Sheet);
    }

    /// <req>REQ-SEC-4</req>
    [Theory]
    [InlineData("holdings.xls")]
    [InlineData("holdings.csv")]
    [InlineData("holdings.xlsx.exe")]
    public async Task REQ_SEC_4_only_xlsx_files_are_accepted(string name)
    {
        await Assert.ThrowsAsync<HoldingsImportException>(() => new HoldingsWorkbookImporter().ImportAsync(SampleWorkbook(), name));
    }

    /// <req>REQ-SEC-4</req>
    [Fact]
    public async Task REQ_SEC_4_files_over_the_size_limit_are_refused()
    {
        using var big = new MemoryStream(new byte[2048]);

        var e = await Assert.ThrowsAsync<HoldingsImportException>(() => Import(big, new HoldingsImportOptions { MaxBytes = 1024 }));

        Assert.Contains("larger than", e.Message, StringComparison.Ordinal);
    }

    /// <req>REQ-SEC-4</req>
    [Fact]
    public async Task REQ_SEC_4_a_file_that_is_not_a_workbook_is_refused()
    {
        using var junk = new MemoryStream("PK not really a zip"u8.ToArray());

        await Assert.ThrowsAsync<HoldingsImportException>(() => Import(junk));
    }

    /// <req>REQ-PF-1</req>
    [Fact]
    public async Task REQ_PF_1_workbook_without_a_code_column_is_refused()
    {
        var stream = new MemoryStream();
        using (var book = new XLWorkbook())
        {
            book.AddWorksheet("Sheet1").Cell(1, 1).Value = "nothing here";
            book.SaveAs(stream);
        }

        stream.Position = 0;
        await Assert.ThrowsAsync<HoldingsImportException>(() => Import(stream));
    }

    /// <req>REQ-PF-15</req>
    [Fact]
    public void REQ_PF_15_the_repository_contains_no_workbook_files()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "TwStock.sln")))
        {
            root = root.Parent;
        }

        var workbooks = Directory.EnumerateFiles(root!.FullName, "*.xls*", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

        Assert.Empty(workbooks);
    }
}
