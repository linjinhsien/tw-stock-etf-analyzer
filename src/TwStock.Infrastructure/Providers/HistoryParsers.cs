using System.Text.Json;
using System.Text.Json.Serialization;
using TwStock.Core.Abstractions;
using TwStock.Core.Models;
using TwStock.Core.Parsing;
using TwStock.Core.Time;

namespace TwStock.Infrastructure.Providers;

/// <summary>Parsers for monthly price history (T-13). Rows without a close (no trade) are skipped.</summary>
public static class HistoryParser
{
    public const string TwseSource = "TWSE STOCK_DAY";
    public const string TpexSource = "TPEx tradingStock";
    public const string YahooSource = "Yahoo Finance";

    /// <summary>TWSE answers "no data" with a status message instead of an empty list.</summary>
    public const string TwseNoDataMarker = "沒有符合條件";

    /// <summary>
    /// TWSE <c>rwd/zh/afterTrading/STOCK_DAY</c>: <c>{"stat":"OK","fields":[日期, 成交股數, 成交金額, 開盤價, 最高價, 最低價, 收盤價, 漲跌價差, 成交筆數, 註記],"data":[["115/11/02","41,165,068",…]]}</c>.
    /// Volume is in shares and includes odd-lot, after-hours and block trades. Change "X0.00" (not comparable) becomes null.
    /// </summary>
    public static IReadOnlyList<DailyPrice> ParseTwseStockDay(string json, string code)
    {
        var r = Deserialize<TwseResponse>(json, TwseSource);
        if (!string.Equals(r.Stat, "OK", StringComparison.OrdinalIgnoreCase))
        {
            return r.Stat?.Contains(TwseNoDataMarker, StringComparison.Ordinal) == true
                ? []
                : throw new MarketDataException(TwseSource, $"Unexpected status '{r.Stat}'.");
        }

        return (r.Data ?? [])
            .Where(row => row.Count >= 8)
            .Select(row => Price(code, row[0], row[3], row[4], row[5], row[6], row[7], MarketNumber.ParseLong(row[1]), TwseSource))
            .OfType<DailyPrice>()
            .OrderBy(p => p.Date)
            .ToList();
    }

    /// <summary>
    /// TPEx <c>www/zh-tw/afterTrading/tradingStock</c>: <c>{"stat":"ok","tables":[{"fields":[日期, 成交張數, 成交仟元, 開盤, 最高, 最低, 收盤, 漲跌, 筆數],"data":[…]}]}</c>.
    /// Volume is in lots (張) and is converted to shares. Rises have no '+' sign.
    /// </summary>
    public static IReadOnlyList<DailyPrice> ParseTpexTradingStock(string json, string code)
    {
        var r = Deserialize<TpexResponse>(json, TpexSource);
        if (!string.Equals(r.Stat, "ok", StringComparison.OrdinalIgnoreCase))
        {
            throw new MarketDataException(TpexSource, $"Unexpected status '{r.Stat}'.");
        }

        return (r.Tables?.FirstOrDefault()?.Data ?? [])
            .Where(row => row.Count >= 8)
            .Select(row => Price(code, row[0], row[3], row[4], row[5], row[6], row[7], MarketNumber.ParseLong(row[1]) * Holding.SharesPerLot, TpexSource))
            .OfType<DailyPrice>()
            .OrderBy(p => p.Date)
            .ToList();
    }

    /// <summary>
    /// Yahoo <c>v8/finance/chart</c>. Prices are floats (26.309999465942383) and are rounded to 2 decimals;
    /// timestamps are converted with the exchange GMT offset; change is computed from the previous close in the response.
    /// </summary>
    public static IReadOnlyList<DailyPrice> ParseYahooChart(string json, string code)
    {
        var r = Deserialize<YahooResponse>(json, YahooSource);
        if (r.Chart?.Error is { } error)
        {
            throw new MarketDataException(YahooSource, $"{error.Code}: {error.Description}");
        }

        var result = r.Chart?.Result?.FirstOrDefault();
        var quote = result?.Indicators?.Quote?.FirstOrDefault();
        if (result?.Timestamp is null || quote is null)
        {
            return [];
        }

        var offset = TimeSpan.FromSeconds(result.Meta?.GmtOffset ?? 8 * 3600);
        var rows = new List<DailyPrice>();
        decimal? previousClose = null;
        for (var i = 0; i < result.Timestamp.Count; i++)
        {
            var close = Round(At(quote.Close, i));
            if (close is null)
            {
                continue;
            }

            var date = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(result.Timestamp[i]).ToOffset(offset).DateTime);
            rows.Add(new DailyPrice(
                code, date, Round(At(quote.Open, i)), Round(At(quote.High, i)), Round(At(quote.Low, i)), close,
                (long)(At(quote.Volume, i) ?? 0), previousClose is { } p ? close - p : null, YahooSource));
            previousClose = close;
        }

        return rows;
    }

    private static DailyPrice? Price(string code, string date, string open, string high, string low, string close, string change, long? volume, string source)
    {
        if (!RocDate.TryParse(date, out var d) || MarketNumber.ParseDecimal(close) is not { } c)
        {
            return null;
        }

        return new DailyPrice(code, d, MarketNumber.ParseDecimal(open), MarketNumber.ParseDecimal(high), MarketNumber.ParseDecimal(low), c, volume ?? 0, MarketNumber.ParseDecimal(change.Trim()), source);
    }

    private static double? At(IReadOnlyList<double?>? values, int i) => values is not null && i < values.Count ? values[i] : null;

    private static decimal? Round(double? value) => value is { } v && double.IsFinite(v) ? Math.Round((decimal)v, 2) : null;

    private static T Deserialize<T>(string json, string source)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json) ?? throw new MarketDataException(source, "Empty response.");
        }
        catch (JsonException e)
        {
            throw new MarketDataException(source, "Response is not the expected JSON.", e);
        }
    }

    private sealed record TwseResponse(
        [property: JsonPropertyName("stat")] string? Stat,
        [property: JsonPropertyName("data")] List<List<string>>? Data);

    private sealed record TpexResponse(
        [property: JsonPropertyName("stat")] string? Stat,
        [property: JsonPropertyName("tables")] List<TpexTable>? Tables);

    private sealed record TpexTable([property: JsonPropertyName("data")] List<List<string>>? Data);

    private sealed record YahooResponse([property: JsonPropertyName("chart")] YahooChart? Chart);

    private sealed record YahooChart(
        [property: JsonPropertyName("result")] List<YahooResult>? Result,
        [property: JsonPropertyName("error")] YahooError? Error);

    private sealed record YahooError(
        [property: JsonPropertyName("code")] string? Code,
        [property: JsonPropertyName("description")] string? Description);

    private sealed record YahooResult(
        [property: JsonPropertyName("meta")] YahooMeta? Meta,
        [property: JsonPropertyName("timestamp")] List<long>? Timestamp,
        [property: JsonPropertyName("indicators")] YahooIndicators? Indicators);

    private sealed record YahooMeta([property: JsonPropertyName("gmtoffset")] int? GmtOffset);

    private sealed record YahooIndicators([property: JsonPropertyName("quote")] List<YahooQuote>? Quote);

    private sealed record YahooQuote(
        [property: JsonPropertyName("open")] List<double?>? Open,
        [property: JsonPropertyName("high")] List<double?>? High,
        [property: JsonPropertyName("low")] List<double?>? Low,
        [property: JsonPropertyName("close")] List<double?>? Close,
        [property: JsonPropertyName("volume")] List<double?>? Volume);
}
