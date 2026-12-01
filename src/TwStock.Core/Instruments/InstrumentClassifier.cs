using System.Text.RegularExpressions;
using TwStock.Core.Models;

namespace TwStock.Core.Instruments;

/// <summary>Stock/ETF classification and code normalization (REQ-INS-3, REQ-PF-2).</summary>
public static partial class InstrumentClassifier
{
    /// <summary>
    /// ETF when the code starts with "00" (0050, 006208, 00679B, 00400A) or when the exchange security-type
    /// field mentions ETF (REQ-INS-3). Everything else is a stock.
    /// </summary>
    public static InstrumentType Classify(string code, string? securityType = null)
    {
        ArgumentNullException.ThrowIfNull(code);

        var normalized = Normalize(code);
        var isEtf = normalized.StartsWith("00", StringComparison.Ordinal)
            || (securityType?.Contains("ETF", StringComparison.OrdinalIgnoreCase) ?? false);

        return isEtf ? InstrumentType.Etf : InstrumentType.Stock;
    }

    /// <summary>Trims whitespace (including tabs from spreadsheets) and upper-cases letter suffixes. Never strips zeros.</summary>
    public static string Normalize(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return code.Trim().ToUpperInvariant();
    }

    /// <summary>4 to 6 digits plus an optional letter suffix: 2330, 0056, 00679B, 00400A, 009819, 006208.</summary>
    public static bool IsValidCode(string? code) => code is not null && CodePattern().IsMatch(Normalize(code));

    [GeneratedRegex("^[0-9]{4,6}[A-Z]?$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
