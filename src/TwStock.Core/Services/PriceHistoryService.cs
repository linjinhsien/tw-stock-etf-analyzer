using System.Globalization;
using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Time;

namespace TwStock.Core.Services;

/// <summary>One provider call for one month.</summary>
public sealed record ProviderAttempt(int Year, int Month, string Provider, bool Success, string? Error = null);

/// <summary>
/// Prices for the requested range (stored plus newly fetched), the attempts made, and whether every needed month
/// was fetched. When all providers fail, <see cref="Prices"/> still holds the previously stored rows (REQ-DAT-3).
/// </summary>
public sealed record PriceHistoryResult(IReadOnlyList<DailyPrice> Prices, IReadOnlyList<ProviderAttempt> Attempts)
{
    /// <summary>Months for which every provider failed.</summary>
    public IReadOnlyList<(int Year, int Month)> FailedMonths =>
        Attempts.GroupBy(a => (a.Year, a.Month)).Where(g => !g.Any(a => a.Success)).Select(g => g.Key).ToList();

    public bool Complete => FailedMonths.Count == 0;

    /// <summary>Sources of the returned rows, for "資料來源" (REQ-DAT-2).</summary>
    public IReadOnlyList<string> Sources => Prices.Select(p => p.Source).Distinct(StringComparer.Ordinal).ToList();

    public IReadOnlyList<string> Errors => Attempts.Where(a => !a.Success).Select(a => $"{a.Provider} {a.Year}-{a.Month:00}: {a.Error}").ToList();
}

/// <summary>
/// Loads daily prices: database first, then only the months with missing trading days, trying providers in priority
/// order per month (REQ-DAT-1, REQ-DAT-2, REQ-DAT-3, REQ-DAT-4, REQ-DAT-10).
/// </summary>
public sealed class PriceHistoryService(
    IPriceRepository prices,
    IFetchLogRepository fetchLog,
    IHolidayCalendar holidays,
    IEnumerable<IPriceHistoryProvider> providers,
    TimeProvider time)
{
    public const string FetchLogProvider = "prices";

    /// <summary>Daily data is published after the close; before this Taipei time today is not expected yet.</summary>
    public static readonly TimeOnly DailyDataReady = new(14, 30);

    private readonly IReadOnlyList<IPriceHistoryProvider> _providers = providers.OrderBy(p => p.Priority).ToList();

    public async Task<PriceHistoryResult> GetAsync(Instrument instrument, DateOnly from, DateOnly to, CancellationToken ct = default, bool storedOnly = false)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        if (to < from)
        {
            throw new ArgumentException("'to' is before 'from'.", nameof(to));
        }

        var code = InstrumentClassifier.Normalize(instrument.Code);
        var clock = new TradingClock(time, await holidays.GetClosedDaysAsync(ct));
        var now = clock.NowInTaipei;
        var today = clock.TodayInTaipei;
        var lastExpected = to < today ? to : TimeOnly.FromDateTime(now.DateTime) >= DailyDataReady ? today : today.AddDays(-1);

        var stored = await prices.GetStoredDatesAsync(code, from, to, ct);
        var missingMonths = clock.TradingDays(from, lastExpected)
            .Where(d => !stored.Contains(d))
            .Select(d => (d.Year, d.Month))
            .Distinct()
            .ToList();

        var sources = storedOnly ? [] : _providers.Where(p => p.Supports(instrument.Market)).ToList();
        var attempts = new List<ProviderAttempt>();

        // One Yahoo call covers the whole range; the exchange sources need one call per month, so they are the fallback.
        if (missingMonths.Count > 1 && sources.OfType<IPriceHistoryRangeProvider>().FirstOrDefault() is { } ranged)
        {
            var first = new DateOnly(missingMonths[0].Year, missingMonths[0].Month, 1);
            try
            {
                var rows = await ranged.GetRangeAsync(code, instrument.Market, first, lastExpected, ct);
                await prices.UpsertAsync(rows.Where(r => !stored.Contains(r.Date)), ct);
                var fetchedAt = time.GetUtcNow();
                var covered = rows.Select(r => (r.Date.Year, r.Date.Month)).ToHashSet();
                foreach (var (year, month) in missingMonths.Where(covered.Contains).ToList())
                {
                    await fetchLog.SetLastFetchAsync(FetchLogProvider, Key(code, year, month), fetchedAt, ct);
                    attempts.Add(new ProviderAttempt(year, month, ranged.Name, true));
                }

                missingMonths = missingMonths.Where(m => !covered.Contains(m)).ToList();
            }
            catch (MarketDataException e)
            {
                attempts.Add(new ProviderAttempt(first.Year, first.Month, ranged.Name, false, e.Message));
            }
        }

        foreach (var (year, month) in missingMonths)
        {
            var key = Key(code, year, month);
            var monthEnd = new DateOnly(year, month, DateTime.DaysInMonth(year, month));

            // A month fetched after it ended is complete; remaining gaps are suspensions, not missing data.
            if (monthEnd < today && await fetchLog.GetLastFetchAsync(FetchLogProvider, key, ct) is { } last
                && DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(last, TradingClock.TaipeiTimeZone).DateTime) > monthEnd)
            {
                continue;
            }

            foreach (var provider in sources)
            {
                try
                {
                    var rows = await provider.GetMonthAsync(code, instrument.Market, year, month, ct);
                    await prices.UpsertAsync(rows.Where(r => r.Date.Year == year && r.Date.Month == month), ct);
                    await fetchLog.SetLastFetchAsync(FetchLogProvider, key, time.GetUtcNow(), ct);
                    attempts.Add(new ProviderAttempt(year, month, provider.Name, true));
                    break;
                }
                catch (MarketDataException e)
                {
                    attempts.Add(new ProviderAttempt(year, month, provider.Name, false, e.Message));
                }
            }
        }

        return new PriceHistoryResult(await prices.GetAsync(code, from, to, ct), attempts);
    }

    public static string Key(string code, int year, int month) =>
        string.Create(CultureInfo.InvariantCulture, $"{code}:{year:0000}-{month:00}");
}
