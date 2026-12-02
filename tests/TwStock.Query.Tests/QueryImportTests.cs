using System.Text;
using TwStock.Query;

namespace TwStock.Query.Tests;

/// <summary>Validation of files chosen for import (REQ-QRY-11, REQ-SEC-4).</summary>
public sealed class QueryImportTests
{
    /// <req>REQ-QRY-11</req>
    [Fact]
    public void REQ_QRY_11_linq_bytes_round_trip_through_import_with_chinese_name()
    {
        var bytes = QueryLibrary.ToLinqBytes("高殖利率 <A&B>", "var x = 1;\nx");
        var import = QueryLibrary.ParseImport("whatever.LINQ", bytes);
        Assert.True(import.Succeeded);
        Assert.Equal("高殖利率 <A&B>", import.Name);
        Assert.Equal("var x = 1;\nx", import.Text);
        Assert.NotEqual(0xEF, bytes[0]);
    }

    /// <req>REQ-QRY-11</req>
    [Theory]
    [InlineData("q.cs")]
    [InlineData("q.linq.exe")]
    [InlineData("q")]
    public void REQ_QRY_11_other_extensions_are_refused(string name) =>
        Assert.Equal(QueryImportError.BadExtension, QueryLibrary.ParseImport(name, "Holdings"u8.ToArray()).Error);

    /// <req>REQ-QRY-11</req>
    [Fact]
    public void REQ_QRY_11_txt_without_header_is_named_after_the_file_and_a_bom_is_tolerated()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat("Holdings.Count()"u8.ToArray()).ToArray();
        var import = QueryLibrary.ParseImport("我的查詢.txt", bytes);
        Assert.Equal("我的查詢", import.Name);
        Assert.Equal("Holdings.Count()", import.Text);
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public void REQ_QRY_11_files_over_one_megabyte_are_refused_but_exactly_one_megabyte_is_taken()
    {
        Assert.Equal(QueryImportError.TooLarge, QueryLibrary.ParseImport("a.txt", new byte[QueryLibrary.MaxImportBytes + 1]).Error);
        Assert.True(QueryLibrary.ParseImport("a.txt", Enumerable.Repeat((byte)'x', QueryLibrary.MaxImportBytes).ToArray()).Succeeded);
    }

    /// <req>REQ-QRY-11</req>
    [Fact]
    public void REQ_QRY_11_invalid_utf8_is_refused() =>
        Assert.Equal(QueryImportError.NotUtf8, QueryLibrary.ParseImport("a.txt", [0xFF, 0xFE, 0x41, 0x80]).Error);
}
