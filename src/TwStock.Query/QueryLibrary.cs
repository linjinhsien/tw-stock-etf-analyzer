using System.Text;
using System.Text.RegularExpressions;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
namespace TwStock.Query;

/// <summary>
/// Saving, opening and exchanging queries (REQ-QRY-11). Queries live in the local database through <see cref="IQueryRepository"/>;
/// <c>.linq</c>-style files are a small XML header followed by a blank line and the query text, like LINQPad's.
/// </summary>
public sealed partial class QueryLibrary(IQueryRepository repository, TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public Task<IReadOnlyList<SavedQuery>> ListAsync(CancellationToken ct = default) => repository.GetAllAsync(ct);

    /// <summary>Opening a saved query returns its stored text for the editor, or null when it no longer exists.</summary>
    public Task<SavedQuery?> OpenAsync(int id, CancellationToken ct = default) => repository.GetAsync(id, ct);

    /// <summary>Saves under <paramref name="id"/> (update) or as a new query when it is 0.</summary>
    public Task<SavedQuery> SaveAsync(string name, string text, int id = 0, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(text);
        return repository.SaveAsync(new SavedQuery(id, name.Trim(), text, _clock.GetUtcNow().UtcDateTime), ct);
    }

    public Task<bool> DeleteAsync(int id, CancellationToken ct = default) => repository.DeleteAsync(id, ct);

    /// <summary>Text of a .linq-style file for the query. The name is kept in the header.</summary>
    public static string ToLinq(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(text);
        var kind = LooksLikeStatements(text) ? "Statements" : "Expression";
        var header = $"<Query Kind=\"{kind}\">\n  <Name>{System.Security.SecurityElement.Escape(name)}</Name>\n</Query>\n\n";
        return header + text;
    }

    /// <summary>
    /// Reads a .linq-style file. A file without a header is taken as plain query text, so the user can import any text file.
    /// Returns the name from the header (null when absent) and the query text.
    /// </summary>
    public static (string? Name, string Text) FromLinq(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var s = content.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal);
        var m = HeaderPattern().Match(s);
        if (!m.Success)
        {
            return (null, s);
        }
        var name = NamePattern().Match(m.Groups["body"].Value);
        var text = s[m.Length..].TrimStart('\n');
        return (name.Success ? System.Net.WebUtility.HtmlDecode(name.Groups[1].Value).Trim() : null, text);
    }

    /// <summary>Largest import file accepted (REQ-SEC-4).</summary>
    public const int MaxImportBytes = 1024 * 1024;

    /// <summary>
    /// Checks a file chosen for import: extension <c>.linq</c> or <c>.txt</c>, at most <see cref="MaxImportBytes"/>, valid UTF-8.
    /// Returns the name (from the header, else the file name) and the query text, or an error code that maps to a UI message.
    /// </summary>
    public static QueryImport ParseImport(string fileName, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);
        var ext = Path.GetExtension(fileName);
        if (!ext.Equals(".linq", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".txt", StringComparison.OrdinalIgnoreCase))
        {
            return new QueryImport(null, "", QueryImportError.BadExtension);
        }
        if (content.Length > MaxImportBytes)
        {
            return new QueryImport(null, "", QueryImportError.TooLarge);
        }
        string raw;
        try
        {
            raw = new UTF8Encoding(false, true).GetString(content);
        }
        catch (ArgumentException)
        {
            return new QueryImport(null, "", QueryImportError.NotUtf8);
        }
        var (name, text) = FromLinq(raw);
        return new QueryImport(string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(fileName) : name, text, null);
    }

    /// <summary>Bytes of a UTF-8 (BOM-less) .linq file for the query.</summary>
    public static byte[] ToLinqBytes(string name, string text) => new UTF8Encoding(false).GetBytes(ToLinq(name, text));

    /// <summary>Writes the query as a UTF-8 (BOM-less) .linq file.</summary>
    public static Task ExportFileAsync(string path, string name, string text, CancellationToken ct = default) =>
        File.WriteAllTextAsync(path, ToLinq(name, text), new UTF8Encoding(false), ct);

    /// <summary>Reads a .linq-style or plain text file and saves it as a new query named after the header or the file.</summary>
    public async Task<SavedQuery> ImportFileAsync(string path, CancellationToken ct = default)
    {
        var (name, text) = FromLinq(await File.ReadAllTextAsync(path, Encoding.UTF8, ct).ConfigureAwait(false));
        return await SaveAsync(string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(path) : name, text, 0, ct).ConfigureAwait(false);
    }

    private static bool LooksLikeStatements(string text) => text.Contains(';', StringComparison.Ordinal) && !text.TrimStart().StartsWith("from ", StringComparison.Ordinal);

    [GeneratedRegex(@"\A\s*<Query\b[^>]*>(?<body>.*?)</Query>[ \t]*\n?", RegexOptions.Singleline)]
    private static partial Regex HeaderPattern();

    [GeneratedRegex(@"<Name>(.*?)</Name>", RegexOptions.Singleline)]
    private static partial Regex NamePattern();
}
