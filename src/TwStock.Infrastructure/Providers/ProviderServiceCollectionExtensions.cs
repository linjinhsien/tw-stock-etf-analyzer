using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TwStock.Core.Abstractions;
using TwStock.Core.Services;

namespace TwStock.Infrastructure.Providers;

public static class ProviderServiceCollectionExtensions
{
    /// <summary>Registers list, snapshot and price-history providers (T-12, T-13), the daily reference-data updater and the price-history service. Requires AddTwStockHttp and AddTwStockStorage.</summary>
    public static IServiceCollection AddTwStockProviders(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IInstrumentListProvider, IsinListProvider>();
        services.AddSingleton<IValuationProvider, TwseBwibbuProvider>();
        services.AddSingleton<IDailyQuoteSnapshotProvider, TwseStockDayAllProvider>();
        services.AddSingleton<IDailyQuoteSnapshotProvider, TpexMainboardQuotesProvider>();
        services.AddSingleton<IHolidayProvider, TwseHolidayProvider>();
        services.AddSingleton<ReferenceDataUpdater>();
        services.AddSingleton<IHolidayCalendar>(sp => sp.GetRequiredService<ReferenceDataUpdater>());

        // Price history (T-13): exchange sources first, Yahoo as fallback.
        services.AddSingleton<IPriceHistoryProvider, TwseStockDayProvider>();
        services.AddSingleton<IPriceHistoryProvider, TpexTradingStockProvider>();
        services.AddSingleton<IPriceHistoryProvider, YahooChartProvider>();
        services.AddSingleton<PriceHistoryService>();

        // Realtime quotes, institutional flows and ETF NAV (T-14).
        services.AddSingleton<IRealtimeQuoteProvider, MisRealtimeProvider>();
        services.AddSingleton<IInstitutionalProvider, TwseT86Provider>();
        services.AddSingleton<IInstitutionalProvider, TpexInstitutionalProvider>();
        services.AddSingleton<IEtfNavProvider, MisEtfNavProvider>();
        services.AddSingleton<InstitutionalService>();
        services.AddSingleton<AnalysisService>();
        services.AddSingleton<IAnalysisService>(sp => sp.GetRequiredService<AnalysisService>());

        // Excel import (T-15).
        services.AddSingleton<IHoldingsImporter, Excel.HoldingsWorkbookImporter>();

        // Portfolio valuation, query-console data and the startup refresh.
        services.AddSingleton<QuoteHub>();
        services.AddSingleton<IntradayQuoteUpdater>();
        services.AddSingleton(sp => new PortfolioService(
            sp.GetRequiredService<IPortfolioRepository>(),
            sp.GetRequiredService<IPriceRepository>(),
            sp.GetRequiredService<IInstrumentRepository>(),
            sp.GetRequiredService<IValuationRepository>(),
            sp.GetRequiredService<QuoteHub>()));
        services.AddSingleton<PortfolioManager>();
        services.AddSingleton<IQueryDataSourceFactory, Persistence.EfQueryDataSourceFactory>();
        services.AddSingleton<MarketRefreshService>();
        services.AddSingleton<IMarketDataRefresher>(sp => sp.GetRequiredService<MarketRefreshService>());
        services.AddHostedService(sp => sp.GetRequiredService<MarketRefreshService>());
        return services;
    }
}
