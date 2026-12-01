using TwStock.Core.Models;

namespace TwStock.Core.Tests;

public class ModelTests
{
    /// <req>REQ-INS-1</req>
    [Fact]
    public void REQ_INS_1_instrument_has_code_name_market_and_type()
    {
        var etf = new Instrument("00679B", "元大美債20年", Market.Tpex, InstrumentType.Etf);
        var stock = new Instrument("2330", "台積電", Market.Twse, InstrumentType.Stock);

        Assert.True(etf.IsEtf);
        Assert.False(stock.IsEtf);
        Assert.Equal(Market.Tpex, etf.Market);
    }

    /// <req>REQ-PF-3</req>
    [Theory]
    [InlineData(1, 1000)]
    [InlineData(2, 2000)]
    [InlineData(15, 15000)]
    public void REQ_PF_3_lots_convert_to_shares(long lots, long shares)
    {
        Assert.Equal(shares, Holding.LotsToShares(lots));
    }

    /// <req>REQ-PF-3</req>
    [Fact]
    public void REQ_PF_3_lot_conversion_overflow_throws()
    {
        Assert.Throws<OverflowException>(() => Holding.LotsToShares(long.MaxValue));
    }

    /// <req>REQ-CHP-1</req>
    [Fact]
    public void REQ_CHP_1_total_net_is_the_sum_of_three_groups()
    {
        var flow = new InstitutionalFlow("2330", new DateOnly(2026, 12, 1), 1_000, -300, 50);

        Assert.Equal(750, flow.TotalNet);
    }
}
