namespace TwStock.Core.Tests.Properties;

/// <summary>
/// Turns the arrays FsCheck generates into valid domain input, so a property can state its rule
/// without a custom Arbitrary. Every mapping is total: any input maps to some valid input.
/// </summary>
internal static class Generators
{
    /// <summary>Positive prices from 1.00 to 1000.99.</summary>
    public static decimal[] Prices(int[] raw) =>
        [.. raw.Select(r => (Math.Abs((long)r) % 100_000 / 100m) + 1m)];

    /// <summary>Period from 1 to <paramref name="max"/>.</summary>
    public static int Period(int raw, int max = 30) => (int)(Math.Abs((long)raw) % max) + 1;

    /// <summary>A date whose ROC year is 10 to 200, so compact ROC text has 6 or 7 digits.</summary>
    public static DateOnly RocRangeDate(int raw) =>
        new DateOnly(1921, 1, 1).AddDays((int)(Math.Abs((long)raw) % 65_000));
}
