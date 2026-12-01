using Microsoft.EntityFrameworkCore;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;
using TwStock.Core.Services;

namespace TwStock.Infrastructure.Persistence;

/// <summary>Creates query-console data sources over the local database (REQ-QRY-2, REQ-STO-5).</summary>
internal sealed class EfQueryDataSourceFactory(IDbContextFactory<AppDbContext> contexts, PortfolioService portfolio) : IQueryDataSourceFactory
{
    public async Task<IQueryDataSource> CreateAsync(bool inMemory, CancellationToken ct = default)
    {
        var positions = (await portfolio.GetAsync(ct)).Positions;
        var db = await contexts.CreateDbContextAsync(ct);
        try
        {
            var latest = await db.Valuations.MaxAsync(v => (DateOnly?)v.Date, ct);
            var valuations = db.Valuations.AsNoTracking().Where(v => latest != null && v.Date == latest);

            if (!inMemory)
            {
                return new Source(db, valuations, db.Instruments.AsNoTracking(), db.DailyPrices.AsNoTracking(), db.Watchlist.AsNoTracking(),
                    db.Holdings.AsNoTracking(), db.InstitutionalFlows.AsNoTracking(), positions);
            }

            // Everything is loaded so any LINQ works, at the cost of memory and load time.
            var source = new Source(
                null,
                (await valuations.ToListAsync(ct)).AsQueryable(),
                (await db.Instruments.AsNoTracking().ToListAsync(ct)).AsQueryable(),
                (await db.DailyPrices.AsNoTracking().ToListAsync(ct)).AsQueryable(),
                (await db.Watchlist.AsNoTracking().ToListAsync(ct)).AsQueryable(),
                (await db.Holdings.AsNoTracking().ToListAsync(ct)).AsQueryable(),
                (await db.InstitutionalFlows.AsNoTracking().ToListAsync(ct)).AsQueryable(),
                positions);
            await db.DisposeAsync();
            return source;
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }

    private sealed class Source(
        AppDbContext? db,
        IQueryable<StockValuation> stockJsons,
        IQueryable<Instrument> instruments,
        IQueryable<DailyPrice> prices,
        IQueryable<WatchlistEntry> watchlist,
        IQueryable<Holding> holdings,
        IQueryable<InstitutionalFlow> flows,
        IReadOnlyList<PositionValuation> positions) : IQueryDataSource
    {
        public IQueryable<StockValuation> STOCKJSONs => stockJsons;
        public IQueryable<Instrument> Instruments => instruments;
        public IQueryable<DailyPrice> Prices => prices;
        public IQueryable<WatchlistEntry> Watchlist => watchlist;
        public IQueryable<Holding> Holdings => holdings;
        public IQueryable<InstitutionalFlow> InstitutionalFlows => flows;
        public IReadOnlyList<PositionValuation> Positions => positions;

        public ValueTask DisposeAsync() => db?.DisposeAsync() ?? ValueTask.CompletedTask;
    }
}
