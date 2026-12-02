using TwStock.Core.Abstractions;
using TwStock.Core.Analysis;
using TwStock.Core.Instruments;
using TwStock.Core.Models;
using TwStock.Core.Reports;
using TwStock.Core.Time;

namespace TwStock.Core.Services;

/// <summary>
/// Gathers prices, indicators, flows, valuation and a quote for one instrument (REQ-INS-5). An ETF goes through the
/// same steps as a stock; only P/E and EPS are skipped (REQ-INS-9). The quote is one call per analysis, made only while
/// the market is open; there is no polling here (REQ-DAT-9 live updates belong to the refresh service).
/// </summary>
public sealed class AnalysisService(
    IInstrumentRepository instruments,
    IValuationRepository valuations,
    PriceHistoryService history,
    InstitutionalService institutional,
    IRealtimeQuoteProvider realtime,
    IHolidayCalendar holidays,
    TimeProvider time) : IAnalysisService
{
    public async Task<IReadOnlyList<Instrument>> SearchAsync(string query, CancellationToken ct = default) =>
        InstrumentSearch.Suggest(await instruments.GetAllAsync(ct), query);

    public async Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var code = InstrumentClassifier.Normalize(request.Code);
        if (await instruments.GetAsync(code, ct) is not { } instrument)
        {
            return new AnalysisResult();
        }

        var warnings = new List<string>();
        var priceResult = await history.GetAsync(instrument, request.From, request.To, ct);
        warnings.AddRange(priceResult.Errors);
        var series = PriceSeries.From(priceResult.Prices);
        var set = IndicatorCalculator.Calculate(series);

        IndicatorSnapshot? latest = null;
        TechnicalScoreResult? score = null;
        IReadOnlyList<Alert> alerts = [];
        ElliottWaveResult? wave = null;
        if (series.Count > 0)
        {
            latest = IndicatorSnapshot.At(set, series.Count - 1);
            score = TechnicalScore.Calculate(latest);
            alerts = AlertEngine.EvaluateHistory(set);
            wave = ElliottWave.Analyze(series);
        }

        var flowResult = await institutional.GetAsync(instrument, ct: ct);
        warnings.AddRange(flowResult.Errors);
        var report = series.Count > 0 ? ReportGenerator.Generate(new ReportInput(instrument, set, flowResult.Flows, wave)) : null;

        StockValuation? valuation = null;
        decimal? eps = null;
        if (!instrument.IsEtf)
        {
            valuation = (await valuations.GetLatestAsync(ct)).FirstOrDefault(v => string.Equals(v.Code, code, StringComparison.OrdinalIgnoreCase));
            if (valuation?.PEratio is > 0 && priceResult.Prices.LastOrDefault(p => p.Close is not null)?.Close is { } close)
            {
                eps = close / valuation.PEratio;
            }
        }

        var quote = await GetQuoteAsync(instrument, warnings, ct);
        var lastRow = priceResult.Prices.LastOrDefault(p => p.Close is not null);
        decimal? price = quote?.Price ?? lastRow?.Close;
        decimal? change = quote is { Price: not null } ? quote.Change : lastRow?.Change;
        decimal? percent = quote is { Price: not null } ? quote.ChangePercent : PercentOf(lastRow);

        return new AnalysisResult
        {
            Instrument = instrument,
            Prices = priceResult.Prices,
            Indicators = set,
            Latest = latest,
            Score = score,
            Alerts = alerts,
            Wave = wave,
            Flows = flowResult.Flows,
            Chip = ChipAnalysis.Rate(flowResult.Flows),
            Report = report,
            Valuation = valuation,
            Eps = eps,
            Quote = quote,
            Price = price,
            Change = change,
            ChangePercent = percent,
            Sources = priceResult.Sources,
            Warnings = warnings,
        };
    }

    private async Task<RealtimeQuote?> GetQuoteAsync(Instrument instrument, List<string> warnings, CancellationToken ct)
    {
        var clock = new TradingClock(time, await holidays.GetClosedDaysAsync(ct));
        if (!clock.IsMarketOpen())
        {
            return null;
        }

        try
        {
            var quotes = await realtime.GetAsync([(instrument.Code, instrument.Market)], ct);
            return quotes.FirstOrDefault(q => string.Equals(q.Code, instrument.Code, StringComparison.OrdinalIgnoreCase));
        }
        catch (MarketDataException e)
        {
            warnings.Add(e.Message);
            return null;
        }
    }

    private static decimal? PercentOf(DailyPrice? row) =>
        row is { Close: { } close, Change: { } change } && close - change > 0 ? change / (close - change) * 100 : null;
}
