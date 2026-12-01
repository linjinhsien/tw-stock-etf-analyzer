using System.Globalization;

namespace TwStock.UI.Components;

/// <summary>A column of <see cref="DataGrid{T}"/>: header, value selector, optional formatter and CSS class.</summary>
public sealed record DataGridColumn<T>(string Header, Func<T, object?> Value, Func<object?, string>? Format = null, Func<object?, string?>? Css = null);

/// <summary>Orders grid values: same-type comparable values by value, mixed numbers as decimals, anything else as text.</summary>
internal sealed class GridValueComparer : IComparer<object?>
{
    public static readonly GridValueComparer Instance = new();

    /// <summary>Default cell text: null as a dash, numbers with grouping, dates as yyyy/MM/dd.</summary>
    public static string DefaultFormat(object? value) => value switch
    {
        null => "—",
        decimal d => d.ToString(d == decimal.Truncate(d) ? "N0" : "N2", CultureInfo.CurrentCulture),
        double d => d.ToString("N2", CultureInfo.CurrentCulture),
        int or long or short => string.Format(CultureInfo.CurrentCulture, "{0:N0}", value),
        DateOnly d => d.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture),
        DateTime d => d.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture),
        bool b => b ? "✓" : string.Empty,
        _ => Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty,
    };

    public int Compare(object? x, object? y)
    {
        if (x is IComparable a && y is not null && x.GetType() == y.GetType())
        {
            return a.CompareTo(y);
        }
        if (x is not null && y is not null && IsNumber(x) && IsNumber(y))
        {
            return Convert.ToDecimal(x, CultureInfo.InvariantCulture).CompareTo(Convert.ToDecimal(y, CultureInfo.InvariantCulture));
        }
        return string.Compare(Convert.ToString(x, CultureInfo.InvariantCulture), Convert.ToString(y, CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private static bool IsNumber(object o) => o is decimal or double or float or int or long or short or byte;
}