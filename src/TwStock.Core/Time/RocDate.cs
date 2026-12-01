using System.Globalization;

namespace TwStock.Core.Time;

/// <summary>
/// Converts Republic of China (民國) dates used by TWSE and TPEx to and from <see cref="DateOnly"/> (REQ-DAT-6).
/// ROC year = Gregorian year − 1911. Example: <c>1151130</c> and <c>115/11/30</c> are 2026-11-30.
/// </summary>
public static class RocDate
{
    public const int YearOffset = 1911;

    private static readonly char[] Separators = ['/', '-', '.'];

    /// <summary>
    /// Accepts compact <c>yyyMMdd</c> or <c>yyMMdd</c> (e.g. <c>1151130</c>, <c>991231</c>)
    /// and separated <c>y/M/d</c> with '/', '-' or '.' (e.g. <c>115/11/02</c>, <c>99-1-5</c>).
    /// </summary>
    public static bool TryParse(string? text, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var s = text.Trim();
        int year, month, day;

        if (s.IndexOfAny(Separators) >= 0)
        {
            var parts = s.Split(Separators);
            if (parts.Length != 3
                || !TryInt(parts[0], out year)
                || !TryInt(parts[1], out month)
                || !TryInt(parts[2], out day))
            {
                return false;
            }
        }
        else
        {
            if (s.Length is not (6 or 7) || !s.All(char.IsAsciiDigit))
            {
                return false;
            }

            var yearLength = s.Length - 4;
            year = int.Parse(s.AsSpan(0, yearLength), CultureInfo.InvariantCulture);
            month = int.Parse(s.AsSpan(yearLength, 2), CultureInfo.InvariantCulture);
            day = int.Parse(s.AsSpan(yearLength + 2, 2), CultureInfo.InvariantCulture);
        }

        return TryCreate(year, month, day, out date);
    }

    public static DateOnly Parse(string text) =>
        TryParse(text, out var date) ? date : throw new FormatException($"'{text}' is not a valid ROC date.");

    /// <summary>Formats as <c>yyy/MM/dd</c>, e.g. 2026-11-30 → <c>115/11/30</c>.</summary>
    public static string ToRocString(DateOnly date, char separator = '/') =>
        string.Create(CultureInfo.InvariantCulture, $"{RocYear(date)}{separator}{date.Month:00}{separator}{date.Day:00}");

    /// <summary>Formats as compact <c>yyyMMdd</c>, e.g. 2026-11-30 → <c>1151130</c>.</summary>
    public static string ToCompactRocString(DateOnly date) =>
        string.Create(CultureInfo.InvariantCulture, $"{RocYear(date)}{date.Month:00}{date.Day:00}");

    public static int RocYear(DateOnly date) =>
        date.Year > YearOffset ? date.Year - YearOffset : throw new ArgumentOutOfRangeException(nameof(date), date, "Date is before ROC year 1.");

    private static bool TryCreate(int rocYear, int month, int day, out DateOnly date)
    {
        date = default;
        if (rocYear < 1 || month is < 1 or > 12 || day < 1)
        {
            return false;
        }

        var year = rocYear + YearOffset;
        if (day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        date = new DateOnly(year, month, day);
        return true;
    }

    private static bool TryInt(string s, out int value) =>
        int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
