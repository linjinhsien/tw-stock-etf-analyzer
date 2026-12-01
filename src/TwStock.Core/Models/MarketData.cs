namespace TwStock.Core.Models;

/// <summary>One trading day of OHLCV data. <see cref="Source"/> names the provider that supplied it (REQ-DAT-2).</summary>
public sealed record DailyPrice(
    string Code,
    DateOnly Date,
    decimal? Open,
    decimal? High,
    decimal? Low,
    decimal? Close,
    long Volume,
    decimal? Change,
    string Source);

/// <summary>
/// One row of TWSE <c>BWIBBU_ALL</c>; the element type of <c>STOCKJSONs</c> in the query console (REQ-QRY-2).
/// TWSE publishes no ETF rows in this dataset (REQ-QRY-8).
/// </summary>
public sealed record StockValuation(
    DateOnly Date,
    string Code,
    string Name,
    decimal? PEratio,
    decimal? DividendYield,
    decimal? PBratio);

/// <summary>Net buy (positive) or sell (negative) in shares by the three institutional investor groups (REQ-CHP-1).</summary>
public sealed record InstitutionalFlow(
    string Code,
    DateOnly Date,
    long ForeignNet,
    long InvestmentTrustNet,
    long DealerNet)
{
    public long TotalNet => ForeignNet + InvestmentTrustNet + DealerNet;
}

/// <summary>Intraday estimated NAV of an ETF (REQ-INS-6, optional feature).</summary>
public sealed record EtfNav(
    string Code,
    DateTime Time,
    decimal? MarketPrice,
    decimal? EstimatedNav,
    decimal? PremiumPercent,
    decimal? PreviousNav);
