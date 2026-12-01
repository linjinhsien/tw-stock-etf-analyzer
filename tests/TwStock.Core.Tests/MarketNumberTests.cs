using TwStock.Core.Parsing;

namespace TwStock.Core.Tests;

public class MarketNumberTests
{
    /// <req>REQ-QRY-4</req>
    [Theory]
    [InlineData("73.00", "73.00")]
    [InlineData("3.13", "3.13")]
    [InlineData("1,234.5", "1234.5")]
    [InlineData("+0.27", "0.27")]       // TPEx Change
    [InlineData("-0.06", "-0.06")]
    [InlineData("0.7200", "0.7200")]    // STOCK_DAY_ALL Change
    [InlineData(" 26.40 ", "26.40")]
    public void REQ_QRY_4_parses_published_numbers(string text, string expected)
    {
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), MarketNumber.ParseDecimal(text));
    }

    /// <req>REQ-QRY-4</req>
    /// <req>REQ-PF-7</req>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    [InlineData("--")]
    [InlineData("---")]
    [InlineData("N/A")]
    [InlineData("#N/A")]
    [InlineData("#REF!")]
    [InlineData("X0.00")]   // TWSE: price not comparable (ex-rights/dividend)
    [InlineData("除息")]
    [InlineData("1-2")]
    public void REQ_QRY_4_blank_and_placeholder_values_are_null(string? text)
    {
        Assert.Null(MarketNumber.ParseDecimal(text));
        Assert.Null(MarketNumber.ParseLong(text));
    }

    /// <req>REQ-QRY-4</req>
    [Theory]
    [InlineData("51210909", 51210909L)]
    [InlineData("22,143", 22143L)]
    [InlineData("1000.0", 1000L)]   // Excel share counts
    public void REQ_QRY_4_parses_whole_numbers(string text, long expected)
    {
        Assert.Equal(expected, MarketNumber.ParseLong(text));
    }

    /// <req>REQ-QRY-4</req>
    [Fact]
    public void REQ_QRY_4_fractional_values_are_not_whole_numbers()
    {
        Assert.Null(MarketNumber.ParseLong("12.5"));
    }

    /// <req>REQ-QRY-4</req>
    [Fact]
    public void REQ_QRY_4_parsing_ignores_current_culture()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE"); // ',' is the decimal mark
            Assert.Equal(1234.5m, MarketNumber.ParseDecimal("1,234.5"));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }
}
