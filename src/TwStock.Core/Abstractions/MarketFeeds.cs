using TwStock.Core.Models;

namespace TwStock.Core.Abstractions;

/// <summary>Intraday quotes during the session (REQ-DAT-9).</summary>
public interface IRealtimeQuoteProvider
{
    Task<IReadOnlyList<RealtimeQuote>> GetAsync(IReadOnlyCollection<(string Code, Market Market)> instruments, CancellationToken ct = default);
}

/// <summary>Institutional net buy/sell for every instrument of one market on one day (REQ-CHP-1).</summary>
public interface IInstitutionalProvider
{
    string Name { get; }

    Market Market { get; }

    /// <summary>All rows for <paramref name="date"/>; empty on a non-trading day or before the data is published.</summary>
    Task<IReadOnlyList<InstitutionalFlow>> GetDayAsync(DateOnly date, CancellationToken ct = default);
}

/// <summary>Estimated intraday NAV and premium/discount of every listed ETF (REQ-INS-6, optional feature).</summary>
public interface IEtfNavProvider
{
    Task<IReadOnlyList<EtfNav>> GetLatestAsync(CancellationToken ct = default);
}
