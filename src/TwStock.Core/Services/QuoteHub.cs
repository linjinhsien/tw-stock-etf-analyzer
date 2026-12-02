using System.Collections.Concurrent;
using TwStock.Core.Instruments;
using TwStock.Core.Models;

namespace TwStock.Core.Services;

/// <summary>
/// Latest intraday quote per code, shared by the background service and the pages (REQ-DAT-9).
/// Pages call <see cref="Track"/> for instruments they show; the service polls holdings, watchlist and tracked codes.
/// </summary>
public sealed class QuoteHub
{
    private readonly ConcurrentDictionary<string, RealtimeQuote> _quotes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (Market Market, int Count)> _tracked = new(StringComparer.Ordinal);

    /// <summary>Raised after new quotes are published, with the codes that changed.</summary>
    public event Action<IReadOnlyCollection<string>>? Updated;

    public DateTimeOffset? LastUpdate { get; private set; }

    public string? LastError { get; private set; }

    public RealtimeQuote? Get(string code) =>
        _quotes.TryGetValue(InstrumentClassifier.Normalize(code), out var q) ? q : null;

    public IReadOnlyDictionary<string, RealtimeQuote> Snapshot() => new Dictionary<string, RealtimeQuote>(_quotes, StringComparer.Ordinal);

    /// <summary>Start following a code; dispose the result when the page no longer shows it. Calls are counted.</summary>
    public IDisposable Track(string code, Market market)
    {
        var key = InstrumentClassifier.Normalize(code);
        _tracked.AddOrUpdate(key, (market, 1), (_, v) => (market, v.Count + 1));
        return new Release(() =>
        {
            while (_tracked.TryGetValue(key, out var v))
            {
                var updated = v.Count <= 1
                    ? _tracked.TryRemove(new KeyValuePair<string, (Market, int)>(key, v))
                    : _tracked.TryUpdate(key, (v.Market, v.Count - 1), v);
                if (updated)
                {
                    break;
                }
            }
        });
    }

    public IReadOnlyCollection<(string Code, Market Market)> Tracked => _tracked.Select(kv => (kv.Key, kv.Value.Market)).ToList();

    public void Publish(IReadOnlyList<RealtimeQuote> quotes, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(quotes);
        var changed = new List<string>(quotes.Count);
        foreach (var q in quotes)
        {
            if (!_quotes.TryGetValue(q.Code, out var old) || old != q)
            {
                _quotes[q.Code] = q;
                changed.Add(q.Code);
            }
        }

        LastUpdate = at;
        LastError = null;
        if (changed.Count > 0)
        {
            Updated?.Invoke(changed);
        }
    }

    public void ReportError(string message)
    {
        LastError = message;
        Updated?.Invoke([]);
    }

    /// <summary>Quotes from an earlier day must not be mixed into today's values.</summary>
    public void ClearIfOlderThan(DateOnly day)
    {
        var stale = _quotes.Where(kv => DateOnly.FromDateTime(kv.Value.Time.DateTime) < day).Select(kv => kv.Key).ToList();
        foreach (var code in stale)
        {
            _quotes.TryRemove(code, out _);
        }
    }

    private sealed class Release(Action release) : IDisposable
    {
        private int _done;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) == 0)
            {
                release();
            }
        }
    }
}
