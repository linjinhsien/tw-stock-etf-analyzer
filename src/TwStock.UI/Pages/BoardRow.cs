using TwStock.Core.Abstractions;
using TwStock.Core.Models;

namespace TwStock.UI.Pages;

/// <summary>An instrument with its latest stored daily row, shared by the ETF page and the ranking page.</summary>
internal sealed record BoardRow(Instrument Instrument, DailyPrice? Price)
{
    public decimal? Close => Price?.Close;
    public long? Volume => Price?.Volume;

    /// <summary>Change in percent units against the previous close (close minus change); null when it cannot be derived.</summary>
    public decimal? ChangePercent =>
        Price is { Close: { } close, Change: { } change } && close - change is var previous && previous > 0m
            ? Math.Round(change / previous * 100m, 2)
            : null;
}

internal static class BoardLoader
{
    /// <summary>Instruments that pass <paramref name="include"/>, each with its latest price row (null when it has none).</summary>
    public static async Task<List<BoardRow>> LoadAsync(IInstrumentRepository instruments, IPriceRepository prices, Func<Instrument, bool> include)
    {
        var list = (await instruments.GetAllAsync()).Where(include).ToList();
        var latest = (await prices.GetLatestAsync(list.Select(i => i.Code).ToList()))
            .GroupBy(p => p.Code)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.Date).First());
        return list.Select(i => new BoardRow(i, latest.GetValueOrDefault(i.Code))).ToList();
    }
}
