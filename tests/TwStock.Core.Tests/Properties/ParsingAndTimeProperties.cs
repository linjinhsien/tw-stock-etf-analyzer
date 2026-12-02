using System.Globalization;
using FsCheck.Xunit;
using TwStock.Core.Models;
using TwStock.Core.Parsing;
using TwStock.Core.Time;

namespace TwStock.Core.Tests.Properties;

/// <summary>Round-trip and no-throw properties for the parsers that read exchange data.</summary>
public class ParsingAndTimeProperties
{
    /// <req>REQ-DAT-6</req>
    [Property]
    public bool A_roc_date_written_in_either_format_parses_back_to_the_same_date(int raw)
    {
        var date = Generators.RocRangeDate(raw);
        return RocDate.Parse(RocDate.ToCompactRocString(date)) == date
            && RocDate.Parse(RocDate.ToRocString(date)) == date
            && RocDate.Parse(RocDate.ToRocString(date, '-')) == date;
    }

    /// <req>REQ-DAT-6</req>
    [Property]
    public bool RocDate_TryParse_never_throws_for_any_text(string? text)
    {
        _ = RocDate.TryParse(text, out _);
        return true;
    }

    /// <req>REQ-QRY-4</req>
    [Property]
    public bool A_number_with_thousands_separators_parses_to_its_value(long cents)
    {
        var value = (cents % 1_000_000_000_000L) / 100m;
        var text = value.ToString("N2", CultureInfo.InvariantCulture);
        return MarketNumber.ParseDecimal(text) == value;
    }

    /// <req>REQ-QRY-4</req>
    /// <req>REQ-PF-7</req>
    [Property]
    public bool Any_text_with_a_letter_is_a_placeholder_and_parses_to_null(string? text)
    {
        if (text is null || !text.Any(char.IsLetter))
        {
            return true;
        }
        return MarketNumber.ParseDecimal(text) is null && MarketNumber.ParseLong(text) is null;
    }

    /// <req>REQ-QRY-4</req>
    [Property]
    public bool ParseLong_returns_a_value_only_for_whole_numbers(decimal value)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);
        var parsed = MarketNumber.ParseLong(text);
        return value == decimal.Truncate(value)
            ? parsed == (long?)(value is >= long.MinValue and <= long.MaxValue ? (long)value : null)
            : parsed is null;
    }

    /// <req>REQ-PF-4</req>
    [Property]
    public bool Lots_convert_to_shares_at_1000_per_lot(uint lots) =>
        Holding.LotsToShares(lots) == (long)lots * 1000;
}
