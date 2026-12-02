using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwStock.Infrastructure.Http;
using TwStock.Infrastructure.Persistence;
using TwStock.Infrastructure.Providers;
using TwStock.Query;
using TwStock.UI;
using TwStock.UI.Localization;

namespace TwStock.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddWindowsFormsBlazorWebView();
#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif
        builder.Services.AddTwStockUi();
        builder.Services.AddTwStockStorage();
        builder.Services.AddTwStockHttp();
        builder.Services.AddTwStockProviders();
        builder.Services.AddSingleton(sp => new QueryEngine(sp.GetRequiredService<TwStock.Core.Abstractions.IQueryDataSourceFactory>()));
        builder.Services.AddSingleton(sp => new QueryLibrary(sp.GetRequiredService<TwStock.Core.Abstractions.IQueryRepository>()));
        builder.Services.AddSingleton<TwStock.UI.Files.IFileDialogService, WinFormsFileDialogService>();
        builder.Services.AddSingleton<MainForm>();

        using var host = builder.Build();

        // Creating CultureState applies zh-TW as the default culture before any UI is built (REQ-L10N-1).
        _ = host.Services.GetRequiredService<CultureState>();
        LogMissingResourceKeys(host.Services);

        if (!DatabaseStartup.Run(host.Services))
        {
            return;
        }

        ApplySavedSettings(host.Services);
        host.Start();
        try
        {
            Application.Run(host.Services.GetRequiredService<MainForm>());
        }
        finally
        {
            host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// Loads the saved settings and applies the language (REQ-UI-5). Later language changes, including the header
    /// switcher, are saved back; the other settings are read from <see cref="TwStock.Core.Services.AppSettings"/> when used.
    /// </summary>
    private static void ApplySavedSettings(IServiceProvider services)
    {
        var settings = services.GetRequiredService<TwStock.Core.Services.AppSettings>();
        var culture = services.GetRequiredService<CultureState>();
        settings.LoadAsync().GetAwaiter().GetResult();
        try
        {
            culture.Set(settings.Current.Language);
        }
        catch (ArgumentOutOfRangeException)
        {
            // An unsupported stored language keeps the default.
        }
        culture.Changed += () => _ = settings.SaveAsync(settings.Current with { Language = culture.Current.Name });
    }

    /// <summary>Missing keys fall back to en-US automatically; log them so they get translated (REQ-L10N-9).</summary>
    private static void LogMissingResourceKeys(IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("TwStock.Localization");
        foreach (var culture in CultureState.Supported.Where(c => c.Name != "en-US"))
        {
            foreach (var key in ResourceKeyAudit.MissingKeys(culture))
            {
                logger.LogWarning("Resource key {Key} is missing for {Culture}; falling back to en-US.", key, culture.Name);
            }
        }
    }
}
