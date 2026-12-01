using System.Globalization;

namespace TwStock.UI.Localization;

/// <summary>
/// Holds the current UI language and notifies the UI when it changes, so text updates without a restart (REQ-L10N-3).
/// zh-TW is the default; en-US is the secondary language (REQ-L10N-1).
/// </summary>
public sealed class CultureState
{
    public const string DefaultCultureName = "zh-TW";

    public static IReadOnlyList<CultureInfo> Supported { get; } =
    [
        CultureInfo.GetCultureInfo("zh-TW"),
        CultureInfo.GetCultureInfo("en-US"),
    ];

    public CultureState()
    {
        Current = CultureInfo.GetCultureInfo(DefaultCultureName);
        Apply(Current);
    }

    public CultureInfo Current { get; private set; }

    /// <summary>Raised after the culture has been applied.</summary>
    public event Action? Changed;

    public void Set(string cultureName)
    {
        var culture = Supported.FirstOrDefault(c => c.Name.Equals(cultureName, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentOutOfRangeException(nameof(cultureName), cultureName, "Unsupported culture.");

        if (culture.Name == Current.Name)
        {
            return;
        }

        Current = culture;
        Apply(culture);
        Changed?.Invoke();
    }

    /// <summary>
    /// Sets the process-wide default culture, which every thread without an explicit culture uses (REQ-L10N-4).
    /// </summary>
    /// <remarks>
    /// Deliberately does not set <see cref="CultureInfo.CurrentCulture"/>/<see cref="CultureInfo.CurrentUICulture"/>.
    /// Those are stored per async context; WinForms runs click handlers under ExecutionContext.Run, which rolls them
    /// back when the handler returns, so the next render showed the old language. An explicit value set at startup
    /// would also pin every later context, including new threads, to that language.
    /// </remarks>
    private static void Apply(CultureInfo culture)
    {
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
