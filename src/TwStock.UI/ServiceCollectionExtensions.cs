using Microsoft.Extensions.DependencyInjection;
using TwStock.UI.Localization;

namespace TwStock.UI;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the services the TwStock.UI components need.</summary>
    public static IServiceCollection AddTwStockUi(this IServiceCollection services)
    {
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        services.AddSingleton<CultureState>();
        services.AddTransient<Reports.ReportFormatter>();
        return services;
    }
}
