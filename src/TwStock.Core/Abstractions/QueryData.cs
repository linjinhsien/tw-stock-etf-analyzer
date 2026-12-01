using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.Core.Abstractions;

/// <summary>
/// The collections a query in the query console can use (REQ-QRY-2). Database-backed sets are <see cref="IQueryable{T}"/>
/// so filters and sorting run in SQLite (REQ-STO-5). Dispose to release the database connection.
/// </summary>
public interface IQueryDataSource : IAsyncDisposable
{
    /// <summary>Latest TWSE BWIBBU_ALL snapshot (stocks only; REQ-QRY-8).</summary>
    IQueryable<StockValuation> STOCKJSONs { get; }

    IQueryable<Instrument> Instruments { get; }

    IQueryable<DailyPrice> Prices { get; }

    IQueryable<WatchlistEntry> Watchlist { get; }

    IQueryable<Holding> Holdings { get; }

    IQueryable<InstitutionalFlow> InstitutionalFlows { get; }

    /// <summary>Holdings valued at the latest price (in memory): market value, weight, P/E, P/L.</summary>
    IReadOnlyList<PositionValuation> Positions { get; }
}

public interface IQueryDataSourceFactory
{
    /// <param name="inMemory">Load every set into memory first, for queries EF Core cannot translate to SQL (REQ-STO-5).</param>
    Task<IQueryDataSource> CreateAsync(bool inMemory, CancellationToken ct = default);
}

/// <summary>Background reference-data refresh, observed by the UI.</summary>
public interface IMarketDataRefresher
{
    bool IsRunning { get; }

    DateTimeOffset? LastCompleted { get; }

    IReadOnlyList<string> LastErrors { get; }

    /// <summary>Raised when a refresh starts or finishes.</summary>
    event Action? Changed;

    /// <param name="force">Ignore the once-per-day limit.</param>
    Task RefreshAsync(bool force, CancellationToken ct = default);
}
