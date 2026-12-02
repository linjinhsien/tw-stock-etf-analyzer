namespace TwStock.UI.Files;

/// <summary>A file the user picked for opening. <see cref="Content"/> is read by the host, capped at one byte over the requested limit.</summary>
public sealed record PickedFile(string Name, byte[] Content);

/// <summary>
/// Saves and opens files through native dialogs on the host side. The Blazor WebView has no HTTP server (REQ-SEC-1),
/// so the WinForms host implements this with SaveFileDialog and OpenFileDialog; tests use a fake.
/// </summary>
public interface IFileDialogService
{
    /// <summary>Asks where to save; returns false when the user cancels.</summary>
    Task<bool> SaveAsync(string suggestedName, string filterName, string extension, byte[] content, CancellationToken ct = default);

    /// <summary>Asks which file to open; returns null when the user cancels. At most <paramref name="maxBytes"/> + 1 bytes are read.</summary>
    Task<PickedFile?> OpenAsync(string filterName, IReadOnlyList<string> extensions, int maxBytes, CancellationToken ct = default);
}
