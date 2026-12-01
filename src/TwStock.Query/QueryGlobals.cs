using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.Query;

/// <summary>
/// What a query can see (REQ-QRY-2). Property names are the names users type, e.g.
/// <c>from s in STOCKJSONs where s.PEratio &lt; 30 select s</c>.
/// </summary>
public sealed class QueryGlobals(IQueryDataSource source, CancellationToken cancellation)
{
    /// <summary>Latest TWSE BWIBBU_ALL snapshot: Date, Code, Name, PEratio, DividendYield, PBratio. Stocks only.</summary>
    public IQueryable<StockValuation> STOCKJSONs => source.STOCKJSONs;

    /// <summary>All listed stocks and ETFs: Code, Name, Market, Type, IsEtf.</summary>
    public IQueryable<Instrument> Instruments => source.Instruments;

    /// <summary>Stored daily prices: Code, Date, Open, High, Low, Close, Volume, Change, Source.</summary>
    public IQueryable<DailyPrice> Prices => source.Prices;

    public IQueryable<WatchlistEntry> Watchlist => source.Watchlist;

    /// <summary>Your holdings: Code, Name, Shares, AverageCost, Source (Imported or Manual).</summary>
    public IQueryable<Holding> Holdings => source.Holdings;

    /// <summary>Institutional net buy/sell in shares: Code, Date, ForeignNet, InvestmentTrustNet, DealerNet.</summary>
    public IQueryable<InstitutionalFlow> InstitutionalFlows => source.InstitutionalFlows;

    /// <summary>Holdings valued at the latest price: MarketValue, Weight, Price, Change, PEratio, UnrealizedPnl, IsEtf, …</summary>
    public IReadOnlyList<PositionValuation> Positions => source.Positions;

    /// <summary>Used by code the engine inserts into loops; the double underscore keeps it out of the way.</summary>
#pragma warning disable CA1707 // Identifiers should not contain underscores
    public CancellationToken __ct => cancellation;
#pragma warning restore CA1707
}
