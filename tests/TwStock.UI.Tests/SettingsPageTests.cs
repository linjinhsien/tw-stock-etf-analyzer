using Microsoft.Extensions.DependencyInjection;
using TwStock.Core.Services;
using TwStock.UI.Localization;
using TwStock.UI.Pages;

namespace TwStock.UI.Tests;

/// <summary>Settings page: changes are saved and applied at once; backup reports success or the cause (REQ-UI-5, REQ-STO-7, REQ-STO-8).</summary>
public sealed class SettingsPageTests : BunitContext
{
    private readonly FakeSettingsRepository _repo = new();
    private readonly FakeBackup _backup = new();
    private readonly AppSettings _settings;

    public SettingsPageTests()
    {
        _settings = new AppSettings(_repo);
        Services.AddTwStockUi();
        Services.AddSingleton(_settings);
        Services.AddSingleton<TwStock.Core.Abstractions.IDatabaseBackup>(_backup);
        Services.GetRequiredService<CultureState>().Set("en-US");
        _settings.SaveAsync(_settings.Current with { Language = "en-US" }).GetAwaiter().GetResult();
        _repo.Values.Clear();
    }

    /// <req>REQ-UI-5</req>
    /// <req>REQ-UI-1</req>
    [Fact]
    public async Task REQ_UI_5_refresh_interval_is_saved_and_applied_immediately()
    {
        var cut = Render<Settings>();
        await cut.Find("#setting-refresh").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "45" });

        Assert.Equal(45, _settings.Current.RefreshIntervalSeconds);
        Assert.Equal("45", _repo.Values[AppSettings.RefreshIntervalKey]);
        Assert.Contains("already in effect", cut.Find("[data-testid=settings-saved]").TextContent);
    }

    /// <req>REQ-UI-5</req>
    [Fact]
    public async Task REQ_UI_5_nav_threshold_is_saved_and_applied_immediately()
    {
        var cut = Render<Settings>();
        await cut.Find("#setting-nav").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "2.5" });

        Assert.Equal(2.5m, _settings.Current.NavThresholdPercent);
        Assert.Equal("2.5", _repo.Values[AppSettings.NavThresholdKey]);
    }

    /// <req>REQ-UI-5</req>
    [Fact]
    public async Task REQ_UI_5_throttle_is_saved_and_applied_immediately()
    {
        // The throttle reads AppSettings on every request; that effect is tested in TwStock.Infrastructure.Tests.SettingsTests.
        var cut = Render<Settings>();
        await cut.Find("#setting-throttle").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "0.5" });

        Assert.Equal(0.5m, _settings.Current.ThrottleSeconds);
        Assert.Equal("0.5", _repo.Values[AppSettings.ThrottleKey]);
    }

    /// <req>REQ-UI-5</req>
    /// <req>REQ-L10N-3</req>
    [Fact]
    public async Task REQ_UI_5_language_change_switches_the_culture_and_is_saved_without_a_restart()
    {
        var cut = Render<Settings>();
        await cut.Find("select").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "zh-TW" });

        Assert.Equal("zh-TW", Services.GetRequiredService<CultureState>().Current.Name);
        Assert.Equal("zh-TW", _repo.Values[AppSettings.LanguageKey]);
    }

    /// <req>REQ-UI-5</req>
    [Fact]
    public async Task REQ_UI_5_an_out_of_range_value_is_refused_and_the_old_setting_kept()
    {
        var cut = Render<Settings>();
        await cut.Find("#setting-refresh").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1" });

        Assert.Equal(15, _settings.Current.RefreshIntervalSeconds);
        Assert.Empty(_repo.Values);
        Assert.Contains("out of range", cut.Find("[data-testid=settings-error]").TextContent);
    }

    /// <req>REQ-STO-7</req>
    [Fact]
    public async Task REQ_STO_7_pressing_backup_copies_the_database_to_the_chosen_path()
    {
        var cut = Render<Settings>();
        await cut.Find("#backup-target").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = @"D:\backup\my.db" });
        await cut.FindAll("button.action-btn").Single().ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        Assert.Equal([@"D:\backup\my.db"], _backup.Targets);
        Assert.Contains(@"D:\backup\my.db", cut.Find("[data-testid=backup-done]").TextContent);
    }

    /// <req>REQ-STO-8</req>
    [Fact]
    public async Task REQ_STO_8_a_failed_backup_shows_the_cause()
    {
        _backup.Failure = new IOException("database disk image is malformed");
        var cut = Render<Settings>();
        await cut.FindAll("button.action-btn").Single().ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        Assert.Contains("database disk image is malformed", cut.Find("[data-testid=backup-error]").TextContent);
    }
}