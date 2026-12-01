using TwStock.Core.Instruments;
using TwStock.Core.Models;

namespace TwStock.Core.Tests;

public class InstrumentClassifierTests
{
    /// <req>REQ-INS-3</req>
    [Theory]
    [InlineData("0050")]
    [InlineData("0056")]
    [InlineData("006208")]
    [InlineData("00878")]
    [InlineData("00919")]
    [InlineData("00929")]
    [InlineData("00679B")]  // bond ETF on TPEx
    [InlineData("00400A")]  // active ETF
    [InlineData("009819")]
    [InlineData("00955")]
    public void REQ_INS_3_codes_starting_with_00_are_etfs(string code)
    {
        Assert.Equal(InstrumentType.Etf, InstrumentClassifier.Classify(code));
    }

    /// <req>REQ-INS-3</req>
    [Theory]
    [InlineData("2330")]
    [InlineData("1101")]
    [InlineData("2891")]
    [InlineData("6184")]
    public void REQ_INS_3_other_codes_are_stocks(string code)
    {
        Assert.Equal(InstrumentType.Stock, InstrumentClassifier.Classify(code));
    }

    /// <req>REQ-INS-3</req>
    [Theory]
    [InlineData("ETF", InstrumentType.Etf)]
    [InlineData("上市ETF", InstrumentType.Etf)]
    [InlineData("股票", InstrumentType.Stock)]
    [InlineData(null, InstrumentType.Stock)]
    public void REQ_INS_3_security_type_field_can_mark_an_etf(string? securityType, InstrumentType expected)
    {
        Assert.Equal(expected, InstrumentClassifier.Classify("1234", securityType));
    }

    /// <req>REQ-PF-2</req>
    [Theory]
    [InlineData("0056", "0056")]
    [InlineData("\t0056 ", "0056")]
    [InlineData("00984d", "00984D")]
    [InlineData("009819", "009819")]
    public void REQ_PF_2_normalize_keeps_leading_zeros_and_suffixes(string input, string expected)
    {
        Assert.Equal(expected, InstrumentClassifier.Normalize(input));
    }

    /// <req>REQ-PF-2</req>
    [Theory]
    [InlineData("2330", true)]
    [InlineData("0056", true)]
    [InlineData("00679B", true)]
    [InlineData("006208", true)]
    [InlineData("56", false)]       // leading zeros lost, e.g. a number-formatted Excel cell
    [InlineData("0056AB", false)]
    [InlineData("12345678", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void REQ_PF_2_validates_codes(string? code, bool expected)
    {
        Assert.Equal(expected, InstrumentClassifier.IsValidCode(code));
    }
}
