using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Parsing;
using TwStock.Core.Time;

namespace TwStock.Infrastructure.Providers;

/// <summary>
/// Parses the ISIN code lists (https://isin.twse.com.tw/isin/C_public.jsp?strMode=2 or 4).
/// The page is MS950 (Big5) HTML: a header row, then sections such as 「股票」「ETF」「上市認購(售)權證」, each followed by rows.
/// The first cell holds code and name separated by a full-width space (U+3000).
/// </summary>
public static partial class IsinParser
{
    /// <summary>Sections kept. Warrants, preferred shares, ETNs, REITs and asset-backed securities are skipped.</summary>
    public static IReadOnlySet<string> IncludedSections { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "股票",
        "創新板",
        "臺灣存託憑證(TDR)",
        "ETF",
    };

    static IsinParser() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static Encoding Big5 => Encoding.GetEncoding(950);

    public static IReadOnlyList<Instrument> Parse(byte[] ms950Html, Market market) => Parse(Big5.GetString(ms950Html), market);

    public static IReadOnlyList<Instrument> Parse(string html, Market market)
    {
        ArgumentNullException.ThrowIfNull(html);
        var result = new List<Instrument>();
        string? section = null;

        foreach (Match row in RowPattern().Matches(html))
        {
            var cells = CellPattern().Matches(row.Value).Select(m => Clean(m.Groups[1].Value)).ToList();
            if (cells.Count == 0)
            {
                continue;
            }

            if (row.Value.Contains("colspan=", StringComparison.OrdinalIgnoreCase))
            {
                section = cells[0];
                continue;
            }

            if (section is null || !IncludedSections.Contains(section) || cells.Count < 4)
            {
                continue;
            }

            var parts = cells[0].Split('\u3000', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || !InstrumentClassifier.IsValidCode(parts[0]))
            {
                continue;
            }

            var code = InstrumentClassifier.Normalize(parts[0]);
            result.Add(new Instrument(code, parts[1], market, InstrumentClassifier.Classify(code, section)));
        }

        return result;
    }

    private static string Clean(string cell) => TagPattern().Replace(cell, string.Empty).Replace("&nbsp;", " ", StringComparison.Ordinal).Trim();

    [GeneratedRegex("<tr>.*?</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex RowPattern();

    [GeneratedRegex("<td[^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex CellPattern();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagPattern();
}

/// <summary>JSON parsers for the TWSE and TPEx OpenAPI datasets. All fields are strings in the source (REQ-QRY-4).</summary>
public static class OpenApiParser
{
    public const string BwibbuSource = "TWSE BWIBBU_ALL";
    public const string StockDayAllSource = "TWSE STOCK_DAY_ALL";
    public const string TpexQuotesSource = "TPEx mainboard_quotes";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static IReadOnlyList<StockValuation> ParseBwibbu(string json) =>
        Deserialize<BwibbuRow>(json, BwibbuSource)
            .Select(r => RocDate.TryParse(r.Date, out var date) && InstrumentClassifier.IsValidCode(r.Code)
                ? new StockValuation(date, InstrumentClassifier.Normalize(r.Code!), r.Name?.Trim() ?? string.Empty, MarketNumber.ParseDecimal(r.PEratio), MarketNumber.ParseDecimal(r.DividendYield), MarketNumber.ParseDecimal(r.PBratio))
                : null)
            .OfType<StockValuation>()
            .ToList();

    public static QuoteSnapshot ParseStockDayAll(string json)
    {
        var rows = Deserialize<StockDayAllRow>(json, StockDayAllSource)
            .Select(r => Row(r.Date, r.Code, r.Name, r.OpeningPrice, r.HighestPrice, r.LowestPrice, r.ClosingPrice, r.Change, r.TradeVolume));
        return Snapshot(Market.Twse, rows, StockDayAllSource);
    }

    public static QuoteSnapshot ParseTpexQuotes(string json)
    {
        var rows = Deserialize<TpexQuoteRow>(json, TpexQuotesSource)
            .Select(r => Row(r.Date, r.SecuritiesCompanyCode, r.CompanyName, r.Open, r.High, r.Low, r.Close, r.Change, r.TradingShares));
        return Snapshot(Market.Tpex, rows, TpexQuotesSource);
    }

    private static ParsedRow? Row(
        string? date, string? code, string? name, string? open, string? high, string? low, string? close, string? change, string? volume)
    {
        if (!RocDate.TryParse(date, out var d) || !InstrumentClassifier.IsValidCode(code))
        {
            return null;
        }

        return new ParsedRow(d, InstrumentClassifier.Normalize(code!), name?.Trim() ?? string.Empty,
            MarketNumber.ParseDecimal(open), MarketNumber.ParseDecimal(high), MarketNumber.ParseDecimal(low),
            MarketNumber.ParseDecimal(close), MarketNumber.ParseDecimal(change), MarketNumber.ParseLong(volume) ?? 0);
    }

    private static QuoteSnapshot Snapshot(Market market, IEnumerable<ParsedRow?> rows, string source)
    {
        var valid = rows.OfType<ParsedRow>().ToList();
        var quotes = valid.Select(r => new MarketQuote(r.Code, r.Name, market, r.Close, r.Change, r.Date, source)).ToList();
        var prices = valid
            .Where(r => r.Close is not null)
            .Select(r => new DailyPrice(r.Code, r.Date, r.Open, r.High, r.Low, r.Close, r.Volume, r.Change, source))
            .ToList();
        return new QuoteSnapshot(market, quotes, prices);
    }

    private static List<T> Deserialize<T>(string json, string source)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(json, Json) ?? throw new MarketDataException(source, "Empty response.");
        }
        catch (JsonException e)
        {
            throw new MarketDataException(source, "Response is not the expected JSON array.", e);
        }
    }

    private sealed record ParsedRow(
        DateOnly Date, string Code, string Name, decimal? Open, decimal? High, decimal? Low, decimal? Close, decimal? Change, long Volume);

    private sealed record BwibbuRow(string? Date, string? Code, string? Name, string? PEratio, string? DividendYield, string? PBratio);

    private sealed record StockDayAllRow(
        string? Date, string? Code, string? Name, string? TradeVolume, string? OpeningPrice, string? HighestPrice,
        string? LowestPrice, string? ClosingPrice, string? Change);

    private sealed record TpexQuoteRow(
        string? Date,
        string? SecuritiesCompanyCode,
        string? CompanyName,
        string? Close,
        string? Change,
        string? Open,
        string? High,
        string? Low,
        string? TradingShares);
}

/// <summary>
/// Parses the TWSE holiday schedule (https://www.twse.com.tw/rwd/zh/holidaySchedule/holidaySchedule?date=yyyy0101&amp;response=json):
/// <c>{"stat":"ok","fields":["日期","名稱","說明"],"data":[["2026-01-01","中華民國開國紀念日","…"], …]}</c>.
/// </summary>
public static class HolidayParser
{
    public const string Source = "TWSE holidaySchedule";

    /// <summary>Entries whose name contains these words announce a normal trading day, not a closure.</summary>
    public static IReadOnlyList<string> TradingDayMarkers { get; } = ["開始交易", "最後交易"];

    public static IReadOnlyList<MarketHoliday> Parse(string json)
    {
        HolidayResponse? response;
        try
        {
            response = JsonSerializer.Deserialize<HolidayResponse>(json);
        }
        catch (JsonException e)
        {
            throw new MarketDataException(Source, "Response is not the expected JSON.", e);
        }

        if (response is null || !string.Equals(response.Stat, "ok", StringComparison.OrdinalIgnoreCase) || response.Data is null)
        {
            throw new MarketDataException(Source, $"Unexpected status '{response?.Stat}'.");
        }

        var result = new List<MarketHoliday>();
        foreach (var row in response.Data)
        {
            if (row.Count < 2 || !DateOnly.TryParseExact(row[0], "yyyy-MM-dd", out var date))
            {
                continue;
            }

            var name = row[1].Trim();
            var description = row.Count > 2 ? row[2].Replace("<br>", " ", StringComparison.OrdinalIgnoreCase).Trim() : string.Empty;
            var isClosed = !TradingDayMarkers.Any(m => name.Contains(m, StringComparison.Ordinal));
            result.Add(new MarketHoliday(date, name, description, isClosed));
        }

        return result;
    }

    private sealed record HolidayResponse(
        [property: JsonPropertyName("stat")] string? Stat,
        [property: JsonPropertyName("data")] List<List<string>>? Data);
}
