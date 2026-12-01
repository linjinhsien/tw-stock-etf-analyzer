using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
namespace TwStock.Query;

/// <summary>Writes a query result as CSV (UTF-8 with BOM) or JSON (REQ-QRY-12).</summary>
public static class ResultExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>CSV bytes that start with the UTF-8 BOM, so Excel shows Chinese text correctly. Rows end with CRLF.</summary>
    public static byte[] ToCsv(QueryResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var text = new StringBuilder();
        var (columns, rows) = Shape(result);
        text.Append(string.Join(',', columns.Select(Cell))).Append("\r\n");
        foreach (var row in rows)
        {
            text.Append(string.Join(',', row.Select(Cell))).Append("\r\n");
        }
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    /// <summary>A JSON array of objects, one per row, keyed by column name. A scalar becomes <c>[{"Value": …}]</c>.</summary>
    public static string ToJson(QueryResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var (columns, rows) = Shape(result);
        var list = rows.Select(row =>
        {
            var o = new Dictionary<string, object?>();
            for (var i = 0; i < columns.Count; i++)
            {
                o[columns[i]] = Json(row[i]);
            }
            return o;
        }).ToList();
        return JsonSerializer.Serialize(list, JsonOptions);
    }

    private static (IReadOnlyList<string> Columns, IReadOnlyList<object?[]> Rows) Shape(QueryResult result) =>
        result.Outcome == QueryOutcome.Scalar ? (result.Columns, [[result.Scalar]]) : (result.Columns, result.Rows);

    private static object? Json(object? v) => v switch
    {
        null => null,
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly t => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
        DateTime d => d.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset d => d.ToString("O", CultureInfo.InvariantCulture),
        Enum e => e.ToString(),
        TimeSpan or Guid => v.ToString(),
        _ when v.GetType().IsPrimitive || v is decimal || v is string => v,
        _ => v.ToString(),
    };

    private static string Cell(object? v)
    {
        var s = v switch
        {
            null => "",
            string str => str,
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly t => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => v.ToString() ?? "",
        };
        // Text that a spreadsheet would run as a formula gets a leading apostrophe. Numbers are left alone.
        if (v is string && s.Length > 0 && s[0] is '=' or '+' or '-' or '@')
        {
            s = "'" + s;
        }
        return s.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? "\"" + s.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : s;
    }
}
