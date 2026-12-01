using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwStock.Core.Abstractions;

namespace TwStock.Infrastructure.Providers;

/// <summary>
/// Runs the daily reference-data update once at startup (REQ-INS-2, REQ-DAT-4) and on demand from the UI.
/// The full T-16 service adds the intraday quote loop.
/// </summary>
public sealed class MarketRefreshService(ReferenceDataUpdater updater, ILogger<MarketRefreshService> logger) : BackgroundService, IMarketDataRefresher
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public bool IsRunning { get; private set; }

    public DateTimeOffset? LastCompleted { get; private set; }

    public IReadOnlyList<string> LastErrors { get; private set; } = [];

    public event Action? Changed;

    public async Task RefreshAsync(bool force, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            IsRunning = true;
            Changed?.Invoke();
            var results = await updater.UpdateAsync(force, ct);
            LastErrors = results.Where(r => r.Error is not null).Select(r => $"{r.Dataset}: {r.Error}").ToList();
            LastCompleted = DateTimeOffset.Now;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Reference data refresh failed.");
            LastErrors = [e.Message];
        }
        finally
        {
            IsRunning = false;
            _gate.Release();
            Changed?.Invoke();
        }
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => RefreshAsync(force: false, stoppingToken);

    public override void Dispose()
    {
        _gate.Dispose();
        base.Dispose();
    }
}
