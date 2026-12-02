using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Abstractions;

namespace TwStock.Infrastructure.Persistence;

public static class StorageServiceCollectionExtensions
{
    /// <summary>Registers the SQLite database and all repositories (REQ-STO-1, REQ-STO-2).</summary>
    /// <param name="configureDb">Overrides the provider setup, e.g. a shared in-memory connection in tests.</param>
    public static IServiceCollection AddTwStockStorage(
        this IServiceCollection services,
        DatabaseOptions? options = null,
        Action<DbContextOptionsBuilder>? configureDb = null)
    {
        services.AddSingleton(options ?? DatabaseOptions.Default);
        services.AddDbContextFactory<AppDbContext>((sp, o) =>
        {
            if (configureDb is not null)
            {
                configureDb(o);
            }
            else
            {
                o.UseSqlite(sp.GetRequiredService<DatabaseOptions>().ConnectionString);
            }
        });
        services.AddSingleton<DatabaseManager>();
        services.AddSingleton<IDatabaseBackup>(sp => sp.GetRequiredService<DatabaseManager>());
        services.AddSingleton<IInstrumentRepository, InstrumentRepository>();
        services.AddSingleton<IPriceRepository, PriceRepository>();
        services.AddSingleton<IValuationRepository, ValuationRepository>();
        services.AddSingleton<IInstitutionalRepository, InstitutionalRepository>();
        services.AddSingleton<IEtfNavRepository, EtfNavRepository>();
        services.AddSingleton<IPortfolioRepository, PortfolioRepository>();
        services.AddSingleton<IWatchlistRepository, WatchlistRepository>();
        services.AddSingleton<IQueryRepository, QueryRepository>();
        services.AddSingleton<ISettingsRepository, SettingsRepository>();
        services.AddSingleton<IFetchLogRepository, FetchLogRepository>();
        services.AddSingleton<TwStock.Core.Services.AppSettings>();
        return services;
    }
}

/// <summary>Used only by <c>dotnet ef migrations</c> at design time.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=design-time.db").Options);
}
