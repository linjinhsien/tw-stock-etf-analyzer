using TwStock.Core.Models;

namespace TwStock.Core.Instruments;

/// <summary>Search suggestions for the analysis page (REQ-INS-10).</summary>
public static class InstrumentSearch
{
    /// <summary>
    /// Instruments whose code starts with the query first, then those whose name contains it, each ordered by code.
    /// A blank query gives no suggestions. Each suggestion carries its <see cref="Instrument.Market"/>, so the market needs no user input.
    /// </summary>
    public static IReadOnlyList<Instrument> Suggest(IReadOnlyList<Instrument> instruments, string? query, int max = 8)
    {
        ArgumentNullException.ThrowIfNull(instruments);
        if (string.IsNullOrWhiteSpace(query) || max < 1)
        {
            return [];
        }

        var code = InstrumentClassifier.Normalize(query);
        var byCode = instruments
            .Where(i => i.Code.StartsWith(code, StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => i.Code, StringComparer.Ordinal);
        var byName = instruments
            .Where(i => !i.Code.StartsWith(code, StringComparison.OrdinalIgnoreCase)
                && i.Name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => i.Code, StringComparer.Ordinal);
        return byCode.Concat(byName).Take(max).ToList();
    }
}
