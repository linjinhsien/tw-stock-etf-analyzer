namespace TwStock.Infrastructure.Http;

/// <summary>Named HTTP clients, one per market-data provider (design §5).</summary>
public static class HttpClientNames
{
    public const string TwseOpenApi = "twse-openapi";
    public const string Twse = "twse";
    public const string Tpex = "tpex";
    public const string Isin = "isin";
    public const string Mis = "mis";
    public const string Yahoo = "yahoo";

    public static IReadOnlyDictionary<string, Uri> BaseAddresses { get; } = new Dictionary<string, Uri>(StringComparer.Ordinal)
    {
        [TwseOpenApi] = new("https://openapi.twse.com.tw/"),
        [Twse] = new("https://www.twse.com.tw/"),
        [Tpex] = new("https://www.tpex.org.tw/"),
        [Isin] = new("https://isin.twse.com.tw/"),
        [Mis] = new("https://mis.twse.com.tw/"),
        [Yahoo] = new("https://query1.finance.yahoo.com/"),
    };
}

/// <summary>Throttling, retry and timeout settings for all provider clients (REQ-PLT-3, REQ-DAT-7).</summary>
public sealed record HttpPipelineOptions
{
    /// <summary>
    /// Minimum time between request starts, by host suffix. The longest matching suffix wins.
    /// TWSE blocks clients that request too fast, so it gets the longest interval.
    /// </summary>
    public IReadOnlyDictionary<string, TimeSpan> MinIntervalByHost { get; init; } = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase)
    {
        ["twse.com.tw"] = TimeSpan.FromSeconds(2),
        ["tpex.org.tw"] = TimeSpan.FromSeconds(1),
    };

    public TimeSpan DefaultMinInterval { get; init; } = TimeSpan.FromMilliseconds(500);

    public int MaxRetryAttempts { get; init; } = 3;

    /// <summary>First retry delay; later retries back off exponentially.</summary>
    public TimeSpan RetryBaseDelay { get; init; } = TimeSpan.FromSeconds(1);

    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(15);

    public TimeSpan TotalTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Hosts the app may contact (REQ-SEC-2). Requests to any other host are refused before they leave the process.</summary>
    public IReadOnlySet<string> AllowedHosts { get; init; } =
        HttpClientNames.BaseAddresses.Values.Select(u => u.Host).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static HttpPipelineOptions Default { get; } = new();

    public TimeSpan MinIntervalFor(string host)
    {
        var match = MinIntervalByHost
            .Where(kv => host.Equals(kv.Key, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + kv.Key, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(kv => kv.Key.Length)
            .Select(kv => (TimeSpan?)kv.Value)
            .FirstOrDefault();
        return match ?? DefaultMinInterval;
    }
}
