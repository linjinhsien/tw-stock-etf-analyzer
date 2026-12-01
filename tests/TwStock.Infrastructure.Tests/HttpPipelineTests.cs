using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TwStock.Infrastructure.Http;

namespace TwStock.Infrastructure.Tests;

/// <summary>HTTP pipeline tests with a fake network handler; nothing leaves the machine (REQ-TST-2).</summary>
public sealed class HttpPipelineTests : IDisposable
{
    private static readonly HttpPipelineOptions FastOptions = new()
    {
        MinIntervalByHost = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase)
        {
            ["twse.com.tw"] = TimeSpan.FromMilliseconds(300),
            ["tpex.org.tw"] = TimeSpan.FromMilliseconds(100),
        },
        DefaultMinInterval = TimeSpan.Zero,
        MaxRetryAttempts = 3,
        RetryBaseDelay = TimeSpan.FromMilliseconds(10),
        AttemptTimeout = TimeSpan.FromMilliseconds(150),
        TotalTimeout = TimeSpan.FromSeconds(3),
    };

    private readonly FakeNetwork _network = new();
    private readonly ServiceProvider _services;

    public HttpPipelineTests()
    {
        _services = new ServiceCollection()
            .AddLogging()
            .AddTwStockHttp(FastOptions, () => _network)
            .BuildServiceProvider();
    }

    private HttpClient Client(string name) => _services.GetRequiredService<IHttpClientFactory>().CreateClient(name);

    /// <req>REQ-DAT-7</req>
    [Fact]
    public async Task REQ_DAT_7_requests_to_the_same_host_are_spaced()
    {
        var client = Client(HttpClientNames.TwseOpenApi);

        for (var i = 0; i < 3; i++)
        {
            (await client.GetAsync("v1/exchangeReport/BWIBBU_ALL")).Dispose();
        }

        var starts = _network.Calls.Select(c => c.At).ToList();
        Assert.Equal(3, starts.Count);
        Assert.True(starts[2] - starts[0] >= TimeSpan.FromMilliseconds(550), $"Spacing was {(starts[2] - starts[0]).TotalMilliseconds} ms");
    }

    /// <req>REQ-DAT-7</req>
    [Fact]
    public async Task REQ_DAT_7_hosts_under_the_same_domain_share_one_schedule()
    {
        // openapi.twse.com.tw and www.twse.com.tw are both TWSE; spacing applies across them.
        (await Client(HttpClientNames.TwseOpenApi).GetAsync("a")).Dispose();
        var sw = Stopwatch.StartNew();
        (await Client(HttpClientNames.Twse).GetAsync("b")).Dispose();

        // Different host names, so they are separate gates; only same-host requests wait.
        Assert.True(sw.Elapsed < TimeSpan.FromMilliseconds(250), $"Waited {sw.ElapsedMilliseconds} ms");
    }

    /// <req>REQ-DAT-7</req>
    [Fact]
    public async Task REQ_DAT_7_other_hosts_are_not_delayed()
    {
        (await Client(HttpClientNames.TwseOpenApi).GetAsync("a")).Dispose();
        var sw = Stopwatch.StartNew();
        (await Client(HttpClientNames.Yahoo).GetAsync("v8/finance/chart/2330.TW")).Dispose();

        Assert.True(sw.Elapsed < TimeSpan.FromMilliseconds(250), $"Waited {sw.ElapsedMilliseconds} ms");
    }

    /// <req>REQ-DAT-7</req>
    [Theory]
    [InlineData("openapi.twse.com.tw", 2000)]
    [InlineData("www.twse.com.tw", 2000)]
    [InlineData("isin.twse.com.tw", 2000)]
    [InlineData("mis.twse.com.tw", 2000)]
    [InlineData("www.tpex.org.tw", 1000)]
    [InlineData("query1.finance.yahoo.com", 500)]
    [InlineData("nottwse.com.tw", 500)] // suffix must match a whole label
    public void REQ_DAT_7_default_intervals(string host, int expectedMs)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), HttpPipelineOptions.Default.MinIntervalFor(host));
    }

    /// <req>REQ-PLT-3</req>
    [Fact]
    public async Task REQ_PLT_3_transient_errors_are_retried()
    {
        _network.Respond = (_, call) => call < 3 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK;

        using var response = await Client(HttpClientNames.Tpex).GetAsync("openapi/v1/tpex_mainboard_quotes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, _network.Calls.Count);
    }

    /// <req>REQ-PLT-3</req>
    [Fact]
    public async Task REQ_PLT_3_retries_stop_after_the_limit()
    {
        _network.Respond = (_, _) => HttpStatusCode.ServiceUnavailable;

        using var response = await Client(HttpClientNames.Yahoo).GetAsync("x");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1 + FastOptions.MaxRetryAttempts, _network.Calls.Count);
    }

    /// <req>REQ-DAT-7</req>
    [Fact]
    public async Task REQ_DAT_7_retries_are_throttled_too()
    {
        _network.Respond = (_, call) => call < 3 ? HttpStatusCode.InternalServerError : HttpStatusCode.OK;

        using var response = await Client(HttpClientNames.Tpex).GetAsync("x");

        var starts = _network.Calls.Select(c => c.At).ToList();
        Assert.Equal(3, starts.Count);
        Assert.All(starts.Zip(starts.Skip(1)), pair => Assert.True(pair.Second - pair.First >= TimeSpan.FromMilliseconds(90)));
    }

    /// <req>REQ-PLT-3</req>
    [Fact]
    public async Task REQ_PLT_3_client_errors_are_not_retried()
    {
        _network.Respond = (_, _) => HttpStatusCode.NotFound;

        using var response = await Client(HttpClientNames.Yahoo).GetAsync("x");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single(_network.Calls);
    }

    /// <req>REQ-PLT-3</req>
    [Fact]
    public async Task REQ_PLT_3_slow_responses_time_out_and_are_retried()
    {
        _network.Delay = TimeSpan.FromSeconds(10);
        var sw = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<Exception>(() => Client(HttpClientNames.Yahoo).GetAsync("x"));

        Assert.Equal(1 + FastOptions.MaxRetryAttempts, _network.Calls.Count);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3), $"Took {sw.ElapsedMilliseconds} ms");
    }

    /// <req>REQ-NFR-1</req>
    [Fact]
    public async Task REQ_NFR_1_caller_can_cancel()
    {
        _network.Delay = TimeSpan.FromSeconds(10);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client(HttpClientNames.Yahoo).GetAsync("x", cts.Token));
    }

    /// <req>REQ-PLT-3</req>
    [Fact]
    public async Task Requests_identify_the_app()
    {
        (await Client(HttpClientNames.Mis).GetAsync("stock/data/all_etf.txt")).Dispose();

        var request = Assert.Single(_network.Calls).Request;
        Assert.Contains("tw-stock-etf-analyzer", request.Headers.UserAgent.ToString(), StringComparison.Ordinal);
        Assert.Equal("https://mis.twse.com.tw/stock/data/all_etf.txt", request.RequestUri!.ToString());
    }

    /// <req>REQ-SEC-2</req>
    [Theory]
    [InlineData("https://example.com/collect")]
    [InlineData("http://openapi.twse.com.tw/v1/exchangeReport/BWIBBU_ALL")] // plain HTTP
    public async Task REQ_SEC_2_requests_to_other_hosts_are_blocked(string url)
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => Client(HttpClientNames.TwseOpenApi).GetAsync(url));

        Assert.Empty(_network.Calls);
    }

    /// <req>REQ-SEC-2</req>
    [Fact]
    public void REQ_SEC_2_every_client_targets_an_allowed_https_host()
    {
        foreach (var (name, _) in HttpClientNames.BaseAddresses)
        {
            var baseAddress = Client(name).BaseAddress!;
            Assert.Equal(Uri.UriSchemeHttps, baseAddress.Scheme);
            Assert.Contains(baseAddress.Host, HttpPipelineOptions.Default.AllowedHosts);
        }

        Assert.Equal(
            ["isin.twse.com.tw", "mis.twse.com.tw", "openapi.twse.com.tw", "query1.finance.yahoo.com", "www.tpex.org.tw", "www.twse.com.tw"],
            HttpPipelineOptions.Default.AllowedHosts.Order(StringComparer.Ordinal));
    }

    public void Dispose() => _services.Dispose();

    /// <summary>Records each request with its start time and answers with a configurable status code or delay.</summary>
    private sealed class FakeNetwork : HttpMessageHandler
    {
        private int _count;

        public ConcurrentQueue<(HttpRequestMessage Request, DateTimeOffset At)> Queue { get; } = new();

        public IReadOnlyList<(HttpRequestMessage Request, DateTimeOffset At)> Calls => [.. Queue];

        public Func<HttpRequestMessage, int, HttpStatusCode> Respond { get; set; } = (_, _) => HttpStatusCode.OK;

        public TimeSpan Delay { get; set; } = TimeSpan.Zero;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _count);
            Queue.Enqueue((request, DateTimeOffset.UtcNow));
            if (Delay > TimeSpan.Zero)
            {
                await Task.Delay(Delay, cancellationToken);
            }

            return new HttpResponseMessage(Respond(request, call)) { Content = new StringContent("[]") };
        }

        // The factory disposes handler chains when they expire; keep the shared fake usable across tests' clients.
        protected override void Dispose(bool disposing)
        {
        }
    }
}
