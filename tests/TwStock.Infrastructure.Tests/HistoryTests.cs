using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Services;
using TwStock.Infrastructure.Http;
using TwStock.Infrastructure.Providers;

namespace TwStock.Infrastructure.Tests;

public class HistoryParserTests
{
    /// <req>REQ-DAT-1</req>
    /// <req>REQ-DAT-6</req>
    [Fact]
    public void REQ_DAT_1_twse_stock_day_month()
    {
        var rows = HistoryParser.ParseTwseStockDay(Samples.Text("twse_stock_day_2330_202611.json"), "2330");

        Assert.Equal(21, rows.Count);
        Assert.Equal(new DailyPrice("2330", new DateOnly(2026, 11, 2), 2310m, 2345m, 2310m, 2330m, 41_165_068, -40m, HistoryParser.TwseSource), rows[0]);
        Assert.Equal(new DailyPrice("2330", new DateOnly(2026, 11, 30), 2225m, 2295m, 2205m, 2280m, 67_300_182, 100m, HistoryParser.TwseSource), rows[^1]);
    }

    /// <req>REQ-DAT-1</req>
    [Fact]
    public void REQ_DAT_1_twse_no_data_message_is_an_empty_month_not_an_error()
    {
        Assert.Empty(HistoryParser.ParseTwseStockDay(Samples.Text("twse_stock_day_nodata.json"), "6488"));
    }

    /// <req>REQ-DAT-2</req>
    [Fact]
    public void REQ_DAT_2_twse_other_status_is_an_error()
    {
        Assert.Throws<MarketDataException>(() => HistoryParser.ParseTwseStockDay("{\"stat\":\"查詢日期大於今日，請重新查詢!\"}", "2330"));
    }

    /// <req>REQ-DAT-1</req>
    [Fact]
    public void REQ_DAT_1_tpex_trading_stock_month_volume_in_lots_is_converted_to_shares()
    {
        var rows = HistoryParser.ParseTpexTradingStock(Samples.Text("tpex_trading_stock_00679B_202611.json"), "00679B");

        Assert.Equal(21, rows.Count);
        Assert.Equal(new DailyPrice("00679B", new DateOnly(2026, 11, 2), 26.31m, 26.52m, 26.31m, 26.40m, 22_143_000, -0.06m, HistoryParser.TpexSource), rows[0]);
        Assert.Equal(0.14m, rows[1].Change); // rises have no '+'
        Assert.Equal(26.37m, rows[^1].Close);
    }

    /// <req>REQ-DAT-1</req>
    [Fact]
    public void REQ_DAT_1_tpex_unknown_code_is_an_empty_month()
    {
        Assert.Empty(HistoryParser.ParseTpexTradingStock(Samples.Text("tpex_trading_stock_nodata.json"), "2330"));
    }

    /// <req>REQ-DAT-1</req>
    [Fact]
    public void REQ_DAT_1_yahoo_chart_is_rounded_and_dated_in_taipei()
    {
        var rows = HistoryParser.ParseYahooChart(Samples.Text("yahoo_chart_00679B_202611.json"), "00679B");

        Assert.Equal(21, rows.Count);
        var first = rows[0];
        Assert.Equal(new DateOnly(2026, 11, 2), first.Date);
        Assert.Equal(26.31m, first.Open);   // 26.309999465942383
        Assert.Equal(26.40m, first.Close);  // 26.399999618530273
        Assert.Equal(22_042_000, first.Volume);
        Assert.Null(first.Change);           // no previous close in the response
        Assert.Equal(0.14m, rows[1].Change); // 26.54 − 26.40
        Assert.Equal(HistoryParser.YahooSource, first.Source);
    }

    /// <req>REQ-DAT-1</req>
    [Fact]
    public void REQ_DAT_1_yahoo_and_twse_agree_on_prices()
    {
        var twse = HistoryParser.ParseTwseStockDay(Samples.Text("twse_stock_day_2330_202611.json"), "2330").ToDictionary(p => p.Date);
        var yahoo = HistoryParser.ParseYahooChart(Samples.Text("yahoo_chart_2330_202611.json"), "2330");

        Assert.Equal(twse.Count, yahoo.Count);
        Assert.All(yahoo, y => Assert.Equal(twse[y.Date].Close, y.Close));
    }

    /// <req>REQ-DAT-2</req>
    [Fact]
    public void REQ_DAT_2_yahoo_error_payload_is_an_error()
    {
        var e = Assert.Throws<MarketDataException>(() => HistoryParser.ParseYahooChart(Samples.Text("yahoo_chart_notfound.json"), "9999X"));

        Assert.Contains("Not Found", e.Message, StringComparison.Ordinal);
    }

    /// <req>REQ-DAT-1</req>
    [Theory]
    [InlineData("2330", Market.Twse, "2330.TW")]
    [InlineData("00679B", Market.Tpex, "00679B.TWO")]
    public void Yahoo_symbols(string code, Market market, string expected)
    {
        Assert.Equal(expected, YahooChartProvider.Symbol(code, market));
    }

    /// <req>REQ-DAT-1</req>
    [Fact]
    public void Month_urls()
    {
        Assert.Equal("rwd/zh/afterTrading/STOCK_DAY?date=20261101&stockNo=2330&response=json", TwseStockDayProvider.PathFor("2330", 2026, 11));
        Assert.Equal("www/zh-tw/afterTrading/tradingStock?code=00679B&date=2026/11/01&response=json", TpexTradingStockProvider.PathFor("00679B", 2026, 11));
        // 2026-11-01 00:00 and 2026-12-01 00:00 in Taipei.
        Assert.Equal("v8/finance/chart/2330.TW?period1=1793462400&period2=1796054400&interval=1d&includePrePost=false", YahooChartProvider.PathFor("2330", Market.Twse, 2026, 11));
    }
}

/// <summary>End to end: DI, HTTP pipeline, providers, fallback service and the in-memory database.</summary>
public sealed class PriceHistoryIntegrationTests : IAsyncLifetime
{
    private readonly HistoryNetwork _network = new();
    private TestDatabase _db = null!;
    private ServiceProvider _services = null!;

    public async Task InitializeAsync()
    {
        _db = await TestDatabase.InMemoryAsync();
        var services = new ServiceCollection()
            .AddLogging()
            .AddTwStockHttp(ProviderTests.NoWait, () => _network)
            .AddTwStockProviders();
        foreach (var type in new[] { typeof(IInstrumentRepository), typeof(IValuationRepository), typeof(IPriceRepository), typeof(ISettingsRepository), typeof(IFetchLogRepository) })
        {
            services.AddSingleton(type, _db.Services.GetRequiredService(type));
        }

        _services = services.BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _db.DisposeAsync();
    }

    private PriceHistoryService Service() => _services.GetRequiredService<PriceHistoryService>();

    /// <req>REQ-DAT-1</req>
    [Fact]
    public async Task REQ_DAT_1_listed_stock_comes_from_twse()
    {
        var result = await Service().GetAsync(new Instrument("2330", "台積電", Market.Twse, InstrumentType.Stock), new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.True(result.Complete);
        Assert.Equal(21, result.Prices.Count);
        Assert.Equal([HistoryParser.TwseSource], result.Sources);
        Assert.Equal(["www.twse.com.tw"], _network.Requests.Select(u => u.Host).Distinct());
    }

    /// <req>REQ-DAT-1</req>
    [Fact]
    public async Task REQ_DAT_1_otc_etf_comes_from_tpex()
    {
        var result = await Service().GetAsync(new Instrument("00679B", "元大美債20年", Market.Tpex, InstrumentType.Etf), new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.Equal([HistoryParser.TpexSource], result.Sources);
        Assert.Equal(22_143_000, result.Prices[0].Volume);
    }

    /// <req>REQ-DAT-2</req>
    [Fact]
    public async Task REQ_DAT_2_twse_outage_falls_back_to_yahoo()
    {
        _network.FailHost = "www.twse.com.tw";

        var result = await Service().GetAsync(new Instrument("2330", "台積電", Market.Twse, InstrumentType.Stock), new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.True(result.Complete);
        Assert.Equal([HistoryParser.YahooSource], result.Sources);
        Assert.Equal(21, result.Prices.Count);
        Assert.Contains(result.Attempts, a => a is { Provider: HistoryParser.TwseSource, Success: false });
    }

    /// <summary>Serves the T-13 samples; returns 503 for every request to <see cref="FailHost"/>.</summary>
    private sealed class HistoryNetwork : HttpMessageHandler
    {
        public ConcurrentQueue<Uri> Requests { get; } = new();

        public string? FailHost { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            Requests.Enqueue(uri);
            if (uri.Host == FailHost)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }

            var q = uri.PathAndQuery;
            var file = uri.Host switch
            {
                "www.twse.com.tw" when q.Contains("STOCK_DAY?date=20261101&stockNo=2330", StringComparison.Ordinal) => "twse_stock_day_2330_202611.json",
                "www.twse.com.tw" when q.Contains("STOCK_DAY", StringComparison.Ordinal) => "twse_stock_day_nodata.json",
                "www.twse.com.tw" when q.Contains("holidaySchedule", StringComparison.Ordinal) => "holiday_2026.json",
                "www.tpex.org.tw" when q.Contains("code=00679B&date=2026/11/01", StringComparison.Ordinal) => "tpex_trading_stock_00679B_202611.json",
                "www.tpex.org.tw" => "tpex_trading_stock_nodata.json",
                "query1.finance.yahoo.com" when q.Contains("/2330.TW?", StringComparison.Ordinal) => "yahoo_chart_2330_202611.json",
                "query1.finance.yahoo.com" when q.Contains("/00679B.TWO?", StringComparison.Ordinal) => "yahoo_chart_00679B_202611.json",
                _ => null,
            };

            return Task.FromResult(file is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent(Samples.Bytes("yahoo_chart_notfound.json")) }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Samples.Bytes(file)) });
        }

        protected override void Dispose(bool disposing)
        {
        }
    }
}
