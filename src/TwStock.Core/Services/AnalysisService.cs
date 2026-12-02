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
    /// <summary>Longest the network part of one analysis may run; after that the analysis uses stored data and adds a warning.</summary>
    public TimeSpan FetchTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Institutional days fetched before the result is shown; older days are filled in the background.</summary>
    public int ForegroundFlowFetches { get; init; } = 5;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<Market, byte> _backfilling = new();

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
        // Prices and flows are fetched concurrently under one time limit. On timeout, rows already saved are used.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(FetchTimeout);
        PriceHistoryResult priceResult;
        InstitutionalResult flowResult;
        try
        {
            var priceTask = history.GetAsync(instrument, request.From, request.To, limit.Token);
            var flowTask = institutional.GetAsync(instrument, ct: limit.Token, maxFetches: ForegroundFlowFetches);
            priceResult = await priceTask;
            flowResult = await flowTask;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            warnings.Add($"Fetching market data took longer than {FetchTimeout.TotalSeconds:0} seconds; showing stored data. Run the analysis again to continue.");
            priceResult = await history.GetAsync(instrument, request.From, request.To, ct, storedOnly: true);
            flowResult = await institutional.GetAsync(instrument, ct: ct, storedOnly: true);
        }

        warnings.AddRange(priceResult.Errors);
        warnings.AddRange(flowResult.Errors);
        if (flowResult.Deferred > 0)
        {
            BackfillFlows(instrument);
        }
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

    /// <summary>Fetches the remaining institutional days without blocking the analysis. One run per market at a time; failures are retried by the next analysis.</summary>
    private void BackfillFlows(Instrument instrument)
    {
        if (!_backfilling.TryAdd(instrument.Market, 0))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                await institutional.GetAsync(instrument, ct: cts.Token);
            }
            catch (Exception e) when (e is OperationCanceledException or MarketDataException)
            {
                // Best effort: the next analysis continues from what was saved.
            }
            finally
            {
                _backfilling.TryRemove(instrument.Market, out _);
            }
        });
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
