using TwStock.UI.Files;

namespace TwStock.App;

/// <summary>Native save/open dialogs for the Blazor WebView (REQ-SEC-1: no HTTP server, so no browser downloads).</summary>
internal sealed class WinFormsFileDialogService : IFileDialogService
{
    public Task<bool> SaveAsync(string suggestedName, string filterName, string extension, byte[] content, CancellationToken ct = default)
    {
        using var dialog = new SaveFileDialog
        {
            FileName = suggestedName,
            DefaultExt = extension,
            Filter = $"{filterName} (*.{extension})|*.{extension}",
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog() != DialogResult.OK)
        {
            return Task.FromResult(false);
        }
        return WriteAsync(dialog.FileName, content, ct);
    }

    public async Task<PickedFile?> OpenAsync(string filterName, IReadOnlyList<string> extensions, int maxBytes, CancellationToken ct = default)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = $"{filterName}|{string.Join(';', extensions.Select(e => "*." + e))}",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog() != DialogResult.OK)
        {
            return null;
        }
        await using var stream = File.OpenRead(dialog.FileName);
        var buffer = new byte[(int)Math.Min(stream.Length, maxBytes + 1L)];
        await stream.ReadExactlyAsync(buffer, ct);
        return new PickedFile(Path.GetFileName(dialog.FileName), buffer);
    }

    private static async Task<bool> WriteAsync(string path, byte[] content, CancellationToken ct)
    {
        await File.WriteAllBytesAsync(path, content, ct);
        return true;
    }
}
