namespace TwStock.Core.Models;

/// <summary>
/// Latest price of one instrument from a daily snapshot (TWSE STOCK_DAY_ALL, TPEx mainboard quotes)
/// or a realtime quote during the session. Used to price holdings (REQ-PF-5).
/// </summary>
public sealed record MarketQuote(
    string Code,
    string Name,
    Market Market,
    decimal? Close,
    decimal? Change,
    DateOnly Date,
    string Source);
