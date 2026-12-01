namespace TwStock.Core.Models;

/// <summary>Where a holding came from. Manual entries survive a workbook re-import (REQ-PF-17).</summary>
public enum HoldingSource
{
    Imported,
    Manual,
}

/// <summary>A position. Quantity is stored in shares (REQ-PF-3).</summary>
public sealed record Holding(string Code, string? Name, long Shares, decimal? AverageCost, HoldingSource Source)
{
    /// <summary>1 張 (lot) = 1,000 shares on TWSE and TPEx.</summary>
    public const int SharesPerLot = 1000;

    public static long LotsToShares(long lots) => checked(lots * SharesPerLot);
}

/// <summary>One point of the user's total-asset history (REQ-PF-11).</summary>
public sealed record AssetHistoryPoint(DateOnly Date, decimal TotalAssets);

public sealed record WatchlistEntry(string Code, Market Market, DateTime AddedAt);

public sealed record SavedQuery(int Id, string Name, string Text, DateTime UpdatedAt);
