using TwStock.Core.Services;
using TwStock.Infrastructure.Http;

namespace TwStock.Infrastructure.Tests;

/// <summary>Settings persistence and live effect on the request throttle (REQ-UI-5).</summary>
public sealed class SettingsTests
{
    private static readonly HttpPipelineOptions NoDelay = new() { DefaultMinInterval = TimeSpan.Zero, MinIntervalByHost = new Dictionary<string, TimeSpan>() };

    /// <req>REQ-UI-5</req>
    [Fact]
    public async Task REQ_UI_5_saved_settings_are_read_back_by_a_new_instance()
    {
        await using var db = await TestDatabase.InMemoryAsync();
        var first = new AppSettings(db.Get<TwStock.Core.Abstractions.ISettingsRepository>());
        await first.SaveAsync(new AppSettingsValues("en-US", 30, 2.5m, 1.5m));

        var second = new AppSettings(db.Get<TwStock.Core.Abstractions.ISettingsRepository>());
        await second.LoadAsync();

        Assert.Equal(new AppSettingsValues("en-US", 30, 2.5m, 1.5m), second.Current);
    }

    /// <req>REQ-UI-5</req>
    [Fact]
    public async Task REQ_UI_5_an_out_of_range_value_is_rejected_and_nothing_is_stored()
    {
        await using var db = await TestDatabase.InMemoryAsync();
        var settings = new AppSettings(db.Get<TwStock.Core.Abstractions.ISettingsRepository>());

        await Assert.ThrowsAsync<ArgumentException>(() => settings.SaveAsync(settings.Current with { RefreshIntervalSeconds = 1 }));

        Assert.Equal(new AppSettingsValues(), settings.Current);
        Assert.Null(await db.Get<TwStock.Core.Abstractions.ISettingsRepository>().GetAsync(AppSettings.RefreshIntervalKey));
    }

    /// <req>REQ-UI-5</req>
    /// <req>REQ-DAT-7</req>
    [Fact]
    public async Task REQ_UI_5_changing_the_throttle_setting_applies_to_the_next_request_without_a_restart()
    {
        await using var db = await TestDatabase.InMemoryAsync();
        var settings = new AppSettings(db.Get<TwStock.Core.Abstractions.ISettingsRepository>());
        var throttle = new HostThrottle(NoDelay, TimeProvider.System, settings);

        await throttle.WaitTurnAsync("openapi.twse.com.tw", CancellationToken.None);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await throttle.WaitTurnAsync("openapi.twse.com.tw", CancellationToken.None);
        Assert.True(sw.ElapsedMilliseconds < 200, "No spacing expected before the setting changes.");

        await settings.SaveAsync(settings.Current with { ThrottleSeconds = 0.5m });
        sw.Restart();
        await throttle.WaitTurnAsync("openapi.twse.com.tw", CancellationToken.None);
        Assert.True(sw.ElapsedMilliseconds >= 400, $"Waited {sw.ElapsedMilliseconds} ms");
    }
}