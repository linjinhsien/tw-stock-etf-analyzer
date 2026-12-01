using System.Globalization;
using Microsoft.Extensions.Logging;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Infrastructure.Http;

namespace TwStock.Infrastructure.Providers;

/// <summary>Shared HTTP handling: every failure becomes a <see cref="MarketDataException"/> and is logged (REQ-NFR-2).</summary>
internal static class ProviderHttp
{
    public static async Task<byte[]> GetBytesAsync(IHttpClientFactory factory, string client, string path, string source, ILogger logger, CancellationToken ct)
    {
        try
        {
            using var response = await factory.CreateClient(client).GetAsync(path, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new MarketDataException(source, $"HTTP {(int)response.StatusCode} for {path}.");
            }

            return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or TimeoutException or Polly.Timeout.TimeoutRejectedException or Polly.CircuitBreaker.BrokenCircuitException
            || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(e, "{Source} request failed: {Path}", source, path);
            throw new MarketDataException(source, e.Message, e);
        }
        catch (MarketDataException e)
        {
            logger.LogWarning(e, "{Source} request failed: {Path}", source, path);
            throw;
        }
    }

    /// <summary>JSON from TWSE and TPEx is UTF-8 (REQ-L10N-6).</summary>
    public static async Task<string> GetUtf8Async(IHttpClientFactory factory, string client, string path, string source, ILogger logger, CancellationToken ct) =>
        System.Text.Encoding.UTF8.GetString(await GetBytesAsync(factory, client, path, source, logger, ct).ConfigureAwait(false));

    public static T Parse<T>(Func<T> parse, string source, ILogger logger)
    {
        try
        {
            return parse();
        }
        catch (MarketDataException e)
        {
            logger.LogWarning(e, "{Source} returned data that could not be read.", source);
            throw;
        }
    }
}

/// <summary>Stocks and ETFs from the ISIN lists; strMode=2 is TWSE (上市), strMode=4 is TPEx (上櫃).</summary>
public sealed class IsinListProvider(IHttpClientFactory http, ILogger<IsinListProvider> logger) : IInstrumentListProvider
{
    public const string Source = "TWSE ISIN";

    public static string PathFor(Market market) => "isin/C_public.jsp?strMode=" + (market == Market.Twse ? "2" : "4");

    public async Task<IReadOnlyList<Instrument>> GetAsync(Market market, CancellationToken ct = default)
    {
        var bytes = await ProviderHttp.GetBytesAsync(http, HttpClientNames.Isin, PathFor(market), Source, logger, ct).ConfigureAwait(false);
        var list = IsinParser.Parse(bytes, market);
        if (list.Count == 0)
        {
            var e = new MarketDataException(Source, $"No instruments found for {market}; the page format may have changed.");
            logger.LogWarning(e, "{Source} returned no rows.", Source);
            throw e;
        }

        return list;
    }
}

public sealed class TwseBwibbuProvider(IHttpClientFactory http, ILogger<TwseBwibbuProvider> logger) : IValuationProvider
{
    public const string Path = "v1/exchangeReport/BWIBBU_ALL";

    public async Task<IReadOnlyList<StockValuation>> GetLatestAsync(CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.TwseOpenApi, Path, OpenApiParser.BwibbuSource, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => OpenApiParser.ParseBwibbu(json), OpenApiParser.BwibbuSource, logger);
    }
}

public sealed class TwseStockDayAllProvider(IHttpClientFactory http, ILogger<TwseStockDayAllProvider> logger) : IDailyQuoteSnapshotProvider
{
    public const string Path = "v1/exchangeReport/STOCK_DAY_ALL";

    public Market Market => Market.Twse;

    public async Task<QuoteSnapshot> GetLatestAsync(CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.TwseOpenApi, Path, OpenApiParser.StockDayAllSource, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => OpenApiParser.ParseStockDayAll(json), OpenApiParser.StockDayAllSource, logger);
    }
}

public sealed class TpexMainboardQuotesProvider(IHttpClientFactory http, ILogger<TpexMainboardQuotesProvider> logger) : IDailyQuoteSnapshotProvider
{
    public const string Path = "openapi/v1/tpex_mainboard_quotes";

    public Market Market => Market.Tpex;

    public async Task<QuoteSnapshot> GetLatestAsync(CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Tpex, Path, OpenApiParser.TpexQuotesSource, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => OpenApiParser.ParseTpexQuotes(json), OpenApiParser.TpexQuotesSource, logger);
    }
}

/// <summary>Holiday schedule per year from the TWSE site. (The OpenAPI endpoint only lists the coming year.)</summary>
public sealed class TwseHolidayProvider(IHttpClientFactory http, ILogger<TwseHolidayProvider> logger) : IHolidayProvider
{
    public static string PathFor(int year) =>
        string.Create(CultureInfo.InvariantCulture, $"rwd/zh/holidaySchedule/holidaySchedule?date={year:0000}0101&response=json");

    public async Task<IReadOnlyList<MarketHoliday>> GetAsync(int year, CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Twse, PathFor(year), HolidayParser.Source, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => HolidayParser.Parse(json), HolidayParser.Source, logger)
            .Where(h => h.Date.Year == year)
            .ToList();
    }
}
