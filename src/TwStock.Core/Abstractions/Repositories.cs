using TwStock.Core.Models;

namespace TwStock.Core.Abstractions;

// Storage contracts (REQ-STO-2). Core and UI depend only on these; TwStock.Infrastructure implements them with SQLite.
// Every method is async and cancellable (REQ-NFR-1). Upserts never create duplicates (REQ-STO-4).

public interface IInstrumentRepository
{
    Task<IReadOnlyList<Instrument>> GetAllAsync(CancellationToken ct = default);

    Task<Instrument?> GetAsync(string code, CancellationToken ct = default);

    Task<int> UpsertAsync(IEnumerable<Instrument> instruments, CancellationToken ct = default);
}

public interface IPriceRepository
{
    /// <summary>Prices for <paramref name="code"/> from <paramref name="from"/> to <paramref name="to"/> inclusive, oldest first.</summary>
    Task<IReadOnlyList<DailyPrice>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default);

    /// <summary>The most recent row for each of <paramref name="codes"/> (codes without data are omitted).</summary>
    Task<IReadOnlyList<DailyPrice>> GetLatestAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default);

    /// <summary>Dates already stored, used to fetch only missing dates (REQ-DAT-4).</summary>
    Task<IReadOnlySet<DateOnly>> GetStoredDatesAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<int> UpsertAsync(IEnumerable<DailyPrice> prices, CancellationToken ct = default);
}

public interface IValuationRepository
{
    /// <summary>All rows of the most recent <c>BWIBBU_ALL</c> snapshot, or empty when none is stored.</summary>
    Task<IReadOnlyList<StockValuation>> GetLatestAsync(CancellationToken ct = default);

    Task<int> UpsertAsync(IEnumerable<StockValuation> valuations, CancellationToken ct = default);
}

public interface IInstitutionalRepository
{
    Task<IReadOnlyList<InstitutionalFlow>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<int> UpsertAsync(IEnumerable<InstitutionalFlow> flows, CancellationToken ct = default);
}

public interface IEtfNavRepository
{
    /// <summary>The latest NAV row per ETF.</summary>
    Task<IReadOnlyList<EtfNav>> GetLatestAsync(CancellationToken ct = default);

    Task<int> UpsertAsync(IEnumerable<EtfNav> navs, CancellationToken ct = default);
}

public interface IPortfolioRepository
{
    Task<IReadOnlyList<Holding>> GetHoldingsAsync(CancellationToken ct = default);

    /// <summary>Adds or replaces one holding by code.</summary>
    Task UpsertHoldingAsync(Holding holding, CancellationToken ct = default);

    Task<bool> DeleteHoldingAsync(string code, CancellationToken ct = default);

    /// <summary>Replaces all holdings in one transaction, e.g. after the user confirms a re-import diff.</summary>
    Task ReplaceHoldingsAsync(IEnumerable<Holding> holdings, CancellationToken ct = default);

    Task<IReadOnlyList<AssetHistoryPoint>> GetAssetHistoryAsync(CancellationToken ct = default);

    Task<int> UpsertAssetHistoryAsync(IEnumerable<AssetHistoryPoint> points, CancellationToken ct = default);
}

public interface IWatchlistRepository
{
    Task<IReadOnlyList<WatchlistEntry>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Adds the entry; returns false when the code is already on the watchlist.</summary>
    Task<bool> AddAsync(WatchlistEntry entry, CancellationToken ct = default);

    Task<bool> RemoveAsync(string code, CancellationToken ct = default);

    Task ClearAsync(CancellationToken ct = default);
}

public interface IQueryRepository
{
    Task<IReadOnlyList<SavedQuery>> GetAllAsync(CancellationToken ct = default);

    Task<SavedQuery?> GetAsync(int id, CancellationToken ct = default);

    /// <summary>Inserts when <see cref="SavedQuery.Id"/> is 0, otherwise updates. Returns the stored query with its id.</summary>
    Task<SavedQuery> SaveAsync(SavedQuery query, CancellationToken ct = default);

    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}

public interface ISettingsRepository
{
    Task<string?> GetAsync(string key, CancellationToken ct = default);

    Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct = default);

    Task SetAsync(string key, string value, CancellationToken ct = default);
}

/// <summary>When list-type data (instrument lists, BWIBBU_ALL) was last fetched, for "at most once per day" (REQ-DAT-4).</summary>
public interface IFetchLogRepository
{
    Task<DateTimeOffset?> GetLastFetchAsync(string provider, string key, CancellationToken ct = default);

    Task SetLastFetchAsync(string provider, string key, DateTimeOffset fetchedAt, CancellationToken ct = default);
}
