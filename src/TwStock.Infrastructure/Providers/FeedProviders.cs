using System.Globalization;
using Microsoft.Extensions.Logging;
using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Infrastructure.Http;

namespace TwStock.Infrastructure.Providers;

/// <summary>TWSE MIS realtime quotes for both markets, in batches (REQ-DAT-9).</summary>
public sealed class MisRealtimeProvider(IHttpClientFactory http, ILogger<MisRealtimeProvider> logger) : IRealtimeQuoteProvider
{
    public const int BatchSize = 50;

    public static string PathFor(IEnumerable<(string Code, Market Market)> batch) =>
        "stock/api/getStockInfo.jsp?ex_ch="
        + string.Join("%7C", batch.Select(i => (i.Market == Market.Tpex ? "otc_" : "tse_") + Uri.EscapeDataString(InstrumentClassifier.Normalize(i.Code)) + ".tw"))
        + "&json=1&delay=0";

    public async Task<IReadOnlyList<RealtimeQuote>> GetAsync(IReadOnlyCollection<(string Code, Market Market)> instruments, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(instruments);
        var result = new List<RealtimeQuote>(instruments.Count);
        foreach (var batch in instruments.Distinct().Chunk(BatchSize))
        {
            var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Mis, PathFor(batch), FeedParser.MisSource, logger, ct).ConfigureAwait(false);
            result.AddRange(ProviderHttp.Parse(() => FeedParser.ParseMis(json), FeedParser.MisSource, logger));
        }

        return result;
    }
}

public sealed class TwseT86Provider(IHttpClientFactory http, ILogger<TwseT86Provider> logger) : IInstitutionalProvider
{
    public string Name => FeedParser.T86Source;

    public Market Market => Market.Twse;

    public static string PathFor(DateOnly date) =>
        string.Create(CultureInfo.InvariantCulture, $"rwd/zh/fund/T86?date={date:yyyyMMdd}&selectType=ALLBUT0999&response=json");

    public async Task<IReadOnlyList<InstitutionalFlow>> GetDayAsync(DateOnly date, CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Twse, PathFor(date), Name, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => FeedParser.ParseT86(json, date), Name, logger);
    }
}

public sealed class TpexInstitutionalProvider(IHttpClientFactory http, ILogger<TpexInstitutionalProvider> logger) : IInstitutionalProvider
{
    public string Name => FeedParser.TpexInstitutionalSource;

    public Market Market => Market.Tpex;

    public static string PathFor(DateOnly date) =>
        string.Create(CultureInfo.InvariantCulture, $"www/zh-tw/insti/dailyTrade?type=Daily&sect=EW&date={date:yyyy'/'MM'/'dd}&response=json");

    public async Task<IReadOnlyList<InstitutionalFlow>> GetDayAsync(DateOnly date, CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Tpex, PathFor(date), Name, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => FeedParser.ParseTpexInstitutional(json, date), Name, logger);
    }
}

/// <summary>Estimated NAV of all ETFs from TWSE MIS (REQ-INS-6). The field layout is undocumented; see design risk R-5.</summary>
public sealed class MisEtfNavProvider(IHttpClientFactory http, ILogger<MisEtfNavProvider> logger) : IEtfNavProvider
{
    public const string Path = "stock/data/all_etf.txt";

    public async Task<IReadOnlyList<EtfNav>> GetLatestAsync(CancellationToken ct = default)
    {
        var json = await ProviderHttp.GetUtf8Async(http, HttpClientNames.Mis, Path, FeedParser.EtfNavSource, logger, ct).ConfigureAwait(false);
        return ProviderHttp.Parse(() => FeedParser.ParseEtfNav(json), FeedParser.EtfNavSource, logger);
    }
}
