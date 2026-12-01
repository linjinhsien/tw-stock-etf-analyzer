using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Infrastructure.Http;
using TwStock.Infrastructure.Providers;

namespace TwStock.Infrastructure.Tests;

/// <summary>Serves recorded samples by URL, so providers run end to end without the network (REQ-TST-2).</summary>
internal sealed class SampleNetwork : HttpMessageHandler
{
    public ConcurrentQueue<Uri> Requests { get; } = new();

    public ConcurrentDictionary<string, HttpStatusCode> Failures { get; } = new(StringComparer.Ordinal);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        Requests.Enqueue(uri);
        var key = uri.Host + uri.PathAndQuery;
        if (Failures.TryGetValue(key, out var status))
        {
            return Task.FromResult(new HttpResponseMessage(status));
        }

        var file = key switch
        {
            "isin.twse.com.tw/isin/C_public.jsp?strMode=2" => "isin_twse.html",
            "isin.twse.com.tw/isin/C_public.jsp?strMode=4" => "isin_tpex.html",
            "openapi.twse.com.tw/v1/exchangeReport/BWIBBU_ALL" => "bwibbu_all.json",
            "openapi.twse.com.tw/v1/exchangeReport/STOCK_DAY_ALL" => "stock_day_all.json",
            "www.tpex.org.tw/openapi/v1/tpex_mainboard_quotes" => "tpex_mainboard_quotes.json",
            _ when key.StartsWith("www.twse.com.tw/rwd/zh/holidaySchedule/holidaySchedule?date=", StringComparison.Ordinal) => "holiday_2026.json",
            _ => null,
        };

        return Task.FromResult(file is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Samples.Bytes(file)) });
    }

    protected override void Dispose(bool disposing)
    {
    }
}

public sealed class ProviderTests : IAsyncLifetime
{
    internal static readonly HttpPipelineOptions NoWait = new()
    {
        MinIntervalByHost = new Dictionary<string, TimeSpan>(),
        DefaultMinInterval = TimeSpan.Zero,
        RetryBaseDelay = TimeSpan.FromMilliseconds(1),
        MaxRetryAttempts = 1,
    };

    private readonly SampleNetwork _network = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(8)));
    private TestDatabase _db = null!;
    private ServiceProvider _services = null!;

    public async Task InitializeAsync()
    {
        _db = await TestDatabase.InMemoryAsync();
        var services = new ServiceCollection()
            .AddLogging()
            .AddTwStockHttp(NoWait, () => _network)
            .AddTwStockProviders();

        // Reuse the in-memory repositories from the test database.
        foreach (var type in new[] { typeof(IInstrumentRepository), typeof(IValuationRepository), typeof(IPriceRepository), typeof(ISettingsRepository), typeof(IFetchLogRepository) })
        {
            services.AddSingleton(type, _db.Services.GetRequiredService(type));
        }

        // The fake clock goes only to the updater. Registering it as the app-wide TimeProvider would also drive
        // Polly's retry delays, which then never elapse and the test hangs.
        _services = services.BuildServiceProvider();
    }

    private ReferenceDataUpdater Updater() => ActivatorUtilities.CreateInstance<ReferenceDataUpdater>(_services, (TimeProvider)_time);

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _db.DisposeAsync();
    }

    /// <req>REQ-INS-2</req>
    [Fact]
    public async Task REQ_INS_2_isin_provider_requests_the_right_list_per_market()
    {
        var provider = _services.GetRequiredService<IInstrumentListProvider>();

        var twse = await provider.GetAsync(Market.Twse);
        var tpex = await provider.GetAsync(Market.Tpex);

        Assert.Contains(twse, i => i.Code == "0050");
        Assert.Contains(tpex, i => i.Code == "00679B");
        Assert.Equal(
            ["https://isin.twse.com.tw/isin/C_public.jsp?strMode=2", "https://isin.twse.com.tw/isin/C_public.jsp?strMode=4"],
            _network.Requests.Select(u => u.ToString()));
    }

    /// <req>REQ-DAT-5</req>
    [Fact]
    public async Task REQ_DAT_5_bwibbu_provider()
    {
        var rows = await _services.GetRequiredService<IValuationProvider>().GetLatestAsync();

        Assert.Equal(5, rows.Count);
        Assert.Equal("https://openapi.twse.com.tw/v1/exchangeReport/BWIBBU_ALL", Assert.Single(_network.Requests).ToString());
    }

    /// <req>REQ-PF-5</req>
    [Fact]
    public async Task REQ_PF_5_one_snapshot_provider_per_market()
    {
        var providers = _services.GetServices<IDailyQuoteSnapshotProvider>().ToList();

        Assert.Equal([Market.Twse, Market.Tpex], providers.Select(p => p.Market));
        Assert.Contains((await providers[0].GetLatestAsync()).Quotes, q => q.Code == "2330");
        Assert.Contains((await providers[1].GetLatestAsync()).Quotes, q => q.Code == "00679B");
    }

    /// <req>REQ-DAT-10</req>
    [Fact]
    public async Task REQ_DAT_10_holiday_provider_uses_the_yearly_site_endpoint()
    {
        var list = await _services.GetRequiredService<IHolidayProvider>().GetAsync(2026);

        Assert.Equal(27, list.Count);
        Assert.Equal(
            "https://www.twse.com.tw/rwd/zh/holidaySchedule/holidaySchedule?date=20260101&response=json",
            Assert.Single(_network.Requests).ToString());
    }

    /// <req>REQ-DAT-2</req>
    /// <req>REQ-NFR-2</req>
    [Fact]
    public async Task REQ_DAT_2_http_failure_becomes_a_market_data_error_naming_the_provider()
    {
        _network.Failures["openapi.twse.com.tw/v1/exchangeReport/BWIBBU_ALL"] = HttpStatusCode.ServiceUnavailable;

        var e = await Assert.ThrowsAsync<MarketDataException>(() => _services.GetRequiredService<IValuationProvider>().GetLatestAsync());

        Assert.Equal(OpenApiParser.BwibbuSource, e.Provider);
        Assert.Contains("503", e.Message, StringComparison.Ordinal);
    }

    /// <req>REQ-NFR-1</req>
    [Fact]
    public async Task REQ_NFR_1_cancellation_is_not_reported_as_a_provider_failure()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _services.GetRequiredService<IValuationProvider>().GetLatestAsync(cts.Token));
    }

    // ---------- Daily reference-data update ----------

    /// <req>REQ-INS-2</req>
    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task REQ_DAT_4_reference_data_is_fetched_and_stored()
    {
        var results = await Updater().UpdateAsync();

        Assert.All(results, r => Assert.True(r.Fetched, $"{r.Dataset}: {r.Error}"));
        Assert.Equal(
            ["instruments-Twse", "instruments-Tpex", "bwibbu", "snapshot-Twse", "snapshot-Tpex", "holidays-2026", "holidays-2027"],
            results.Select(r => r.Dataset));

        var instruments = await _db.Get<IInstrumentRepository>().GetAllAsync();
        Assert.Contains(instruments, i => i is { Code: "00679B", Market: Market.Tpex, Type: InstrumentType.Etf });
        Assert.Equal(5, (await _db.Get<IValuationRepository>().GetLatestAsync()).Count);
        Assert.Single(await _db.Get<IPriceRepository>().GetAsync("2330", new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 30)));
        Assert.Contains(new DateOnly(2026, 2, 12), await Updater().GetStoredHolidaysAsync());
        Assert.DoesNotContain(new DateOnly(2026, 1, 2), await Updater().GetStoredHolidaysAsync());
    }

    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task REQ_DAT_4_lists_are_fetched_at_most_once_per_taipei_day()
    {
        var updater = Updater();
        await updater.UpdateAsync();
        var afterFirst = _network.Requests.Count;

        var second = await updater.UpdateAsync();
        Assert.All(second, r => Assert.False(r.Fetched));
        Assert.Equal(afterFirst, _network.Requests.Count);

        // 23:59 Taipei is still the same day; 00:01 the next day fetches again.
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 1, 23, 59, 0, TimeSpan.FromHours(8)));
        Assert.All(await updater.UpdateAsync(), r => Assert.False(r.Fetched));
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 2, 0, 1, 0, TimeSpan.FromHours(8)));
        Assert.All(await updater.UpdateAsync(), r => Assert.True(r.Fetched));
    }

    /// <req>REQ-DAT-4</req>
    [Fact]
    public async Task REQ_DAT_4_force_ignores_the_daily_limit()
    {
        var updater = Updater();
        await updater.UpdateAsync();

        Assert.All(await updater.UpdateAsync(force: true), r => Assert.True(r.Fetched));
    }

    /// <req>REQ-DAT-3</req>
    [Fact]
    public async Task REQ_DAT_3_one_failing_dataset_does_not_stop_the_others_and_is_retried_later()
    {
        _network.Failures["isin.twse.com.tw/isin/C_public.jsp?strMode=4"] = HttpStatusCode.InternalServerError;
        var updater = Updater();

        var first = await updater.UpdateAsync();

        var failed = Assert.Single(first, r => !r.Fetched);
        Assert.Equal("instruments-Tpex", failed.Dataset);
        Assert.NotNull(failed.Error);
        Assert.Equal(6, first.Count(r => r.Fetched));

        _network.Failures.Clear();
        var second = await updater.UpdateAsync();
        Assert.Equal("instruments-Tpex", Assert.Single(second, r => r.Fetched).Dataset);
    }
}
