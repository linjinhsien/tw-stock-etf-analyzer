using System.Globalization;
using System.Net;
using Microsoft.Extensions.Logging;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Time;
using TwStock.Infrastructure.Http;

namespace TwStock.Infrastructure.Providers;

/// <summary>TWSE monthly prices, primary source for listed (上市) instruments.</summary>
public sealed class TwseStockDayProvider(IHttpClientFactory http, ILogger<TwseStockDayProvider> logger) : IPriceHistoryProvider
{
    public string Name => HistoryParser.TwseSource;

    public int Priority => 0;

    public bool Supports(Market market) => market == Market.Twse;

    public static string PathFor(string code, int year, int month) => string.Create(
        CultureInfo.InvariantCulture,
        $"rwd/zh/afterTrading/STOCK_DAY?date={year:0000}{month:00}01&stockNo={WebUtility.UrlEncode(code)}&response=json");

    public async Task<IReadOnlyList<DailyPrice>> GetMonthAsync(string code, Market market, int year, int month, CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Twse, PathFor(code, year, month), Name, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => HistoryParser.ParseTwseStockDay(json, code), Name, logger);
    }
}

/// <summary>TPEx monthly prices, primary source for OTC (上櫃) instruments.</summary>
public sealed class TpexTradingStockProvider(IHttpClientFactory http, ILogger<TpexTradingStockProvider> logger) : IPriceHistoryProvider
{
    public string Name => HistoryParser.TpexSource;

    public int Priority => 0;

    public bool Supports(Market market) => market == Market.Tpex;

    public static string PathFor(string code, int year, int month) => string.Create(
        CultureInfo.InvariantCulture,
        $"www/zh-tw/afterTrading/tradingStock?code={WebUtility.UrlEncode(code)}&date={year:0000}/{month:00}/01&response=json");

    public async Task<IReadOnlyList<DailyPrice>> GetMonthAsync(string code, Market market, int year, int month, CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Tpex, PathFor(code, year, month), Name, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => HistoryParser.ParseTpexTradingStock(json, code), Name, logger);
    }
}

/// <summary>
/// Yahoo Finance chart API, fallback for both markets (REQ-DAT-1). Unofficial and may change (design risk R-2).
/// Symbols: <c>{code}.TW</c> for TWSE, <c>{code}.TWO</c> for TPEx. Yahoo volume excludes odd-lot and after-hours trades.
/// </summary>
public sealed class YahooChartProvider(IHttpClientFactory http, ILogger<YahooChartProvider> logger) : IPriceHistoryRangeProvider
{
    public string Name => HistoryParser.YahooSource;

    public int Priority => 10;

    public bool Supports(Market market) => true;

    public static string Symbol(string code, Market market) => code + (market == Market.Twse ? ".TW" : ".TWO");

    public static string PathFor(string code, Market market, int year, int month)
    {
        var start = new DateTimeOffset(year, month, 1, 0, 0, 0, TradingClock.TaipeiTimeZone.BaseUtcOffset);
        var end = start.AddMonths(1);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"v8/finance/chart/{WebUtility.UrlEncode(Symbol(code, market))}?period1={start.ToUnixTimeSeconds()}&period2={end.ToUnixTimeSeconds()}&interval=1d&includePrePost=false");
    }

    public static string RangePathFor(string code, Market market, DateOnly from, DateOnly to)
    {
        var offset = TradingClock.TaipeiTimeZone.BaseUtcOffset;
        var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), offset);
        var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), offset);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"v8/finance/chart/{WebUtility.UrlEncode(Symbol(code, market))}?period1={start.ToUnixTimeSeconds()}&period2={end.ToUnixTimeSeconds()}&interval=1d&includePrePost=false");
    }

    public async Task<IReadOnlyList<DailyPrice>> GetRangeAsync(string code, Market market, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Yahoo, RangePathFor(code, market, from, to), Name, logger, ct).ConfigureAwait(false);
        var rows = ProviderHttp.Parse(() => HistoryParser.ParseYahooChart(json, code), Name, logger);
        return rows.Where(r => r.Date >= from && r.Date <= to).ToList();
    }

    public async Task<IReadOnlyList<DailyPrice>> GetMonthAsync(string code, Market market, int year, int month, CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Yahoo, PathFor(code, market, year, month), Name, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => HistoryParser.ParseYahooChart(json, code), Name, logger);
    }
}
