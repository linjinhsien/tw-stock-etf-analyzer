using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Infrastructure.Http;
using TwStock.Infrastructure.Providers;

namespace TwStock.Infrastructure.Tests;

public class FeedParserTests
{
    private static readonly DateOnly Nov30 = new(2026, 11, 30);

    // ---------- Realtime (MIS) ----------

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_realtime_quotes_for_both_markets()
    {
        var quotes = FeedParser.ParseMis(Samples.Text("mis_getstockinfo.json")).ToDictionary(q => q.Code);

        Assert.Equal(["0050", "00679B", "2330"], quotes.Keys.Order(StringComparer.Ordinal)); // the unknown code is skipped
        var tsmc = quotes["2330"];
        Assert.Equal(Market.Twse, tsmc.Market);
        Assert.Equal(2280m, tsmc.Last);
        Assert.Equal(2280m, tsmc.PreviousClose);
        Assert.Equal(37_637_000, tsmc.Volume);       // lots → shares
        Assert.Equal(2280m, tsmc.BestBid);
        Assert.Equal(2285m, tsmc.BestAsk);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 13, 30, 0, TimeSpan.FromHours(8)), tsmc.Time);

        var etf = quotes["0050"];
        Assert.Equal(97.9m, etf.Price);
        Assert.Equal(1.0m, etf.Change);               // 97.90 − 96.90
        Assert.Equal(Market.Tpex, quotes["00679B"].Market);
        Assert.Equal(-0.14m, quotes["00679B"].Change);
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_no_trade_in_the_interval_falls_back_to_best_bid()
    {
        const string json = """{"rtcode":"0000","rtmessage":"OK","msgArray":[{"c":"0056","n":"元大高股息","ex":"tse","z":"-","y":"48.19","v":"100","b":"48.9000_48.8500_","a":"48.9500_","tlong":"1796088600000"}]}""";

        var q = Assert.Single(FeedParser.ParseMis(json));

        Assert.Null(q.Last);
        Assert.Equal(48.90m, q.Price);
        Assert.Equal(0.71m, q.Change);
        Assert.Equal(new MarketQuote("0056", "元大高股息", Market.Twse, 48.90m, 0.71m, new DateOnly(2026, 12, 1), "TWSE MIS"), q.ToMarketQuote("TWSE MIS"));
    }

    /// <req>REQ-DAT-2</req>
    [Fact]
    public void REQ_DAT_2_realtime_error_code_is_reported()
    {
        Assert.Throws<MarketDataException>(() => FeedParser.ParseMis("""{"rtcode":"5001","rtmessage":"Too many requests"}"""));
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public void REQ_DAT_9_realtime_request_path_uses_market_prefixes()
    {
        Assert.Equal(
            "stock/api/getStockInfo.jsp?ex_ch=tse_2330.tw%7Cotc_00679B.tw&json=1&delay=0",
            MisRealtimeProvider.PathFor([("2330", Market.Twse), ("00679b", Market.Tpex)]));
    }

    // ---------- Institutional flows ----------

    /// <req>REQ-CHP-1</req>
    [Fact]
    public void REQ_CHP_1_twse_t86_groups_add_up_to_the_published_total()
    {
        var rows = FeedParser.ParseT86(Samples.Text("t86_20261130.json"), Nov30).ToDictionary(r => r.Code);

        Assert.Equal(3, rows.Count);
        Assert.Equal(new InstitutionalFlow("0050", Nov30, 42_643_203, 5_617_000, 12_274_354), rows["0050"]);
        Assert.Equal(60_534_557, rows["0050"].TotalNet); // 三大法人買賣超股數 in the source
        Assert.Equal(5_101_731, rows["2330"].TotalNet);
        Assert.Equal(-13_442_591, rows["00878"].TotalNet);
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public void REQ_CHP_1_tpex_groups_add_up_to_the_published_total()
    {
        var rows = FeedParser.ParseTpexInstitutional(Samples.Text("tpex_insti_20261130.json"), Nov30).ToDictionary(r => r.Code);

        Assert.Equal(new InstitutionalFlow("00679B", Nov30, 619_050, -195_000, 3_117_328), rows["00679B"]);
        Assert.Equal(3_541_378, rows["00679B"].TotalNet);
        Assert.Equal(-893_033, rows["6488"].TotalNet);
    }

    /// <req>REQ-DAT-10</req>
    [Fact]
    public void REQ_DAT_10_institutional_data_on_a_holiday_is_empty()
    {
        Assert.Empty(FeedParser.ParseT86(Samples.Text("t86_holiday.json"), new DateOnly(2026, 10, 9)));
        Assert.Empty(FeedParser.ParseTpexInstitutional(Samples.Text("tpex_insti_holiday.json"), new DateOnly(2026, 10, 9)));
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public void REQ_CHP_1_institutional_paths()
    {
        Assert.Equal("rwd/zh/fund/T86?date=20261130&selectType=ALLBUT0999&response=json", TwseT86Provider.PathFor(Nov30));
        Assert.Equal("www/zh-tw/insti/dailyTrade?type=Daily&sect=EW&date=2026/11/30&response=json", TpexInstitutionalProvider.PathFor(Nov30));
    }

    // ---------- ETF NAV ----------

    /// <req>REQ-INS-6</req>
    [Fact]
    public void REQ_INS_6_etf_nav_and_premium()
    {
        var navs = FeedParser.ParseEtfNav(Samples.Text("all_etf.txt")).ToDictionary(n => n.Code);

        Assert.Equal(new EtfNav("0056", new DateTime(2026, 12, 1, 13, 31, 0), 48.96m, 48.74m, 0.45m, 48.47m), navs["0056"]);
        Assert.Equal(-0.37m, navs["00955"].PremiumPercent); // discount
        Assert.Equal(16.29m, navs["00955"].EstimatedNav);
        Assert.Equal(-0.34m, navs["00679B"].PremiumPercent);
        Assert.DoesNotContain("00423A", navs.Keys);         // "未結出", no date
        Assert.Equal(5, navs.Count);
    }

    /// <req>REQ-INS-6</req>
    [Fact]
    public void REQ_INS_6_numbers_and_strings_are_both_accepted()
    {
        const string json = """{"a1":[{"msgArray":[{"a":"00693U","c":44666000.00,"e":22.93,"f":22.76,"g":0.74,"h":22.87,"i":"20261201","j":"17:01:15","k":3}]},{"msgArray":[{"a":"0056","e":"48.96","f":"48.74","g":"0.45","h":"48.4700","i":"20261201","j":"13:31:00"}]}]}""";

        var navs = FeedParser.ParseEtfNav(json).ToDictionary(n => n.Code);

        Assert.Equal(new EtfNav("00693U", new DateTime(2026, 12, 1, 17, 1, 15), 22.93m, 22.76m, 0.74m, 22.87m), navs["00693U"]);
        Assert.Equal(48.96m, navs["0056"].MarketPrice);
    }

    /// <req>REQ-INS-6</req>
    [Fact]
    public void REQ_INS_6_missing_premium_is_computed_from_price_and_nav()
    {
        const string json = """{"a1":[{"msgArray":[{"a":"0050","e":"100.5","f":"100","g":"","h":"未結出","i":"20261201","j":"13:31:00"}]}]}""";

        var nav = Assert.Single(FeedParser.ParseEtfNav(json));

        Assert.Equal(0.50m, nav.PremiumPercent);
        Assert.Null(nav.PreviousNav);
    }
}

public sealed class FeedProviderTests : IDisposable
{
    private readonly FeedNetwork _network = new();
    private readonly ServiceProvider _services;

    public FeedProviderTests()
    {
        _services = new ServiceCollection().AddLogging().AddTwStockHttp(ProviderTests.NoWait, () => _network).AddTwStockProviders().BuildServiceProvider();
    }

    /// <req>REQ-DAT-9</req>
    [Fact]
    public async Task REQ_DAT_9_realtime_requests_are_batched()
    {
        var codes = Enumerable.Range(1000, 120).Select(i => (i.ToString(System.Globalization.CultureInfo.InvariantCulture), Market.Twse)).ToList();

        await _services.GetRequiredService<IRealtimeQuoteProvider>().GetAsync(codes);

        Assert.Equal(3, _network.Requests.Count); // 50 + 50 + 20
        Assert.All(_network.Requests, u => Assert.Equal("mis.twse.com.tw", u.Host));
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public async Task REQ_CHP_1_one_provider_per_market()
    {
        var providers = _services.GetServices<IInstitutionalProvider>().ToDictionary(p => p.Market);

        Assert.Equal(3, (await providers[Market.Twse].GetDayAsync(new DateOnly(2026, 11, 30))).Count);
        Assert.Equal(2, (await providers[Market.Tpex].GetDayAsync(new DateOnly(2026, 11, 30))).Count);
        Assert.Equal(["www.twse.com.tw", "www.tpex.org.tw"], _network.Requests.Select(u => u.Host));
    }

    /// <req>REQ-INS-6</req>
    [Fact]
    public async Task REQ_INS_6_etf_nav_provider()
    {
        var navs = await _services.GetRequiredService<IEtfNavProvider>().GetLatestAsync();

        Assert.Contains(navs, n => n.Code == "00955");
        Assert.Equal("https://mis.twse.com.tw/stock/data/all_etf.txt", Assert.Single(_network.Requests).ToString());
    }

    public void Dispose() => _services.Dispose();

    private sealed class FeedNetwork : HttpMessageHandler
    {
        public ConcurrentQueue<Uri> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            Requests.Enqueue(uri);
            var file = uri.Host + uri.AbsolutePath switch
            {
                _ when uri.AbsolutePath.EndsWith("getStockInfo.jsp", StringComparison.Ordinal) => "mis_getstockinfo.json",
                _ when uri.AbsolutePath.EndsWith("all_etf.txt", StringComparison.Ordinal) => "all_etf.txt",
                _ when uri.AbsolutePath.EndsWith("/T86", StringComparison.Ordinal) => "t86_20261130.json",
                _ when uri.AbsolutePath.EndsWith("/dailyTrade", StringComparison.Ordinal) => "tpex_insti_20261130.json",
                _ => "",
            };
            var name = file[uri.Host.Length..];
            return Task.FromResult(name.Length == 0
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Samples.Bytes(name)) });
        }

        protected override void Dispose(bool disposing)
        {
        }
    }
}
