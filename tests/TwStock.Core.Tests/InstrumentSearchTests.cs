using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;

namespace TwStock.Core.Tests;

public class InstrumentSearchTests
{
    private static readonly IReadOnlyList<Instrument> All =
    [
        new("2330", "台積電", Market.Twse, InstrumentType.Stock),
        new("2317", "鴻海", Market.Twse, InstrumentType.Stock),
        new("0050", "元大台灣50", Market.Twse, InstrumentType.Etf),
        new("00679B", "元大美債20年", Market.Tpex, InstrumentType.Etf),
        new("6488", "環球晶", Market.Tpex, InstrumentType.Stock),
    ];

    /// <req>REQ-INS-10</req>
    [Fact]
    public void REQ_INS_10_code_prefix_matches_come_first_ordered_by_code_and_carry_the_market()
    {
        var found = InstrumentSearch.Suggest(All, "00");
        Assert.Equal(["0050", "00679B"], found.Select(i => i.Code));
        Assert.Equal([Market.Twse, Market.Tpex], found.Select(i => i.Market));
    }

    /// <req>REQ-INS-10</req>
    [Fact]
    public void REQ_INS_10_a_letter_suffix_code_resolves_to_the_tpex_market_in_any_case()
    {
        var found = Assert.Single(InstrumentSearch.Suggest(All, " 00679b "));
        Assert.Equal(Market.Tpex, found.Market);
    }

    /// <req>REQ-INS-10</req>
    [Fact]
    public void REQ_INS_10_partial_name_matches_follow_code_matches()
    {
        var found = InstrumentSearch.Suggest(All, "元大");
        Assert.Equal(["0050", "00679B"], found.Select(i => i.Code));
        Assert.Equal(["2330"], InstrumentSearch.Suggest(All, "積電").Select(i => i.Code));
    }

    /// <req>REQ-INS-10</req>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void REQ_INS_10_blank_query_gives_no_suggestions(string? query) =>
        Assert.Empty(InstrumentSearch.Suggest(All, query));

    /// <req>REQ-INS-10</req>
    [Fact]
    public void REQ_INS_10_result_is_limited_to_max()
    {
        Assert.Single(InstrumentSearch.Suggest(All, "0", max: 1));
    }

    /// <req>REQ-DAT-8</req>
    [Theory]
    [InlineData(DateRangePreset.OneMonth, "2026-11-15")]
    [InlineData(DateRangePreset.ThreeMonths, "2026-09-15")]
    [InlineData(DateRangePreset.SixMonths, "2026-06-15")]
    [InlineData(DateRangePreset.TwelveMonths, "2025-12-15")]
    public void REQ_DAT_8_presets_end_today_and_start_the_given_months_earlier(DateRangePreset preset, string from)
    {
        var today = new DateOnly(2026, 12, 15);
        Assert.Equal((DateOnly.Parse(from), today), DateRanges.Resolve(preset, today));
    }

    /// <req>REQ-DAT-8</req>
    [Fact]
    public void REQ_DAT_8_custom_has_no_fixed_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DateRanges.Resolve(DateRangePreset.Custom, new DateOnly(2026, 12, 15)));
    }
}
