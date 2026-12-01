using Microsoft.EntityFrameworkCore;
using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;

namespace TwStock.Infrastructure.Persistence;

// SQLite implementations of the Core repository interfaces (REQ-STO-1, REQ-STO-2).
// Each call creates a short-lived DbContext, so repositories are safe to share between the UI and background services.

internal sealed class InstrumentRepository(IDbContextFactory<AppDbContext> factory) : IInstrumentRepository
{
    public async Task<IReadOnlyList<Instrument>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Instruments.AsNoTracking().OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task<Instrument?> GetAsync(string code, CancellationToken ct = default)
    {
        var key = InstrumentClassifier.Normalize(code);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Instruments.AsNoTracking().FirstOrDefaultAsync(x => x.Code == key, ct);
    }

    public async Task<int> UpsertAsync(IEnumerable<Instrument> instruments, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await SqliteUpsert.UpsertAsync(db, instruments, ct);
    }
}

internal sealed class PriceRepository(IDbContextFactory<AppDbContext> factory) : IPriceRepository
{
    public async Task<IReadOnlyList<DailyPrice>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var key = InstrumentClassifier.Normalize(code);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DailyPrices.AsNoTracking()
            .Where(x => x.Code == key && x.Date >= from && x.Date <= to)
            .OrderBy(x => x.Date)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<DailyPrice>> GetLatestAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(codes);
        var keys = codes.Select(InstrumentClassifier.Normalize).Distinct(StringComparer.Ordinal).ToList();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DailyPrices.AsNoTracking()
            .Where(x => keys.Contains(x.Code))
            .GroupBy(x => x.Code)
            .Select(g => g.OrderByDescending(x => x.Date).First())
            .ToListAsync(ct);
    }

    public async Task<IReadOnlySet<DateOnly>> GetStoredDatesAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var key = InstrumentClassifier.Normalize(code);
        await using var db = await factory.CreateDbContextAsync(ct);
        var dates = await db.DailyPrices.AsNoTracking()
            .Where(x => x.Code == key && x.Date >= from && x.Date <= to)
            .Select(x => x.Date)
            .ToListAsync(ct);
        return dates.ToHashSet();
    }

    public async Task<int> UpsertAsync(IEnumerable<DailyPrice> prices, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await SqliteUpsert.UpsertAsync(db, prices, ct);
    }
}

internal sealed class ValuationRepository(IDbContextFactory<AppDbContext> factory) : IValuationRepository
{
    public async Task<IReadOnlyList<StockValuation>> GetLatestAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var latest = await db.Valuations.MaxAsync(x => (DateOnly?)x.Date, ct);
        if (latest is null)
        {
            return [];
        }

        return await db.Valuations.AsNoTracking().Where(x => x.Date == latest.Value).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task<int> UpsertAsync(IEnumerable<StockValuation> valuations, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await SqliteUpsert.UpsertAsync(db, valuations, ct);
    }
}

internal sealed class InstitutionalRepository(IDbContextFactory<AppDbContext> factory) : IInstitutionalRepository
{
    public async Task<IReadOnlyList<InstitutionalFlow>> GetAsync(string code, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var key = InstrumentClassifier.Normalize(code);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.InstitutionalFlows.AsNoTracking()
            .Where(x => x.Code == key && x.Date >= from && x.Date <= to)
            .OrderBy(x => x.Date)
            .ToListAsync(ct);
    }

    public async Task<int> UpsertAsync(IEnumerable<InstitutionalFlow> flows, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await SqliteUpsert.UpsertAsync(db, flows, ct);
    }
}

internal sealed class EtfNavRepository(IDbContextFactory<AppDbContext> factory) : IEtfNavRepository
{
    public async Task<IReadOnlyList<EtfNav>> GetLatestAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.EtfNavs.AsNoTracking()
            .GroupBy(x => x.Code)
            .Select(g => g.OrderByDescending(x => x.Time).First())
            .ToListAsync(ct);
    }

    public async Task<int> UpsertAsync(IEnumerable<EtfNav> navs, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await SqliteUpsert.UpsertAsync(db, navs, ct);
    }
}

internal sealed class PortfolioRepository(IDbContextFactory<AppDbContext> factory) : IPortfolioRepository
{
    public async Task<IReadOnlyList<Holding>> GetHoldingsAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Holdings.AsNoTracking().OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task UpsertHoldingAsync(Holding holding, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(holding);
        await using var db = await factory.CreateDbContextAsync(ct);
        await SqliteUpsert.UpsertAsync(db, [Normalize(holding)], ct);
    }

    public async Task<bool> DeleteHoldingAsync(string code, CancellationToken ct = default)
    {
        var key = InstrumentClassifier.Normalize(code);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Holdings.Where(x => x.Code == key).ExecuteDeleteAsync(ct) > 0;
    }

    public async Task ReplaceHoldingsAsync(IEnumerable<Holding> holdings, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(holdings);
        var rows = holdings.Select(Normalize).ToList();

        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Holdings.ExecuteDeleteAsync(ct);
        db.Holdings.AddRange(rows);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<AssetHistoryPoint>> GetAssetHistoryAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.AssetHistory.AsNoTracking().OrderBy(x => x.Date).ToListAsync(ct);
    }

    public async Task<int> UpsertAssetHistoryAsync(IEnumerable<AssetHistoryPoint> points, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await SqliteUpsert.UpsertAsync(db, points, ct);
    }

    private static Holding Normalize(Holding h) => h with { Code = InstrumentClassifier.Normalize(h.Code) };
}

internal sealed class WatchlistRepository(IDbContextFactory<AppDbContext> factory) : IWatchlistRepository
{
    public async Task<IReadOnlyList<WatchlistEntry>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Watchlist.AsNoTracking().OrderBy(x => x.AddedAt).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public async Task<bool> AddAsync(WatchlistEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var row = entry with { Code = InstrumentClassifier.Normalize(entry.Code) };
        await using var db = await factory.CreateDbContextAsync(ct);
        if (await db.Watchlist.AnyAsync(x => x.Code == row.Code, ct))
        {
            return false;
        }

        db.Watchlist.Add(row);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> RemoveAsync(string code, CancellationToken ct = default)
    {
        var key = InstrumentClassifier.Normalize(code);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Watchlist.Where(x => x.Code == key).ExecuteDeleteAsync(ct) > 0;
    }

    public async Task ClearAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Watchlist.ExecuteDeleteAsync(ct);
    }
}

internal sealed class QueryRepository(IDbContextFactory<AppDbContext> factory) : IQueryRepository
{
    public async Task<IReadOnlyList<SavedQuery>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SavedQueries.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync(ct);
    }

    public async Task<SavedQuery?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SavedQueries.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<SavedQuery> SaveAsync(SavedQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var db = await factory.CreateDbContextAsync(ct);
        if (query.Id == 0)
        {
            db.SavedQueries.Add(query);
        }
        else
        {
            db.SavedQueries.Update(query);
        }

        await db.SaveChangesAsync(ct);
        return query;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SavedQueries.Where(x => x.Id == id).ExecuteDeleteAsync(ct) > 0;
    }
}

internal sealed class SettingsRepository(IDbContextFactory<AppDbContext> factory) : ISettingsRepository
{
    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Settings.AsNoTracking().Where(x => x.Key == key).Select(x => x.Value).FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Settings.AsNoTracking().ToDictionaryAsync(x => x.Key, x => x.Value, StringComparer.Ordinal, ct);
    }

    public async Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await SqliteUpsert.UpsertAsync(db, [new SettingEntity { Key = key, Value = value }], ct);
    }
}

internal sealed class FetchLogRepository(IDbContextFactory<AppDbContext> factory) : IFetchLogRepository
{
    public async Task<DateTimeOffset?> GetLastFetchAsync(string provider, string key, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.FetchLog.AsNoTracking().FirstOrDefaultAsync(x => x.Provider == provider && x.Key == key, ct);
        return row?.FetchedAt;
    }

    public async Task SetLastFetchAsync(string provider, string key, DateTimeOffset fetchedAt, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await SqliteUpsert.UpsertAsync(db, [new FetchLogEntity { Provider = provider, Key = key, FetchedAt = fetchedAt }], ct);
    }
}
