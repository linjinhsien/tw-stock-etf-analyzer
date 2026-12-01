using TwStock.Core.Abstractions;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Portfolio;

namespace TwStock.Core.Services;

/// <summary>
/// Values the stored holdings at the latest stored daily price of each code (REQ-PF-5, REQ-PF-8).
/// Names and types come from the instrument list; P/E from the latest BWIBBU_ALL snapshot.
/// </summary>
public sealed class PortfolioService(
    IPortfolioRepository portfolio,
    IPriceRepository prices,
    IInstrumentRepository instruments,
    IValuationRepository valuations)
{
    public async Task<PortfolioValuation> GetAsync(CancellationToken ct = default)
    {
        var holdings = await portfolio.GetHoldingsAsync(ct);
        var codes = holdings.Select(h => InstrumentClassifier.Normalize(h.Code)).Distinct(StringComparer.Ordinal).ToList();

        var instrumentList = await instruments.GetAllAsync(ct);
        var byCode = instrumentList.Where(i => codes.Contains(i.Code)).ToDictionary(i => i.Code, StringComparer.Ordinal);
        var latest = await prices.GetLatestAsync(codes, ct);

        var quotes = latest.ToDictionary(
            p => p.Code,
            p => new MarketQuote(
                p.Code,
                byCode.TryGetValue(p.Code, out var i) ? i.Name : string.Empty,
                byCode.TryGetValue(p.Code, out var j) ? j.Market : Market.Twse,
                p.Close,
                p.Change,
                p.Date,
                p.Source),
            StringComparer.Ordinal);

        var pe = (await valuations.GetLatestAsync(ct)).ToDictionary(v => v.Code, StringComparer.Ordinal);
        return PortfolioValuator.Value(holdings, quotes, byCode, pe);
    }
}
