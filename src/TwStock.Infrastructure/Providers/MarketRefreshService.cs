using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwStock.Core.Abstractions;
using TwStock.Core.Services;

namespace TwStock.Infrastructure.Providers;

/// <summary>
/// Background market data (T-16): the daily reference-data update at startup and once per day after that
/// (REQ-INS-2, REQ-DAT-4), plus intraday quotes at the configured interval during the session (REQ-DAT-9).
/// Everything stops when the window closes (REQ-NFR-1).
/// </summary>
public sealed class MarketRefreshService(
    ReferenceDataUpdater updater,
    IntradayQuoteUpdater intraday,
    TimeProvider time,
    ILogger<MarketRefreshService> logger) : BackgroundService, IMarketDataRefresher
{
    /// <summary>Outside the session the loop wakes at most this often to check for a new day.</summary>
    public static readonly TimeSpan IdleCheck = TimeSpan.FromMinutes(15);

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
            LastCompleted = time.GetLocalNow();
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

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RefreshAsync(force: false, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan wait;
            try
            {
                // The updater itself skips datasets already fetched today, so this is cheap after the first run.
                await RefreshAsync(force: false, stoppingToken);

                var (open, nextOpen) = await intraday.GetSessionAsync(stoppingToken);
                if (open)
                {
                    var outcome = await intraday.PollAsync(stoppingToken);
                    logger.LogDebug("Intraday poll: {Outcome}", outcome);
                    wait = await intraday.GetIntervalAsync(stoppingToken);
                }
                else
                {
                    var untilOpen = nextOpen - time.GetUtcNow();
                    wait = untilOpen > TimeSpan.Zero && untilOpen < IdleCheck ? untilOpen : IdleCheck;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                logger.LogError(e, "Intraday loop failed; retrying.");
                wait = IntradayQuoteUpdater.DefaultInterval;
            }

            try
            {
                await Task.Delay(wait, time, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public override void Dispose()
    {
        _gate.Dispose();
        base.Dispose();
    }
}
