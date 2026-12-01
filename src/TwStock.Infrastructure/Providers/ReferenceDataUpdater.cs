using Microsoft.Extensions.Logging;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Time;

namespace TwStock.Infrastructure.Providers;

public sealed record UpdateResult(string Dataset, bool Fetched, int Rows, string? Error = null);

/// <summary>
/// Refreshes list-type data at most once per Taipei calendar day (REQ-INS-2, REQ-DAT-4): instrument lists, BWIBBU_ALL,
/// daily quote snapshots and the holiday schedule. A failed dataset is reported and retried next time; the others still run.
/// </summary>
public sealed class ReferenceDataUpdater(
    IInstrumentListProvider instruments,
    IValuationProvider valuations,
    IEnumerable<IDailyQuoteSnapshotProvider> snapshots,
    IHolidayProvider holidays,
    IInstrumentRepository instrumentRepository,
    IValuationRepository valuationRepository,
    IPriceRepository priceRepository,
    ISettingsRepository settings,
    IFetchLogRepository fetchLog,
    TimeProvider time,
    ILogger<ReferenceDataUpdater> logger) : IHolidayCalendar
{
    public const string Provider = "reference";
    public const string HolidaySettingPrefix = "Holidays:";

    /// <summary>Runs every dataset that has not been fetched today. <paramref name="force"/> ignores the daily limit.</summary>
    public async Task<IReadOnlyList<UpdateResult>> UpdateAsync(bool force = false, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), TradingClock.TaipeiTimeZone).DateTime);
        var results = new List<UpdateResult>();

        foreach (var market in new[] { Market.Twse, Market.Tpex })
        {
            results.Add(await RunAsync($"instruments-{market}", today, force, async () =>
                await instrumentRepository.UpsertAsync(await instruments.GetAsync(market, ct), ct), ct));
        }

        results.Add(await RunAsync("bwibbu", today, force, async () =>
            await valuationRepository.UpsertAsync(await valuations.GetLatestAsync(ct), ct), ct));

        foreach (var provider in snapshots)
        {
            results.Add(await RunAsync($"snapshot-{provider.Market}", today, force, async () =>
                await priceRepository.UpsertAsync((await provider.GetLatestAsync(ct)).Prices, ct), ct));
        }

        foreach (var year in new[] { today.Year, today.Year + 1 })
        {
            results.Add(await RunAsync($"holidays-{year}", today, force, async () =>
            {
                var closed = (await holidays.GetAsync(year, ct)).Where(h => h.IsClosed).Select(h => h.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).ToList();
                await settings.SetAsync(HolidaySettingPrefix + year, string.Join(',', closed), ct);
                return closed.Count;
            }, ct));
        }

        return results;
    }

    public Task<IReadOnlySet<DateOnly>> GetClosedDaysAsync(CancellationToken ct = default) => GetStoredHolidaysAsync(ct);

    /// <summary>Closed market days stored by <see cref="UpdateAsync"/>, for <see cref="TradingClock"/>.</summary>
    public async Task<IReadOnlySet<DateOnly>> GetStoredHolidaysAsync(CancellationToken ct = default)
    {
        var all = await settings.GetAllAsync(ct);
        return all.Where(kv => kv.Key.StartsWith(HolidaySettingPrefix, StringComparison.Ordinal))
            .SelectMany(kv => kv.Value.Split(',', StringSplitOptions.RemoveEmptyEntries))
            .Select(s => DateOnly.ParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))
            .ToHashSet();
    }

    private async Task<UpdateResult> RunAsync(string dataset, DateOnly today, bool force, Func<Task<int>> fetch, CancellationToken ct)
    {
        if (!force && await fetchLog.GetLastFetchAsync(Provider, dataset, ct) is { } last
            && DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(last, TradingClock.TaipeiTimeZone).DateTime) == today)
        {
            return new UpdateResult(dataset, false, 0);
        }

        try
        {
            var rows = await fetch();
            await fetchLog.SetLastFetchAsync(Provider, dataset, time.GetUtcNow(), ct);
            logger.LogInformation("Updated {Dataset}: {Rows} rows", dataset, rows);
            return new UpdateResult(dataset, true, rows);
        }
        catch (MarketDataException e)
        {
            return new UpdateResult(dataset, false, 0, e.Message);
        }
    }
}
