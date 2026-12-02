using System.Globalization;
using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Time;

namespace TwStock.Core.Services;

/// <summary>Flows for the requested trading days, plus errors for days that could not be fetched.</summary>
public sealed record InstitutionalResult(IReadOnlyList<InstitutionalFlow> Flows, IReadOnlyList<DateOnly> ExpectedDays, IReadOnlyList<string> Errors)
{
    public bool Complete => Errors.Count == 0;

    /// <summary>Days not fetched because the call hit its fetch limit; a later call fetches them.</summary>
    public int Deferred { get; init; }
}

/// <summary>
/// Institutional flows for one instrument over the last N trading days (REQ-CHP-1). Each provider call returns the
/// whole market for a day, so every row is stored; later lookups of other instruments need no network.
/// A day counts as fetched once a call returned rows (fetch log), so instruments without activity are not refetched.
/// </summary>
public sealed class InstitutionalService(
    IInstitutionalRepository flows,
    IFetchLogRepository fetchLog,
    IHolidayCalendar holidays,
    IEnumerable<IInstitutionalProvider> providers,
    TimeProvider time)
{
    public const string FetchLogProvider = "institutional";
    public const int DefaultTradingDays = 20;

    /// <summary>TWSE and TPEx publish the day's institutional data in the afternoon; before this, today is not expected.</summary>
    public static readonly TimeOnly DailyDataReady = new(16, 30);

    public async Task<InstitutionalResult> GetAsync(Instrument instrument, int tradingDays = DefaultTradingDays, CancellationToken ct = default, bool storedOnly = false, int? maxFetches = null)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentOutOfRangeException.ThrowIfLessThan(tradingDays, 1);

        var code = InstrumentClassifier.Normalize(instrument.Code);
        var clock = new TradingClock(time, await holidays.GetClosedDaysAsync(ct));
        var today = clock.TodayInTaipei;
        var last = TimeOnly.FromDateTime(clock.NowInTaipei.DateTime) >= DailyDataReady ? today : today.AddDays(-1);

        var expected = new List<DateOnly>(tradingDays);
        for (var d = last; expected.Count < tradingDays && d > last.AddYears(-1); d = d.AddDays(-1))
        {
            if (clock.IsTradingDay(d))
            {
                expected.Add(d);
            }
        }

        expected.Reverse();
        var errors = new List<string>();
        var fetched = 0;
        var deferred = 0;
        var provider = providers.FirstOrDefault(p => p.Market == instrument.Market);
        if (storedOnly)
        {
            // Network skipped (analysis fetch timeout): use what the database already has.
        }
        else if (provider is null)
        {
            errors.Add($"No institutional data source for {instrument.Market}.");
        }
        else
        {
            foreach (var day in Enumerable.Reverse(expected))
            {
                var key = Key(instrument.Market, day);
                if (await fetchLog.GetLastFetchAsync(FetchLogProvider, key, ct) is not null)
                {
                    continue;
                }

                if (maxFetches is { } limit && fetched >= limit)
                {
                    deferred++;
                    continue;
                }

                fetched++;
                try
                {
                    var rows = await provider.GetDayAsync(day, ct);
                    if (rows.Count > 0)
                    {
                        await flows.UpsertAsync(rows, ct);
                        await fetchLog.SetLastFetchAsync(FetchLogProvider, key, time.GetUtcNow(), ct);
                    }
                }
                catch (MarketDataException e)
                {
                    errors.Add($"{provider.Name} {day:yyyy-MM-dd}: {e.Message}");
                }
            }
        }

        var stored = expected.Count == 0 ? [] : await flows.GetAsync(code, expected[0], expected[^1], ct);
        return new InstitutionalResult(stored, expected, errors) { Deferred = deferred };
    }

    public static string Key(Market market, DateOnly day) =>
        string.Create(CultureInfo.InvariantCulture, $"{market}:{day:yyyy-MM-dd}");
}
