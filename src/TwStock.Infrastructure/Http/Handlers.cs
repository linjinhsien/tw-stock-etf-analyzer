using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace TwStock.Infrastructure.Http;

/// <summary>
/// Shared per-host gate: request starts to the same host are spaced by at least the configured interval (REQ-DAT-7).
/// Registered as a singleton so every client and every retry attempt shares the same schedule.
/// </summary>
public sealed class HostThrottle(HttpPipelineOptions options, TimeProvider time, TwStock.Core.Services.AppSettings? settings = null)
{
    private readonly ConcurrentDictionary<string, Gate> _gates = new(StringComparer.OrdinalIgnoreCase);

    public async Task WaitTurnAsync(string host, CancellationToken ct)
    {
        var gate = _gates.GetOrAdd(host, h => new Gate(options.MinIntervalFor(h)));
        await gate.Lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (gate.LastStart is { } last)
            {
                var wait = last + EffectiveInterval(gate.Interval) - time.GetUtcNow();
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, time, ct).ConfigureAwait(false);
                }
            }

            gate.LastStart = time.GetUtcNow();
        }
        finally
        {
            gate.Lock.Release();
        }
    }

    /// <summary>The host's interval, raised to the user's throttle setting when that is longer; read on every request so changes apply at once (REQ-UI-5).</summary>
    private TimeSpan EffectiveInterval(TimeSpan hostInterval)
    {
        var user = TimeSpan.FromSeconds((double)(settings?.Current.ThrottleSeconds ?? 0m));
        return user > hostInterval ? user : hostInterval;
    }

    private sealed class Gate(TimeSpan interval)
    {
        public SemaphoreSlim Lock { get; } = new(1, 1);

        public TimeSpan Interval { get; } = interval;

        public DateTimeOffset? LastStart { get; set; }
    }
}

/// <summary>Waits for the host's turn before every attempt, including retries.</summary>
public sealed class ThrottlingHandler(HostThrottle throttle) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { } uri)
        {
            await throttle.WaitTurnAsync(uri.Host, cancellationToken).ConfigureAwait(false);
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>Refuses requests to hosts that are not market-data providers (REQ-SEC-2).</summary>
public sealed class AllowedHostsHandler(HttpPipelineOptions options, ILogger<AllowedHostsHandler> logger) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri;
        if (uri is null || uri.Scheme != Uri.UriSchemeHttps || !options.AllowedHosts.Contains(uri.Host))
        {
            logger.LogError("Blocked request to {Uri}: host is not an allowed market-data provider.", uri);
            throw new HttpRequestException($"Request to '{uri}' was blocked: only HTTPS requests to market-data providers are allowed.");
        }

        return base.SendAsync(request, cancellationToken);
    }
}
