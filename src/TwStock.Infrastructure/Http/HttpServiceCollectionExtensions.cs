using System.Net.Http.Headers;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace TwStock.Infrastructure.Http;

public static class HttpServiceCollectionExtensions
{
    /// <summary>
    /// Registers one named <see cref="HttpClient"/> per provider (REQ-PLT-3). Pipeline, outermost first:
    /// allowed-hosts check → retry with exponential backoff, attempt and total timeouts (standard resilience handler)
    /// → per-host throttle → network. Throttling sits inside the retry so retries are throttled too.
    /// </summary>
    /// <param name="primaryHandler">Replaces the network handler, for tests.</param>
    public static IServiceCollection AddTwStockHttp(
        this IServiceCollection services,
        HttpPipelineOptions? options = null,
        Func<HttpMessageHandler>? primaryHandler = null)
    {
        var o = options ?? HttpPipelineOptions.Default;
        services.AddSingleton(o);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<HostThrottle>();
        services.AddTransient<ThrottlingHandler>();
        services.AddTransient<AllowedHostsHandler>();

        var userAgent = new ProductInfoHeaderValue("tw-stock-etf-analyzer", Version());

        foreach (var (name, baseAddress) in HttpClientNames.BaseAddresses)
        {
            var builder = services.AddHttpClient(name, c =>
            {
                c.BaseAddress = baseAddress;
                c.DefaultRequestHeaders.UserAgent.Add(userAgent);
                c.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/html, */*");

                // The resilience handler enforces timeouts; this only stops HttpClient's own 100 s limit from interfering.
                c.Timeout = Timeout.InfiniteTimeSpan;
            });

            builder.AddHttpMessageHandler<AllowedHostsHandler>();
            builder.AddStandardResilienceHandler(r => Configure(r, o));
            builder.AddHttpMessageHandler<ThrottlingHandler>();

            if (primaryHandler is not null)
            {
                builder.ConfigurePrimaryHttpMessageHandler(primaryHandler);
            }
        }

        return services;
    }

    private static void Configure(HttpStandardResilienceOptions r, HttpPipelineOptions o)
    {
        r.Retry.MaxRetryAttempts = o.MaxRetryAttempts;
        r.Retry.BackoffType = DelayBackoffType.Exponential;
        r.Retry.UseJitter = true;
        r.Retry.Delay = o.RetryBaseDelay;
        r.AttemptTimeout.Timeout = o.AttemptTimeout;
        r.TotalRequestTimeout.Timeout = o.TotalTimeout;

        // The circuit breaker's sampling window must be at least twice the attempt timeout.
        var sampling = o.AttemptTimeout * 2;
        r.CircuitBreaker.SamplingDuration = sampling < TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : sampling;
    }

    private static string Version() =>
        typeof(HttpServiceCollectionExtensions).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";
}
