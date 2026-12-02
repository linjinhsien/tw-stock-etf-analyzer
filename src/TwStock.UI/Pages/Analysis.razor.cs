using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using TwStock.Core.Abstractions;
using TwStock.Core.Analysis;
using TwStock.Core.Models;
using TwStock.Core.Time;
using TwStock.UI.Components;
using TwStock.UI.Reports;

namespace TwStock.UI.Pages;

/// <summary>The eight tabs of the analysis page, in display order (REQ-UI-2). Names are the suffixes of <c>Analysis_Tab_*</c>.</summary>
public enum AnalysisTab
{
    Overview,
    Table,
    Kd,
    Macd,
    Wave,
    Alerts,
    Chip,
    Report,
}

/// <summary>Analysis page state: search (REQ-INS-10), date range (REQ-DAT-8), tabs (REQ-UI-2) and report copy (REQ-RPT-3).</summary>
public partial class Analysis : IDisposable
{
    private enum CopyState
    {
        None,
        Copied,
        Failed,
    }

    private readonly CancellationTokenSource _disposed = new();
    private int _ticket;
    private string? _loadedCode;
    private ViewState _state = ViewState.Empty;
    private string? _error;
    private AnalysisResult? _result;
    private AnalysisTab _tab = AnalysisTab.Overview;
    private CopyState _copy;

    private string _query = string.Empty;
    private IReadOnlyList<Instrument> _suggestions = [];

    private DateRangePreset _preset = DateRangePreset.SixMonths;
    private DateOnly? _customFrom;
    private DateOnly? _customTo;
    private bool _rangeInvalid;

    private ChartSpec? _priceSpec;
    private ChartSpec? _kdSpec;
    private ChartSpec? _macdSpec;
    private IReadOnlyList<IndicatorRow> _rows = [];
    private IReadOnlyList<DataGridColumn<IndicatorRow>> _rowColumns = [];
    private IReadOnlyList<DataGridColumn<InstitutionalFlow>> _flowColumns = [];
    private IReadOnlyList<InstitutionalFlow> _flowsNewestFirst = [];
    private string? _reportText;

    [Parameter] public string? Code { get; set; }

    [Inject] private IAnalysisService Service { get; set; } = default!;

    [Inject] private NavigationManager Nav { get; set; } = default!;

    [Inject] private IJSRuntime JS { get; set; } = default!;

    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    [Inject] private ReportFormatter Formatter { get; set; } = default!;

    [Inject] private TimeProvider Time { get; set; } = default!;

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Time.GetUtcNow(), TradingClock.TaipeiTimeZone).DateTime);

    protected override async Task OnParametersSetAsync()
    {
        var code = string.IsNullOrWhiteSpace(Code) ? null : Code.Trim();
        if (string.Equals(code, _loadedCode, StringComparison.Ordinal))
        {
            return;
        }

        _loadedCode = code;
        if (code is null)
        {
            _ticket++;
            _result = null;
            _state = ViewState.Empty;
            return;
        }

        await LoadAsync();
    }

    private (DateOnly From, DateOnly To) CurrentRange() =>
        _preset == DateRangePreset.Custom && _customFrom is { } f && _customTo is { } t ? (f, t) : DateRanges.Resolve(_preset == DateRangePreset.Custom ? DateRangePreset.SixMonths : _preset, Today);

    private async Task LoadAsync()
    {
        if (_loadedCode is not { } code)
        {
            return;
        }

        var ticket = ++_ticket;
        _state = ViewState.Loading;
        _error = null;
        _copy = CopyState.None;
        var (from, to) = CurrentRange();
        try
        {
            var result = await Service.AnalyzeAsync(new AnalysisRequest(code, from, to), _disposed.Token);
            if (ticket != _ticket)
            {
                return; // A newer analysis was requested while this one was running.
            }

            Apply(result);
            _state = ViewState.Ready;
        }
        catch (OperationCanceledException) when (ticket != _ticket || _disposed.IsCancellationRequested)
        {
        }
        catch (Exception e) when (ticket == _ticket)
        {
            _error = e.Message;
            _result = null;
            _state = ViewState.Error;
        }
    }

    private void Apply(AnalysisResult result)
    {
        _result = result;
        _tab = AnalysisTab.Overview;
        _priceSpec = _kdSpec = _macdSpec = null;
        _rows = [];
        _reportText = null;
        if (result.Instrument is null)
        {
            return;
        }

        if (result.Indicators is { Series.Count: > 0 } set)
        {
            _priceSpec = AnalysisCharts.Price(set, result.Latest, L["Col_Close"], L["Analysis_Resistance"], L["Analysis_Support"]);
            _kdSpec = AnalysisCharts.Kd(set);
            _macdSpec = AnalysisCharts.Macd(set);
            _rows = AnalysisCharts.Rows(set);
        }

        _rowColumns = BuildRowColumns();
        _flowsNewestFirst = result.Flows.OrderByDescending(f => f.Date).ToList();
        _flowColumns = BuildFlowColumns();
        _reportText = result.Report is { } report ? Formatter.Format(report) : null;
    }

    // ---------- search (REQ-INS-10) ----------

    private async Task OnQueryAsync(ChangeEventArgs e)
    {
        _query = e.Value?.ToString() ?? string.Empty;
        _suggestions = string.IsNullOrWhiteSpace(_query) ? [] : await Service.SearchAsync(_query, _disposed.Token);
    }

    private async Task OnKeyDownAsync(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            await RunAsync();
        }
    }

    private async Task RunAsync()
    {
        if (string.IsNullOrWhiteSpace(_query))
        {
            return;
        }

        var suggestions = _suggestions.Count > 0 ? _suggestions : await Service.SearchAsync(_query, _disposed.Token);
        var code = TwStock.Core.Instruments.InstrumentClassifier.Normalize(_query);
        var pick = suggestions.FirstOrDefault(i => string.Equals(i.Code, code, StringComparison.Ordinal)) ?? suggestions.FirstOrDefault();
        Choose(pick?.Code ?? code);
    }

    private void Choose(string code)
    {
        _query = string.Empty;
        _suggestions = [];
        Nav.NavigateTo($"analysis/{Uri.EscapeDataString(code)}");
    }

    // ---------- date range (REQ-DAT-8) ----------

    private async Task SelectPresetAsync(DateRangePreset preset)
    {
        _rangeInvalid = false;
        if (preset == DateRangePreset.Custom)
        {
            var (from, to) = CurrentRange();
            _customFrom ??= from;
            _customTo ??= to;
            _preset = preset;
            return;
        }

        _preset = preset;
        await LoadAsync();
    }

    private void OnFrom(ChangeEventArgs e) => _customFrom = ParseDate(e.Value);

    private void OnTo(ChangeEventArgs e) => _customTo = ParseDate(e.Value);

    private static DateOnly? ParseDate(object? value) =>
        DateOnly.TryParse(value?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    private async Task ApplyCustomAsync()
    {
        if (_customFrom is not { } from || _customTo is not { } to || to < from)
        {
            _rangeInvalid = true;
            return;
        }

        _rangeInvalid = false;
        await LoadAsync();
    }

    // ---------- tabs, fundamentals and report ----------

    private void SelectTab(AnalysisTab tab) => _tab = tab;

    private async Task CopyAsync()
    {
        if (_reportText is null)
        {
            return;
        }

        try
        {
            await JS.InvokeVoidAsync("navigator.clipboard.writeText", _reportText);
            _copy = CopyState.Copied;
        }
        catch (JSException)
        {
            _copy = CopyState.Failed;
        }
    }

    private IEnumerable<InsufficientData> InsufficientFor(params string[] indicators) =>
        _result?.Indicators?.Insufficient.Where(i => indicators.Length == 0 || indicators.Contains(i.Indicator)) ?? [];

    private IReadOnlyList<DataGridColumn<IndicatorRow>> BuildRowColumns() =>
    [
        new(L["Col_Date"], r => r.Date),
        new(L["Col_High"], r => r.High, Money),
        new(L["Col_Low"], r => r.Low, Money),
        new(L["Col_Close"], r => r.Close, Money),
        new(L["Col_Volume"], r => r.Volume),
        new(L["Col_Ma5"], r => r.Ma5, Money),
        new(L["Col_Ma10"], r => r.Ma10, Money),
        new(L["Col_Ma20"], r => r.Ma20, Money),
        new(L["Col_Ma60"], r => r.Ma60, Money),
        new(L["Col_Rsi"], r => r.Rsi, Money),
        new(L["Col_K"], r => r.K, Money),
        new(L["Col_D"], r => r.D, Money),
        new(L["Col_Dif"], r => r.Dif, Money),
        new(L["Col_Signal"], r => r.Signal, Money),
        new(L["Col_Histogram"], r => r.Histogram, Money),
        new(L["Col_Upper"], r => r.Upper, Money),
        new(L["Col_Lower"], r => r.Lower, Money),
    ];

    private IReadOnlyList<DataGridColumn<InstitutionalFlow>> BuildFlowColumns() =>
    [
        new(L["Col_Date"], f => f.Date),
        new(L["Analysis_Chip_Foreign"], f => f.ForeignNet, null, Direction),
        new(L["Analysis_Chip_Trust"], f => f.InvestmentTrustNet, null, Direction),
        new(L["Analysis_Chip_Dealer"], f => f.DealerNet, null, Direction),
        new(L["Analysis_Chip_Total"], f => f.TotalNet, null, Direction),
    ];

    private static string Money(object? value) =>
        value is decimal d ? d.ToString("N2", CultureInfo.CurrentCulture) : "—";

    private static string? Direction(object? value) => value is long n ? (n > 0 ? "up" : n < 0 ? "down" : "flat") : null;

    private static string Date(DateOnly date) => date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

    private static string Number(decimal? value, string format = "N2") =>
        value is { } d ? d.ToString(format, CultureInfo.CurrentCulture) : "—";

    private static object ChipValue(ChipReason reason) =>
        reason.Rule is ChipRule.ForeignBuyStreak or ChipRule.ForeignSellStreak or ChipRule.TrustBuyStreak or ChipRule.TrustSellStreak
            ? reason.Value
            : Math.Abs(reason.Value) / (decimal)Holding.SharesPerLot;

    private string TabLabel(AnalysisTab tab) => L[$"Analysis_Tab_{tab}"];

    public void Dispose()
    {
        _ticket++;
        _disposed.Cancel();
        _disposed.Dispose();
    }
}
