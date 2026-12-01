using System.Globalization;

namespace TwStock.Core.Parsing;

/// <summary>
/// Parses numbers as published by TWSE, TPEx and Excel exports.
/// Thousands separators and a leading '+' are accepted. Blank values and placeholders
/// ("--", "N/A", "#N/A", "除息" and any text with letters) become null (REQ-QRY-4, REQ-PF-7).
/// </summary>
public static class MarketNumber
{
    private const NumberStyles Styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands;

    public static decimal? ParseDecimal(string? text)
    {
        var s = Clean(text);
        return s is not null && decimal.TryParse(s, Styles, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    /// <summary>Whole numbers such as volume or share counts. Values with a fractional part return null.</summary>
    public static long? ParseLong(string? text)
    {
        var d = ParseDecimal(text);
        return d is { } v && v == decimal.Truncate(v) && v is >= long.MinValue and <= long.MaxValue ? (long)v : null;
    }

    private static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var s = text.Trim();

        // Placeholders such as "-", "--", "---" mean "no value".
        if (s.All(c => c == '-'))
        {
            return null;
        }

        // Anything that is not digits, sign, separator or decimal point is a placeholder ("N/A", "#N/A", "X0.00", "除息").
        foreach (var c in s)
        {
            if (!(char.IsAsciiDigit(c) || c is '+' or '-' or ',' or '.'))
            {
                return null;
            }
        }

        return s;
    }
}
