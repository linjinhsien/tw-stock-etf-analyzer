using System.Globalization;
using TwStock.Core.Abstractions;

namespace TwStock.Core.Services;

/// <summary>The user-changeable settings (REQ-UI-5).</summary>
/// <param name="Language">UI culture name, e.g. zh-TW or en-US.</param>
/// <param name="RefreshIntervalSeconds">Seconds between live quote refreshes.</param>
/// <param name="NavThresholdPercent">ETF premium/discount percentage that triggers an alert.</param>
/// <param name="ThrottleSeconds">Minimum seconds between requests to one host; 0 keeps each host's built-in interval.</param>
public sealed record AppSettingsValues(
    string Language = "zh-TW",
    int RefreshIntervalSeconds = 15,
    decimal NavThresholdPercent = 1m,
    decimal ThrottleSeconds = 0m)
{
    public const int MinRefreshSeconds = 5;
    public const int MaxRefreshSeconds = 3600;
    public const decimal MaxNavThresholdPercent = 100m;
    public const decimal MaxThrottleSeconds = 60m;

    /// <summary>The names of the invalid fields, empty when every value is in range.</summary>
    public IReadOnlyList<string> Validate()
    {
        var bad = new List<string>();
        if (string.IsNullOrWhiteSpace(Language))
        {
            bad.Add(nameof(Language));
        }
        if (RefreshIntervalSeconds is < MinRefreshSeconds or > MaxRefreshSeconds)
        {
            bad.Add(nameof(RefreshIntervalSeconds));
        }
        if (NavThresholdPercent is <= 0m or > MaxNavThresholdPercent)
        {
            bad.Add(nameof(NavThresholdPercent));
        }
        if (ThrottleSeconds is < 0m or > MaxThrottleSeconds)
        {
            bad.Add(nameof(ThrottleSeconds));
        }
        return bad;
    }
}

/// <summary>
/// Holds the current settings, persists changes through <see cref="ISettingsRepository"/> and raises <see cref="Changed"/>
/// so consumers (language, refresh loop, throttle) apply them without a restart (REQ-UI-5, design §6).
/// </summary>
public sealed class AppSettings(ISettingsRepository repository)
{
    public const string LanguageKey = "Language";
    public const string RefreshIntervalKey = "RefreshIntervalSeconds";
    public const string NavThresholdKey = "NavThresholdPercent";
    public const string ThrottleKey = "ThrottleSeconds";

    private volatile AppSettingsValues _current = new();

    public AppSettingsValues Current => _current;

    /// <summary>Raised after a save changed at least one value.</summary>
    public event Action? Changed;

    /// <summary>Reads stored values; a missing or unreadable value keeps its default.</summary>
    public async Task LoadAsync(CancellationToken ct = default)
    {
        var all = await repository.GetAllAsync(ct);
        var d = new AppSettingsValues();
        var loaded = d with
        {
            Language = all.TryGetValue(LanguageKey, out var l) && !string.IsNullOrWhiteSpace(l) ? l : d.Language,
            RefreshIntervalSeconds = all.TryGetValue(RefreshIntervalKey, out var r)
                && int.TryParse(r, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ri) ? ri : d.RefreshIntervalSeconds,
            NavThresholdPercent = all.TryGetValue(NavThresholdKey, out var n)
                && decimal.TryParse(n, NumberStyles.Number, CultureInfo.InvariantCulture, out var nv) ? nv : d.NavThresholdPercent,
            ThrottleSeconds = all.TryGetValue(ThrottleKey, out var t)
                && decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var tv) ? tv : d.ThrottleSeconds,
        };
        _current = loaded.Validate().Count == 0 ? loaded : d with { Language = loaded.Language };
        Changed?.Invoke();
    }

    /// <summary>Validates, stores the changed values and applies them immediately.</summary>
    /// <exception cref="ArgumentException">A value is out of range; nothing is stored.</exception>
    public async Task SaveAsync(AppSettingsValues values, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        var bad = values.Validate();
        if (bad.Count > 0)
        {
            throw new ArgumentException("Invalid settings: " + string.Join(", ", bad), nameof(values));
        }
        var old = _current;
        if (values.Language != old.Language)
        {
            await repository.SetAsync(LanguageKey, values.Language, ct);
        }
        if (values.RefreshIntervalSeconds != old.RefreshIntervalSeconds)
        {
            await repository.SetAsync(RefreshIntervalKey, values.RefreshIntervalSeconds.ToString(CultureInfo.InvariantCulture), ct);
        }
        if (values.NavThresholdPercent != old.NavThresholdPercent)
        {
            await repository.SetAsync(NavThresholdKey, values.NavThresholdPercent.ToString(CultureInfo.InvariantCulture), ct);
        }
        if (values.ThrottleSeconds != old.ThrottleSeconds)
        {
            await repository.SetAsync(ThrottleKey, values.ThrottleSeconds.ToString(CultureInfo.InvariantCulture), ct);
        }
        if (values != old)
        {
            _current = values;
            Changed?.Invoke();
        }
    }
}
