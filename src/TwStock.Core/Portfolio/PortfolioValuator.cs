using TwStock.Core.Instruments;
using TwStock.Core.Models;

namespace TwStock.Core.Portfolio;

/// <summary>One priced holding (REQ-PF-8, REQ-PF-9, REQ-PF-16).</summary>
public sealed record PositionValuation(
    string Code,
    string Name,
    InstrumentType Type,
    Market? Market,
    long Shares,
    decimal Price,
    decimal? Change,
    decimal MarketValue,
    decimal Weight,
    decimal? DailyChangeValue,
    decimal? AverageCost,
    decimal? UnrealizedPnl,
    decimal? ReturnPercent,
    decimal? PEratio,
    decimal? DerivedEps,
    HoldingSource Source,
    DateOnly QuoteDate,
    string QuoteSource)
{
    public bool IsEtf => Type == InstrumentType.Etf;
}

/// <summary>A holding with no usable quote from any provider; excluded from totals (REQ-PF-6).</summary>
public sealed record UnpricedHolding(Holding Holding, InstrumentType Type);

/// <summary>Portfolio totals. Weights are fractions (0 to 1) of the priced market value.</summary>
public sealed record PortfolioValuation(
    IReadOnlyList<PositionValuation> Positions,
    IReadOnlyList<UnpricedHolding> Unpriced,
    decimal TotalMarketValue,
    decimal TotalDailyChange,
    decimal? TotalDailyChangePercent,
    decimal StockMarketValue,
    decimal EtfMarketValue,
    decimal StockWeight,
    decimal EtfWeight,
    decimal? TotalCost,
    decimal? TotalUnrealizedPnl);

/// <summary>Values holdings at the latest quotes (REQ-PF-5 to REQ-PF-10, REQ-PF-16).</summary>
public static class PortfolioValuator
{
    /// <param name="holdings">Positions in shares.</param>
    /// <param name="quotes">Latest quote per code. A quote without a close counts as no quote.</param>
    /// <param name="instruments">Optional instrument list for name, market and type; codes not listed are classified by code.</param>
    /// <param name="valuations">Optional <c>BWIBBU_ALL</c> rows for P/E; used for stocks only.</param>
    public static PortfolioValuation Value(
        IEnumerable<Holding> holdings,
        IReadOnlyDictionary<string, MarketQuote> quotes,
        IReadOnlyDictionary<string, Instrument>? instruments = null,
        IReadOnlyDictionary<string, StockValuation>? valuations = null)
    {
        ArgumentNullException.ThrowIfNull(holdings);
        ArgumentNullException.ThrowIfNull(quotes);

        var priced = new List<(Holding Holding, MarketQuote Quote, Instrument? Instrument, InstrumentType Type)>();
        var unpriced = new List<UnpricedHolding>();

        foreach (var h in holdings)
        {
            var code = InstrumentClassifier.Normalize(h.Code);
            Instrument? instrument = null;
            instruments?.TryGetValue(code, out instrument);
            var type = instrument?.Type ?? InstrumentClassifier.Classify(code);

            if (quotes.TryGetValue(code, out var quote) && quote.Close is > 0)
            {
                priced.Add((h with { Code = code }, quote, instrument, type));
            }
            else
            {
                unpriced.Add(new UnpricedHolding(h with { Code = code }, type));
            }
        }

        var total = priced.Sum(p => p.Holding.Shares * p.Quote.Close!.Value);

        var positions = priced
            .Select(p => Position(p.Holding, p.Quote, p.Instrument, p.Type, total, valuations))
            .OrderByDescending(p => p.MarketValue)
            .ThenBy(p => p.Code, StringComparer.Ordinal)
            .ToList();

        var dailyChange = positions.Sum(p => p.DailyChangeValue ?? 0);
        var previousValue = total - dailyChange;
        var stockValue = positions.Where(p => !p.IsEtf).Sum(p => p.MarketValue);
        var etfValue = positions.Where(p => p.IsEtf).Sum(p => p.MarketValue);
        var withCost = positions.Where(p => p.AverageCost is not null).ToList();

        return new PortfolioValuation(
            positions,
            unpriced,
            total,
            dailyChange,
            previousValue > 0 ? dailyChange / previousValue * 100 : null,
            stockValue,
            etfValue,
            Fraction(stockValue, total),
            Fraction(etfValue, total),
            withCost.Count > 0 ? withCost.Sum(p => p.AverageCost!.Value * p.Shares) : null,
            withCost.Count > 0 ? withCost.Sum(p => p.UnrealizedPnl!.Value) : null);
    }

    /// <summary>Trailing EPS derived as close ÷ P/E, rounded to 2 decimals. Null when P/E is missing or not positive.</summary>
    public static decimal? DeriveEps(decimal close, decimal? peRatio) =>
        peRatio is > 0 ? Math.Round(close / peRatio.Value, 2) : null;

    private static PositionValuation Position(
        Holding h,
        MarketQuote q,
        Instrument? instrument,
        InstrumentType type,
        decimal total,
        IReadOnlyDictionary<string, StockValuation>? valuations)
    {
        var price = q.Close!.Value;
        var value = h.Shares * price;

        decimal? pe = null;
        if (type == InstrumentType.Stock && valuations is not null && valuations.TryGetValue(h.Code, out var v))
        {
            pe = v.PEratio;
        }

        decimal? pnl = null, returnPercent = null;
        if (h.AverageCost is { } cost)
        {
            pnl = (price - cost) * h.Shares;
            returnPercent = cost > 0 ? (price - cost) / cost * 100 : null;
        }

        // Names as published by the exchange (REQ-L10N-5); the workbook name is the fallback.
        var name = NonEmpty(q.Name) ?? NonEmpty(instrument?.Name) ?? NonEmpty(h.Name) ?? h.Code;

        return new PositionValuation(
            h.Code,
            name,
            type,
            instrument?.Market ?? q.Market,
            h.Shares,
            price,
            q.Change,
            value,
            Fraction(value, total),
            q.Change is { } change ? change * h.Shares : null,
            h.AverageCost,
            pnl,
            returnPercent,
            pe,
            type == InstrumentType.Stock ? DeriveEps(price, pe) : null,
            h.Source,
            q.Date,
            q.Source);
    }

    private static decimal Fraction(decimal part, decimal whole) => whole > 0 ? part / whole : 0;

    private static string? NonEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
