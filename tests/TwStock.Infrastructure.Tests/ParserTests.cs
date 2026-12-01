using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Infrastructure.Providers;

namespace TwStock.Infrastructure.Tests;

public class ParserTests
{
    private static readonly DateOnly Nov30 = new(2026, 11, 30);

    // ---------- ISIN lists ----------

    /// <req>REQ-INS-2</req>
    /// <req>REQ-INS-3</req>
    /// <req>REQ-L10N-5</req>
    [Fact]
    public void REQ_INS_2_twse_isin_list_is_decoded_and_classified()
    {
        var list = IsinParser.Parse(Samples.Bytes("isin_twse.html"), Market.Twse);
        var byCode = list.ToDictionary(i => i.Code);

        Assert.Equal(new Instrument("1101", "台泥", Market.Twse, InstrumentType.Stock), byCode["1101"]);
        Assert.Equal(new Instrument("0050", "元大台灣50", Market.Twse, InstrumentType.Etf), byCode["0050"]);
        Assert.Equal(new Instrument("00400A", "主動國泰動能高息", Market.Twse, InstrumentType.Etf), byCode["00400A"]);
        Assert.Equal(InstrumentType.Etf, byCode["006208"].Type);
        Assert.Equal(InstrumentType.Stock, byCode["2237"].Type);      // 創新板
        Assert.Equal(InstrumentType.Stock, byCode["910322"].Type);    // TDR, 6 digits
        Assert.All(list, i => Assert.Equal(Market.Twse, i.Market));
    }

    /// <req>REQ-INS-2</req>
    [Fact]
    public void REQ_INS_2_warrants_preferred_etn_and_reits_are_excluded()
    {
        var codes = IsinParser.Parse(Samples.Bytes("isin_twse.html"), Market.Twse).Select(i => i.Code).ToHashSet();

        Assert.DoesNotContain("030001", codes);  // warrant
        Assert.DoesNotContain("1101B", codes);   // preferred share
        Assert.DoesNotContain("020000", codes);  // ETN
        Assert.DoesNotContain("01001T", codes);  // REIT
        Assert.Equal(4 + 3 + 7 + 3, codes.Count); // 股票 4, 創新板 3, ETF 7, TDR 3
    }

    /// <req>REQ-INS-2</req>
    /// <req>REQ-INS-4</req>
    [Fact]
    public void REQ_INS_4_tpex_list_includes_bond_etfs()
    {
        var list = IsinParser.Parse(Samples.Bytes("isin_tpex.html"), Market.Tpex);
        var byCode = list.ToDictionary(i => i.Code);

        Assert.Equal(new Instrument("00679B", "元大美債20年", Market.Tpex, InstrumentType.Etf), byCode["00679B"]);
        Assert.Equal(InstrumentType.Etf, byCode["00720B"].Type);
        Assert.Equal(new Instrument("6488", "環球晶", Market.Tpex, InstrumentType.Stock), byCode["6488"]);
        Assert.DoesNotContain("8349A", byCode.Keys);   // preferred share
        Assert.DoesNotContain("01111S", byCode.Keys);  // asset-backed security
        Assert.DoesNotContain("700019", byCode.Keys);  // warrant
    }

    /// <req>REQ-L10N-6</req>
    [Fact]
    public void Isin_page_must_be_decoded_as_ms950_not_utf8()
    {
        var wrong = System.Text.Encoding.UTF8.GetString(Samples.Bytes("isin_twse.html"));

        Assert.DoesNotContain("台泥", wrong, StringComparison.Ordinal);
        Assert.Contains("台泥", IsinParser.Big5.GetString(Samples.Bytes("isin_twse.html")), StringComparison.Ordinal);
    }

    // ---------- BWIBBU_ALL ----------

    /// <req>REQ-DAT-5</req>
    /// <req>REQ-DAT-6</req>
    /// <req>REQ-QRY-4</req>
    [Fact]
    public void REQ_DAT_5_bwibbu_rows_with_roc_dates_and_blank_values_as_null()
    {
        var rows = OpenApiParser.ParseBwibbu(Samples.Text("bwibbu_all.json")).ToDictionary(r => r.Code);

        Assert.Equal(5, rows.Count);
        Assert.Equal(new StockValuation(Nov30, "1101", "台泥", 73.00m, 3.13m, 0.82m), rows["1101"]);
        Assert.Equal(new StockValuation(Nov30, "1213", "大飲", null, null, 0.69m), rows["1213"]);
        Assert.Equal(new StockValuation(Nov30, "1218", "泰山", null, 11.53m, 0.50m), rows["1218"]);
        Assert.DoesNotContain(rows.Keys, c => c.StartsWith("00", StringComparison.Ordinal)); // REQ-QRY-8: no ETFs in BWIBBU
    }

    /// <req>REQ-DAT-2</req>
    [Theory]
    [InlineData("<html>maintenance</html>")]
    [InlineData("{\"stat\":\"error\"}")]
    public void REQ_DAT_2_unexpected_payload_is_a_market_data_error(string payload)
    {
        var e = Assert.Throws<MarketDataException>(() => OpenApiParser.ParseBwibbu(payload));

        Assert.Equal(OpenApiParser.BwibbuSource, e.Provider);
    }

    // ---------- STOCK_DAY_ALL ----------

    /// <req>REQ-PF-5</req>
    [Fact]
    public void REQ_PF_5_stock_day_all_quotes_and_prices()
    {
        var snapshot = OpenApiParser.ParseStockDayAll(Samples.Text("stock_day_all.json"));
        var quotes = snapshot.Quotes.ToDictionary(q => q.Code);
        var prices = snapshot.Prices.ToDictionary(p => p.Code);

        Assert.Equal(Market.Twse, snapshot.Market);
        Assert.Equal(new MarketQuote("0050", "元大台灣50", Market.Twse, 96.90m, 4.5m, Nov30, OpenApiParser.StockDayAllSource), quotes["0050"]);
        Assert.Equal(-0.51m, quotes["00632R"].Change);   // falls have a sign, rises do not
        Assert.Equal(100m, quotes["2330"].Change);
        Assert.Equal(new DailyPrice("2330", Nov30, 2225m, 2295m, 2205m, 2280m, 67_300_182, 100m, OpenApiParser.StockDayAllSource), prices["2330"]);
    }

    /// <req>REQ-PF-6</req>
    [Fact]
    public void REQ_PF_6_untraded_rows_have_a_quote_without_close_and_no_price_row()
    {
        var snapshot = OpenApiParser.ParseStockDayAll(Samples.Text("stock_day_all.json"));

        Assert.Null(snapshot.Quotes.Single(q => q.Code == "00643K").Close);
        Assert.DoesNotContain(snapshot.Prices, p => p.Code == "00643K");
        Assert.Equal(7, snapshot.Quotes.Count);
        Assert.Equal(6, snapshot.Prices.Count);
    }

    // ---------- TPEx mainboard quotes ----------

    /// <req>REQ-PF-5</req>
    /// <req>REQ-PF-6</req>
    [Fact]
    public void REQ_PF_5_tpex_quotes_with_signed_changes_and_dash_placeholders()
    {
        var snapshot = OpenApiParser.ParseTpexQuotes(Samples.Text("tpex_mainboard_quotes.json"));
        var quotes = snapshot.Quotes.ToDictionary(q => q.Code);
        var dec1 = new DateOnly(2026, 12, 1);

        Assert.Equal(Market.Tpex, snapshot.Market);
        Assert.Equal(new MarketQuote("00679B", "元大美債20年", Market.Tpex, 26.23m, -0.14m, dec1, OpenApiParser.TpexQuotesSource), quotes["00679B"]);
        Assert.Equal(0.20m, quotes["1240"].Change);
        Assert.Null(quotes["00870B"].Close);  // "----"
        Assert.Null(quotes["00870B"].Change); // "---"
        Assert.Equal(12_984_000, snapshot.Prices.Single(p => p.Code == "00679B").Volume); // shares, not thousands
        Assert.DoesNotContain(snapshot.Prices, p => p.Code is "00870B" or "00982B" or "020001");
    }

    // ---------- Holidays ----------

    /// <req>REQ-DAT-10</req>
    [Fact]
    public void REQ_DAT_10_holiday_notices_about_trading_days_are_not_closures()
    {
        var list = HolidayParser.Parse(Samples.Text("holiday_2026.json"));
        var byDate = list.ToDictionary(h => h.Date);

        Assert.Equal(27, list.Count);
        Assert.True(byDate[new DateOnly(2026, 1, 1)].IsClosed);    // 開國紀念日
        Assert.False(byDate[new DateOnly(2026, 1, 2)].IsClosed);   // 國曆新年開始交易日
        Assert.False(byDate[new DateOnly(2026, 2, 11)].IsClosed);  // 農曆春節前最後交易日
        Assert.True(byDate[new DateOnly(2026, 2, 12)].IsClosed);   // 市場無交易，僅辦理結算交割作業
        Assert.True(byDate[new DateOnly(2026, 2, 16)].IsClosed);   // 春節
        Assert.False(byDate[new DateOnly(2026, 2, 23)].IsClosed);  // 春節後開始交易日
        Assert.Equal(3, list.Count(h => !h.IsClosed));
        Assert.DoesNotContain("<br>", byDate[new DateOnly(2026, 2, 11)].Description, StringComparison.OrdinalIgnoreCase);
    }

    /// <req>REQ-DAT-2</req>
    [Fact]
    public void REQ_DAT_2_holiday_error_status_is_reported()
    {
        Assert.Throws<MarketDataException>(() => HolidayParser.Parse("{\"stat\":\"很抱歉，沒有符合條件的資料!\",\"data\":null}"));
    }
}
