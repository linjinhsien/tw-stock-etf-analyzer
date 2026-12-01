using TwStock.Core.Time;

namespace TwStock.Core.Tests;

public class RocDateTests
{
    /// <req>REQ-DAT-6</req>
    [Theory]
    [InlineData("1151130", 2026, 11, 30)] // BWIBBU_ALL / STOCK_DAY_ALL "Date"
    [InlineData("1160101", 2027, 1, 1)]   // holidaySchedule
    [InlineData("115/11/02", 2026, 11, 2)] // STOCK_DAY and TPEx tradingStock rows
    [InlineData("115-11-02", 2026, 11, 2)]
    [InlineData("99/1/5", 2010, 1, 5)]
    [InlineData("991231", 2010, 12, 31)]
    [InlineData(" 1130229 ", 2024, 2, 29)] // leap day, surrounding spaces
    public void REQ_DAT_6_parses_roc_dates(string text, int year, int month, int day)
    {
        Assert.True(RocDate.TryParse(text, out var date));
        Assert.Equal(new DateOnly(year, month, day), date);
        Assert.Equal(new DateOnly(year, month, day), RocDate.Parse(text));
    }

    /// <req>REQ-DAT-6</req>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1151332")]   // day 32
    [InlineData("1151301")]   // month 13
    [InlineData("1150229")]   // 2026 is not a leap year
    [InlineData("0001231")]   // ROC year 0
    [InlineData("115/11")]
    [InlineData("115/1a/02")]
    [InlineData("20261130")]  // Gregorian, 8 digits
    [InlineData("11511301")]
    public void REQ_DAT_6_rejects_invalid_roc_dates(string? text)
    {
        Assert.False(RocDate.TryParse(text, out _));
    }

    /// <req>REQ-DAT-6</req>
    [Fact]
    public void REQ_DAT_6_formats_roc_dates()
    {
        var date = new DateOnly(2026, 11, 2);

        Assert.Equal("115/11/02", RocDate.ToRocString(date));
        Assert.Equal("115-11-02", RocDate.ToRocString(date, '-'));
        Assert.Equal("1151102", RocDate.ToCompactRocString(date));
        Assert.Equal(115, RocDate.RocYear(date));
    }

    /// <req>REQ-DAT-6</req>
    [Fact]
    public void REQ_DAT_6_round_trips()
    {
        for (var d = new DateOnly(2024, 1, 1); d <= new DateOnly(2026, 12, 31); d = d.AddDays(1))
        {
            Assert.Equal(d, RocDate.Parse(RocDate.ToCompactRocString(d)));
            Assert.Equal(d, RocDate.Parse(RocDate.ToRocString(d)));
        }
    }
}
