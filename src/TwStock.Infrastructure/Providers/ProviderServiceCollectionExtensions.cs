using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TwStock.Core.Abstractions;

namespace TwStock.Infrastructure.Providers;

public static class ProviderServiceCollectionExtensions
{
    /// <summary>Registers the list and snapshot providers (T-12) and the daily reference-data updater. Requires AddTwStockHttp and AddTwStockStorage.</summary>
    public static IServiceCollection AddTwStockProviders(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IInstrumentListProvider, IsinListProvider>();
        services.AddSingleton<IValuationProvider, TwseBwibbuProvider>();
        services.AddSingleton<IDailyQuoteSnapshotProvider, TwseStockDayAllProvider>();
        services.AddSingleton<IDailyQuoteSnapshotProvider, TpexMainboardQuotesProvider>();
        services.AddSingleton<IHolidayProvider, TwseHolidayProvider>();
        services.AddSingleton<ReferenceDataUpdater>();
        return services;
    }
}
