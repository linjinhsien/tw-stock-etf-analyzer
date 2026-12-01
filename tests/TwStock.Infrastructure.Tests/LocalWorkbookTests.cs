using TwStock.Infrastructure.Excel;
using Xunit.Abstractions;

namespace TwStock.Infrastructure.Tests;

/// <summary>Runs only when TWSTOCK_REAL_XLSX points at a workbook on this machine. The file is read, never copied or committed.</summary>
public sealed class LocalWorkbookFactAttribute : FactAttribute
{
    public LocalWorkbookFactAttribute()
    {
        var path = Environment.GetEnvironmentVariable("TWSTOCK_REAL_XLSX");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Skip = "Set TWSTOCK_REAL_XLSX to a local .xlsx file to check the importer against it.";
        }
    }
}

[Trait("Category", "Local")]
public sealed class LocalWorkbookTests(ITestOutputHelper output)
{
    /// <req>REQ-PF-1</req>
    /// <req>REQ-PF-13</req>
    [LocalWorkbookFact]
    public async Task Import_the_local_workbook_and_print_the_report()
    {
        var path = Environment.GetEnvironmentVariable("TWSTOCK_REAL_XLSX")!;
        await using var file = File.OpenRead(path);

        var result = await new HoldingsWorkbookImporter().ImportAsync(file, Path.GetFileName(path));

        output.WriteLine($"Sheet: {result.Sheet}; rows read: {result.RowsRead}; imported: {result.Holdings.Count}; skipped: {result.Skipped.Count}; warnings: {result.Warnings.Count}");
        foreach (var h in result.Holdings)
        {
            output.WriteLine($"  {h.Code,-7} {h.Shares,8:N0}  {h.Name}");
        }

        foreach (var s in result.Skipped)
        {
            output.WriteLine($"  skipped row {s.Row}: {s.Reason}");
        }

        foreach (var w in result.Warnings)
        {
            output.WriteLine($"  warning: {w}");
        }

        if (result.AssetHistory.Count > 0)
        {
            output.WriteLine($"Asset history: {result.AssetHistory.Count} points, {result.AssetHistory.Min(p => p.Date)} to {result.AssetHistory.Max(p => p.Date)}");
        }

        Assert.NotEmpty(result.Holdings);
    }
}
