using System.Collections;
using System.Globalization;
using System.Resources;

namespace TwStock.UI.Localization;

/// <summary>
/// Finds resource keys that exist in the neutral (en-US) resources but not in a culture-specific file.
/// At run time the ResourceManager already falls back to en-US for such keys; the app logs this list at startup (REQ-L10N-9).
/// Tests require the list to be empty (REQ-L10N-10).
/// </summary>
public static class ResourceKeyAudit
{
    public static IReadOnlyList<string> MissingKeys(CultureInfo culture)
    {
        var manager = new ResourceManager(SharedResource.BaseName, typeof(SharedResource).Assembly);
        return Compare(ReadKeys(manager, CultureInfo.InvariantCulture), ReadKeys(manager, culture));
    }

    /// <summary>Keys in <paramref name="neutral"/> that are absent from <paramref name="specific"/>, sorted.</summary>
    public static IReadOnlyList<string> Compare(IEnumerable<string> neutral, IEnumerable<string> specific) =>
        neutral.Except(specific, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

    public static IReadOnlySet<string> ReadKeys(ResourceManager manager, CultureInfo culture)
    {
        var set = manager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (set is null)
        {
            return keys;
        }

        foreach (DictionaryEntry entry in set)
        {
            keys.Add((string)entry.Key);
        }

        return keys;
    }
}
