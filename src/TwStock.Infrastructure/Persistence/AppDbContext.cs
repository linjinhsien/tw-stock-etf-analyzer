using Microsoft.EntityFrameworkCore;
using TwStock.Core.Models;

namespace TwStock.Infrastructure.Persistence;

/// <summary>
/// Local SQLite database (REQ-STO-1). Core records are mapped directly with the Fluent API, so Core needs no EF attributes
/// and query-console LINQ over these sets can be translated to SQL (REQ-STO-5).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Instrument> Instruments => Set<Instrument>();
    public DbSet<DailyPrice> DailyPrices => Set<DailyPrice>();
    public DbSet<StockValuation> Valuations => Set<StockValuation>();
    public DbSet<InstitutionalFlow> InstitutionalFlows => Set<InstitutionalFlow>();
    public DbSet<EtfNav> EtfNavs => Set<EtfNav>();
    public DbSet<Holding> Holdings => Set<Holding>();
    public DbSet<AssetHistoryPoint> AssetHistory => Set<AssetHistoryPoint>();
    public DbSet<WatchlistEntry> Watchlist => Set<WatchlistEntry>();
    public DbSet<SavedQuery> SavedQueries => Set<SavedQuery>();
    public DbSet<SettingEntity> Settings => Set<SettingEntity>();
    public DbSet<FetchLogEntity> FetchLog => Set<FetchLogEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // SQLite has no decimal type. Stored as TEXT, EF cannot compare or sort decimals in SQL, so
        // "where PEratio < 30 orderby DividendYield" would not translate. REAL keeps 15+ significant digits,
        // which is enough for prices, ratios and amounts in this app.
        builder.Properties<decimal>().HaveConversion<double>();
        builder.Properties<decimal?>().HaveConversion<double?>();
        builder.Properties<Market>().HaveConversion<string>().HaveMaxLength(8);
        builder.Properties<InstrumentType>().HaveConversion<string>().HaveMaxLength(8);
        builder.Properties<HoldingSource>().HaveConversion<string>().HaveMaxLength(8);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Instrument>(e =>
        {
            e.ToTable("Instruments");
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(10);
            e.HasIndex(x => x.Type);
        });

        b.Entity<DailyPrice>(e =>
        {
            e.ToTable("DailyPrices");
            e.HasKey(x => new { x.Code, x.Date });
            e.Property(x => x.Code).HasMaxLength(10);
            e.Property(x => x.Source).HasMaxLength(32);
            e.HasIndex(x => x.Date);
        });

        b.Entity<StockValuation>(e =>
        {
            e.ToTable("Valuations");
            e.HasKey(x => new { x.Date, x.Code });
            e.Property(x => x.Code).HasMaxLength(10);
        });

        b.Entity<InstitutionalFlow>(e =>
        {
            e.ToTable("InstitutionalFlows");
            e.HasKey(x => new { x.Code, x.Date });
            e.Property(x => x.Code).HasMaxLength(10);
        });

        b.Entity<EtfNav>(e =>
        {
            e.ToTable("EtfNavs");
            e.HasKey(x => new { x.Code, x.Time });
            e.Property(x => x.Code).HasMaxLength(10);
        });

        b.Entity<Holding>(e =>
        {
            e.ToTable("Holdings");
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(10);
        });

        b.Entity<AssetHistoryPoint>(e =>
        {
            e.ToTable("AssetHistory");
            e.HasKey(x => x.Date);
        });

        b.Entity<WatchlistEntry>(e =>
        {
            e.ToTable("Watchlist");
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(10);
        });

        b.Entity<SavedQuery>(e =>
        {
            e.ToTable("SavedQueries");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.Name).HasMaxLength(200);
        });

        b.Entity<SettingEntity>(e =>
        {
            e.ToTable("Settings");
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(100);
        });

        b.Entity<FetchLogEntity>(e =>
        {
            e.ToTable("FetchLog");
            e.HasKey(x => new { x.Provider, x.Key });
            e.Property(x => x.Provider).HasMaxLength(64);
            e.Property(x => x.Key).HasMaxLength(64);
        });
    }
}

public sealed class SettingEntity
{
    public required string Key { get; set; }

    public required string Value { get; set; }
}

public sealed class FetchLogEntity
{
    public required string Provider { get; set; }

    public required string Key { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
