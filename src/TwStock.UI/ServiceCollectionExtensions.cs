using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TwStock.UI.Localization;

namespace TwStock.UI;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the services the TwStock.UI components need.</summary>
    public static IServiceCollection AddTwStockUi(this IServiceCollection services)
    {
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<CultureState>();
        services.AddTransient<Reports.ReportFormatter>();
        return services;
    }
}
