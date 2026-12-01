namespace TwStock.Core.Models;

/// <summary>Exchange an instrument is listed on (REQ-INS-1).</summary>
public enum Market
{
    /// <summary>臺灣證券交易所（上市）.</summary>
    Twse,

    /// <summary>證券櫃檯買賣中心（上櫃）.</summary>
    Tpex,
}

/// <summary>Instrument type (REQ-INS-1).</summary>
public enum InstrumentType
{
    Stock,
    Etf,
}

/// <summary>A listed instrument. <see cref="Code"/> is always text so leading zeros and suffixes survive (REQ-PF-2).</summary>
public sealed record Instrument(string Code, string Name, Market Market, InstrumentType Type)
{
    public bool IsEtf => Type == InstrumentType.Etf;
}
