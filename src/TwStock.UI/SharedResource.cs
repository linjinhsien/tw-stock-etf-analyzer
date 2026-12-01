namespace TwStock.UI;

/// <summary>
/// Marker type for the shared UI string resources in <c>Resources/SharedResource*.resx</c>.
/// The neutral file holds en-US text; <c>SharedResource.zh-TW.resx</c> holds Traditional Chinese (REQ-L10N-1, REQ-L10N-2).
/// </summary>
public sealed class SharedResource
{
    /// <summary>Manifest name of the resources, used by tests and the startup key audit.</summary>
    public const string BaseName = "TwStock.UI.Resources.SharedResource";

    private SharedResource() { }
}
