namespace TwStock.UI;

public static class BuildInfo
{
    /// <summary>True in Debug builds. The component catalog exists only when this is true (REQ-CMP-5).</summary>
    /// <remarks>A property, not a const, so code guarded by it does not raise CS0162 in Release.</remarks>
    public static bool IsDebug { get; } =
#if DEBUG
        true;
#else
        false;
#endif
}
