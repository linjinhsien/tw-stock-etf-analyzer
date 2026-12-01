using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using TwStock.UI.Components;
using TwStock.UI.Localization;
namespace TwStock.UI.Tests;
/// <summary>The sortable table shared by the portfolio and the query console.</summary>
public sealed class DataTableTests : BunitContext
{
    public DataTableTests()
    {
        Services.AddTwStockUi();
        Services.GetRequiredService<CultureState>().Set("en-US");
    }
    private static readonly IReadOnlyList<DataTable.Column> Columns = [new("Name"), new("Amount")];
    private static object?[] Row(string name, object? amount) => [name, amount];
    private IRenderedComponent<DataTable> Table(IReadOnlyList<object?[]> rows, int sortColumn = -1, bool descending = false) =>
        Render<DataTable>(p => p
            .Add(x => x.Columns, Columns)
            .Add(x => x.Rows, rows)
            .Add(x => x.InitialSortColumn, sortColumn)
            .Add(x => x.InitialDescending, descending));
    private static List<string> Names(IRenderedComponent<DataTable> cut) =>
        cut.FindAll("tbody tr").Select(r => r.QuerySelectorAll("td")[0].TextContent.Trim()).ToList();
    private static void Click(IRenderedComponent<DataTable> cut, string header) =>
        cut.FindAll("th button").Single(b => b.TextContent.Trim().StartsWith(header, StringComparison.Ordinal)).Click();
    private static readonly IReadOnlyList<object?[]> Mixed = [Row("b", 20m), Row("n", null), Row("a", 5m), Row("c", 100m)];
    /// <req>REQ-QRY-3</req>
    [Fact]
    public void REQ_QRY_3_without_an_initial_sort_rows_keep_their_given_order()
    {
        Assert.Equal(["b", "n", "a", "c"], Names(Table(Mixed)));
    }
    /// <req>REQ-QRY-3</req>
    [Fact]
    public void REQ_QRY_3_text_columns_sort_ascending_first_then_descending()
    {
        var cut = Table(Mixed);
        Click(cut, "Name");
        Assert.Equal(["a", "b", "c", "n"], Names(cut));
        Click(cut, "Name");
        Assert.Equal(["n", "c", "b", "a"], Names(cut));
    }
    /// <req>REQ-QRY-3</req>
    [Fact]
    public void REQ_QRY_3_number_columns_sort_descending_first_then_ascending_with_nulls_last()
    {
        var cut = Table(Mixed);
        Click(cut, "Amount");
        Assert.Equal(["c", "b", "a", "n"], Names(cut));
        Click(cut, "Amount");
        Assert.Equal(["a", "b", "c", "n"], Names(cut));
    }
    /// <req>REQ-QRY-3</req>
    [Fact]
    public void REQ_QRY_3_numbers_sort_by_value_not_by_text()
    {
        var cut = Table([Row("x", 9), Row("y", 10), Row("z", 100)]);
        Click(cut, "Amount");
        Assert.Equal(["z", "y", "x"], Names(cut));
    }
    /// <req>REQ-PF-8</req>
    [Fact]
    public void REQ_PF_8_initial_sort_is_applied_and_reported_to_assistive_technology()
    {
        var cut = Table(Mixed, sortColumn: 1, descending: true);
        Assert.Equal(["c", "b", "a", "n"], Names(cut));
        var th = cut.FindAll("th");
        Assert.Equal("none", th[0].GetAttribute("aria-sort"));
        Assert.Equal("descending", th[1].GetAttribute("aria-sort"));
        Click(cut, "Amount");
        Assert.Equal("ascending", cut.FindAll("th")[1].GetAttribute("aria-sort"));
    }
    /// <req>REQ-PF-8</req>
    [Fact]
    public void REQ_PF_8_sort_survives_a_rerender_with_new_rows()
    {
        var cut = Table(Mixed);
        Click(cut, "Name");
        cut.Render(p => p.Add(x => x.Rows, [Row("q", 1m), Row("d", 2m)]));
        Assert.Equal(["d", "q"], Names(cut));
    }
    /// <req>REQ-QRY-7</req>
    [Fact]
    public void REQ_QRY_7_numbers_are_grouped_and_null_is_a_dash()
    {
        var cut = Table([Row("whole", 1234567m), Row("fraction", 1234.5m), Row("count", 4200), Row("missing", null), Row("when", new DateOnly(2026, 11, 30))]);
        var cells = cut.FindAll("tbody tr").ToDictionary(r => r.QuerySelectorAll("td")[0].TextContent.Trim(), r => r.QuerySelectorAll("td")[1].TextContent.Trim());
        Assert.Equal("1,234,567", cells["whole"]);
        Assert.Equal("1,234.50", cells["fraction"]);
        Assert.Equal("4,200", cells["count"]);
        Assert.Equal("—", cells["missing"]);
        Assert.Equal("2026/11/30", cells["when"]);
    }
    /// <req>REQ-QRY-7</req>
    [Fact]
    public void REQ_QRY_7_number_cells_are_right_aligned_through_the_num_class()
    {
        var cut = Table(Mixed);
        Assert.Contains("num", cut.FindAll("th")[1].ClassList);
        Assert.DoesNotContain("num", cut.FindAll("th")[0].ClassList);
        Assert.All(cut.FindAll("tbody tr").Select(r => r.QuerySelectorAll("td")[1]), td => Assert.Contains("num", td.ClassList));
    }
    /// <req>REQ-PF-8</req>
    [Fact]
    public void REQ_PF_8_custom_format_and_css_are_used_for_cells()
    {
        IReadOnlyList<DataTable.Column> columns =
        [
            new("Name"),
            new("Change", x => x is decimal d ? (d > 0 ? "+" : "") + d.ToString("N2", CultureInfo.CurrentCulture) : "—", x => x is decimal d && d > 0 ? "up" : "down"),
        ];
        var cut = Render<DataTable>(p => p.Add(x => x.Columns, columns).Add(x => x.Rows, [Row("a", 1.5m)]));
        var td = cut.FindAll("tbody td")[1];
        Assert.Equal("+1.50", td.TextContent.Trim());
        Assert.Contains("up", td.ClassList);
    }
    /// <req>REQ-NFR-5</req>
    [Fact]
    public void REQ_NFR_5_an_empty_table_renders_headers_only_and_short_rows_do_not_throw()
    {
        var empty = Table([]);
        Assert.Equal(2, empty.FindAll("th").Count);
        Assert.Empty(empty.FindAll("tbody tr"));
        var shortRow = Table([new object?[] { "only" }]);
        Assert.Equal("—", shortRow.FindAll("tbody td")[1].TextContent.Trim());
    }
    /// <req>REQ-L10N-2</req>
    [Theory]
    [InlineData(null, "—")]
    [InlineData(true, "✓")]
    [InlineData(1234.5, "1,234.50")]
    [InlineData("text", "text")]
    public void REQ_L10N_2_default_format_covers_other_value_types(object? value, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        try
        {
            Assert.Equal(expected, DataTable.DefaultFormat(value));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
