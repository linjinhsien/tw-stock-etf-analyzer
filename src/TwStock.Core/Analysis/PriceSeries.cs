using TwStock.Core.Models;

namespace TwStock.Core.Analysis;

/// <summary>
/// Price arrays ready for <see cref="Indicators"/>: sorted by date, rows without a close removed,
/// and a missing high or low replaced by the close.
/// </summary>
public sealed class PriceSeries
{
    private PriceSeries(DateOnly[] dates, decimal[] highs, decimal[] lows, decimal[] closes, long[] volumes)
    {
        Dates = dates;
        Highs = highs;
        Lows = lows;
        Closes = closes;
        Volumes = volumes;
    }

    public IReadOnlyList<DateOnly> Dates { get; }

    public IReadOnlyList<decimal> Highs { get; }

    public IReadOnlyList<decimal> Lows { get; }

    public IReadOnlyList<decimal> Closes { get; }

    public IReadOnlyList<long> Volumes { get; }

    public int Count => Closes.Count;

    public static PriceSeries From(IEnumerable<DailyPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(prices);

        var rows = prices
            .Where(p => p.Close is not null)
            .GroupBy(p => p.Date)
            .Select(g => g.Last())
            .OrderBy(p => p.Date)
            .ToList();

        return new PriceSeries(
            rows.Select(p => p.Date).ToArray(),
            rows.Select(p => p.High ?? p.Close!.Value).ToArray(),
            rows.Select(p => p.Low ?? p.Close!.Value).ToArray(),
            rows.Select(p => p.Close!.Value).ToArray(),
            rows.Select(p => p.Volume).ToArray());
    }
}
