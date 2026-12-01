using TwStock.Core.Models;

namespace TwStock.Core.Abstractions;

/// <summary>A provider failed: network error, bad status, or a payload it could not read (REQ-DAT-2).</summary>
public sealed class MarketDataException(string provider, string message, Exception? inner = null)
    : Exception($"{provider}: {message}", inner)
{
    public string Provider { get; } = provider;
}

/// <summary>Listed stocks and ETFs of one market, classified (REQ-INS-2, REQ-INS-3).</summary>
public interface IInstrumentListProvider
{
    Task<IReadOnlyList<Instrument>> GetAsync(Market market, CancellationToken ct = default);
}

/// <summary>Latest TWSE <c>BWIBBU_ALL</c> snapshot: P/E, dividend yield, P/B (REQ-DAT-5).</summary>
public interface IValuationProvider
{
    Task<IReadOnlyList<StockValuation>> GetLatestAsync(CancellationToken ct = default);
}

/// <summary>Quotes for every instrument of one market on the latest trading day, plus OHLCV rows for those that traded.</summary>
public sealed record QuoteSnapshot(Market Market, IReadOnlyList<MarketQuote> Quotes, IReadOnlyList<DailyPrice> Prices);

public interface IDailyQuoteSnapshotProvider
{
    Market Market { get; }

    Task<QuoteSnapshot> GetLatestAsync(CancellationToken ct = default);
}

/// <summary>
/// One entry of the exchange holiday schedule. Some entries are notices about normal trading days
/// (e.g. 「開始交易日」, 「最後交易日」); those have <see cref="IsClosed"/> = false.
/// </summary>
public sealed record MarketHoliday(DateOnly Date, string Name, string Description, bool IsClosed);

public interface IHolidayProvider
{
    Task<IReadOnlyList<MarketHoliday>> GetAsync(int year, CancellationToken ct = default);
}
