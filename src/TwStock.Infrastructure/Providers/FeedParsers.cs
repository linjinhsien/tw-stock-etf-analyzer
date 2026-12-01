using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Parsing;
using TwStock.Core.Time;

namespace TwStock.Infrastructure.Providers;

/// <summary>Parsers for realtime quotes, institutional flows and ETF NAV (T-14).</summary>
public static class FeedParser
{
    public const string MisSource = "TWSE MIS";
    public const string T86Source = "TWSE T86";
    public const string TpexInstitutionalSource = "TPEx dailyTrade";
    public const string EtfNavSource = "TWSE MIS all_etf";

    /// <summary>
    /// <c>mis.twse.com.tw/stock/api/getStockInfo.jsp</c>: <c>{"rtcode":"0000","msgArray":[{"c":"2330","n":"台積電","ex":"tse","z":"2280.0000","y":…,"v":"37637","tlong":"1796106600000","a":"2285.0000_2290.0000_","b":"2280.0000_…"}]}</c>.
    /// z = last trade ("-" if none in the interval), y = previous close, v = cumulative lots (張), a/b = asks/bids.
    /// Unknown codes come back as entries without "c" and are skipped.
    /// </summary>
    public static IReadOnlyList<RealtimeQuote> ParseMis(string json)
    {
        var r = Deserialize<MisResponse>(json, MisSource);
        if (r.RtCode != "0000")
        {
            throw new MarketDataException(MisSource, $"rtcode {r.RtCode}: {r.RtMessage}");
        }

        var result = new List<RealtimeQuote>();
        foreach (var m in r.MsgArray ?? [])
        {
            if (!InstrumentClassifier.IsValidCode(m.Code))
            {
                continue;
            }

            // d + t is the last regular-session trade (e.g. 13:30:00). tlong is the last update, which can be the
            // after-hours fixed-price session (14:30), so it is only the fallback.
            var offset = TradingClock.TaipeiTimeZone.BaseUtcOffset;
            var time = DateTime.TryParseExact(m.Date + m.Time, "yyyyMMddHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
                ? new DateTimeOffset(local, offset)
                : long.TryParse(m.TLong, NumberStyles.None, CultureInfo.InvariantCulture, out var ms)
                    ? DateTimeOffset.FromUnixTimeMilliseconds(ms).ToOffset(offset)
                    : DateTimeOffset.UtcNow.ToOffset(offset);

            result.Add(new RealtimeQuote(
                InstrumentClassifier.Normalize(m.Code!),
                m.Name?.Trim() ?? string.Empty,
                m.Exchange == "otc" ? Market.Tpex : Market.Twse,
                MarketNumber.ParseDecimal(m.Last),
                MarketNumber.ParseDecimal(m.PreviousClose),
                MarketNumber.ParseDecimal(m.Open),
                MarketNumber.ParseDecimal(m.High),
                MarketNumber.ParseDecimal(m.Low),
                (MarketNumber.ParseLong(m.Volume) ?? 0) * Holding.SharesPerLot,
                FirstLevel(m.Bids),
                FirstLevel(m.Asks),
                time));
        }

        return result;
    }

    /// <summary>
    /// TWSE <c>rwd/zh/fund/T86</c>, shares. Foreign = 外陸資(不含外資自營商) [4] + 外資自營商 [7]; trust = 投信 [10];
    /// dealer = 自營商 [11]. The three add up to 三大法人 [18].
    /// </summary>
    public static IReadOnlyList<InstitutionalFlow> ParseT86(string json, DateOnly date)
    {
        var r = Deserialize<TwseTable>(json, T86Source);
        if (!string.Equals(r.Stat, "OK", StringComparison.OrdinalIgnoreCase))
        {
            return r.Stat?.Contains(HistoryParser.TwseNoDataMarker, StringComparison.Ordinal) == true
                ? []
                : throw new MarketDataException(T86Source, $"Unexpected status '{r.Stat}'.");
        }

        return (r.Data ?? [])
            .Where(row => row.Count >= 12 && InstrumentClassifier.IsValidCode(row[0]))
            .Select(row => new InstitutionalFlow(
                InstrumentClassifier.Normalize(row[0]),
                date,
                (N(row[4]) ?? 0) + (N(row[7]) ?? 0),
                N(row[10]) ?? 0,
                N(row[11]) ?? 0))
            .ToList();
    }

    /// <summary>
    /// TPEx <c>www/zh-tw/insti/dailyTrade</c>, shares. Columns after code and name are buy/sell/net triples:
    /// foreign excl. dealer, foreign dealer, foreign total [10], trust [13], dealer own, dealer hedge, dealer total [22]; total [23].
    /// </summary>
    public static IReadOnlyList<InstitutionalFlow> ParseTpexInstitutional(string json, DateOnly date)
    {
        var r = Deserialize<TpexTables>(json, TpexInstitutionalSource);
        if (!string.Equals(r.Stat, "ok", StringComparison.OrdinalIgnoreCase))
        {
            throw new MarketDataException(TpexInstitutionalSource, $"Unexpected status '{r.Stat}'.");
        }

        var table = r.Tables?.FirstOrDefault(t => t.Fields?.Count >= 24);
        return (table?.Data ?? [])
            .Where(row => row.Count >= 23 && InstrumentClassifier.IsValidCode(row[0]))
            .Select(row => new InstitutionalFlow(InstrumentClassifier.Normalize(row[0]), date, N(row[10]) ?? 0, N(row[13]) ?? 0, N(row[22]) ?? 0))
            .ToList();
    }

    /// <summary>
    /// <c>mis.twse.com.tw/stock/data/all_etf.txt</c>: groups of <c>{"a":code,"b":name,"c":units,"d":unit change,"e":price,
    /// "f":estimated NAV,"g":premium %,"h":previous NAV,"i":yyyyMMdd,"j":HH:mm:ss}</c>. Rows without a date are skipped;
    /// "未結出" and blanks become null. A missing premium is computed from price and NAV.
    /// </summary>
    public static IReadOnlyList<EtfNav> ParseEtfNav(string json)
    {
        var r = Deserialize<EtfNavResponse>(json, EtfNavSource);
        var result = new List<EtfNav>();
        foreach (var row in (r.Groups ?? []).SelectMany(g => g.Rows ?? []))
        {
            if (!InstrumentClassifier.IsValidCode(row.Code)
                || !DateTime.TryParseExact(row.Date + row.Time, "yyyyMMddHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
            {
                continue;
            }

            var price = MarketNumber.ParseDecimal(row.Price);
            var nav = MarketNumber.ParseDecimal(row.Nav);
            var premium = MarketNumber.ParseDecimal(row.Premium)
                ?? (price is { } p && nav is > 0 ? Math.Round((p - nav.Value) / nav.Value * 100, 2) : null);
            result.Add(new EtfNav(InstrumentClassifier.Normalize(row.Code!), at, price, nav, premium, MarketNumber.ParseDecimal(row.PreviousNav)));
        }

        return result;
    }

    private static long? N(string s) => MarketNumber.ParseLong(s);

    private static decimal? FirstLevel(string? levels) =>
        levels?.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(MarketNumber.ParseDecimal).FirstOrDefault(v => v is > 0);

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

    private sealed record MisResponse(
        [property: JsonPropertyName("rtcode")] string? RtCode,
        [property: JsonPropertyName("rtmessage")] string? RtMessage,
        [property: JsonPropertyName("msgArray")] List<MisRow>? MsgArray);

    private sealed record MisRow(
        [property: JsonPropertyName("c")] string? Code,
        [property: JsonPropertyName("n")] string? Name,
        [property: JsonPropertyName("ex")] string? Exchange,
        [property: JsonPropertyName("z")] string? Last,
        [property: JsonPropertyName("y")] string? PreviousClose,
        [property: JsonPropertyName("o")] string? Open,
        [property: JsonPropertyName("h")] string? High,
        [property: JsonPropertyName("l")] string? Low,
        [property: JsonPropertyName("v")] string? Volume,
        [property: JsonPropertyName("a")] string? Asks,
        [property: JsonPropertyName("b")] string? Bids,
        [property: JsonPropertyName("d")] string? Date,
        [property: JsonPropertyName("t")] string? Time,
        [property: JsonPropertyName("tlong")] string? TLong);

    private sealed record TwseTable(
        [property: JsonPropertyName("stat")] string? Stat,
        [property: JsonPropertyName("data")] List<List<string>>? Data);

    private sealed record TpexTables(
        [property: JsonPropertyName("stat")] string? Stat,
        [property: JsonPropertyName("tables")] List<TpexTable>? Tables);

    private sealed record TpexTable(
        [property: JsonPropertyName("fields")] List<string>? Fields,
        [property: JsonPropertyName("data")] List<List<string>>? Data);

    private sealed record EtfNavResponse([property: JsonPropertyName("a1")] List<EtfNavGroup>? Groups);

    private sealed record EtfNavGroup([property: JsonPropertyName("msgArray")] List<EtfNavRow>? Rows);

    // all_etf.txt mixes types between issuer groups: a field is a JSON number in one group and a string ("" when empty) in another.
    private sealed record EtfNavRow(
        [property: JsonPropertyName("a"), JsonConverter(typeof(NumberOrString))] string? Code,
        [property: JsonPropertyName("e"), JsonConverter(typeof(NumberOrString))] string? Price,
        [property: JsonPropertyName("f"), JsonConverter(typeof(NumberOrString))] string? Nav,
        [property: JsonPropertyName("g"), JsonConverter(typeof(NumberOrString))] string? Premium,
        [property: JsonPropertyName("h"), JsonConverter(typeof(NumberOrString))] string? PreviousNav,
        [property: JsonPropertyName("i"), JsonConverter(typeof(NumberOrString))] string? Date,
        [property: JsonPropertyName("j"), JsonConverter(typeof(NumberOrString))] string? Time);

    /// <summary>Reads a JSON string or number as text, keeping the number's exact digits.</summary>
    private sealed class NumberOrString : JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => System.Text.Encoding.UTF8.GetString(reader.HasValueSequence ? System.Buffers.BuffersExtensions.ToArray(reader.ValueSequence) : reader.ValueSpan),
            JsonTokenType.Null => null,
            _ => throw new JsonException($"Unexpected token {reader.TokenType}."),
        };

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) => writer.WriteStringValue(value);
    }
}
