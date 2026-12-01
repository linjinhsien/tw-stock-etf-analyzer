namespace TwStock.Core.Models;

/// <summary>
/// Intraday quote during the trading session (REQ-DAT-9). <see cref="Last"/> is null when there has been no trade in the
/// latest interval; <see cref="Price"/> then falls back to the best bid. Volume is cumulative shares for the day.
/// </summary>
public sealed record RealtimeQuote(
    string Code,
    string Name,
    Market Market,
    decimal? Last,
    decimal? PreviousClose,
    decimal? Open,
    decimal? High,
    decimal? Low,
    long Volume,
    decimal? BestBid,
    decimal? BestAsk,
    DateTimeOffset Time)
{
    public decimal? Price => Last ?? BestBid;

    public decimal? Change => Price is { } p && PreviousClose is { } y ? p - y : null;

    public decimal? ChangePercent => Change is { } c && PreviousClose is > 0 ? c / PreviousClose * 100 : null;

    public MarketQuote ToMarketQuote(string source) =>
        new(Code, Name, Market, Price, Change, DateOnly.FromDateTime(Time.DateTime), source);
}
