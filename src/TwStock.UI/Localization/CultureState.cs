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

    /// <summary>Sets the culture for the calling thread and as the default for new threads (REQ-L10N-4).</summary>
    private static void Apply(CultureInfo culture)
    {
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
