namespace TwStock.Query;

/// <summary>Built-in sample queries (REQ-QRY-14). <see cref="Sample.TitleKey"/> is a resource key in TwStock.UI.</summary>
public static class QuerySamples
{
    public sealed record Sample(string TitleKey, string Code);

    public static IReadOnlyList<Sample> All { get; } =
    [
        new("QuerySample_Positions", """
            from p in Positions
            orderby p.MarketValue descending
            select new { p.Code, p.Name, p.Type, p.Shares, Lots = p.Shares / 1000m, p.Price, p.MarketValue, Weight = Math.Round(p.Weight * 100, 2) }
            """),
        new("QuerySample_Count", """
            from p in Positions
            group p by p.Type into g
            select new { Type = g.Key, Count = g.Count(), MarketValue = g.Sum(x => x.MarketValue) }
            """),
        new("QuerySample_HighYield", """
            from s in STOCKJSONs
            where s.PEratio < 30 && s.DividendYield > 5
            orderby s.DividendYield descending
            select s
            """),
        new("QuerySample_HoldingsYield", """
            from h in Holdings
            join s in STOCKJSONs on h.Code equals s.Code
            orderby s.DividendYield descending
            select new { h.Code, s.Name, h.Shares, s.PEratio, s.DividendYield }
            """),
        new("QuerySample_Etfs", """
            Instruments.Where(i => i.Type == InstrumentType.Etf).OrderBy(i => i.Code)
            """),
        new("QuerySample_HoldingCount", """
            Holdings.Count()
            """),
    ];
}
