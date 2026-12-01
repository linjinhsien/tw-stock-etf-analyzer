namespace TwStock.UI.Layout;

/// <summary>A navigation entry. <see cref="TitleKey"/> is a key in SharedResource.</summary>
public sealed record NavItem(string Href, string TitleKey, string Icon);

/// <summary>The pages listed in REQ-UI-1, in menu order.</summary>
public static class NavItems
{
    public static IReadOnlyList<NavItem> All { get; } = Build();

    private static List<NavItem> Build()
    {
        var items = new List<NavItem>
        {
            new("", "Nav_Analysis", "📈"),
            new("etf", "Nav_Etf", "🧺"),
            new("ranking", "Nav_Ranking", "🏆"),
            new("watchlist", "Nav_Watchlist", "⭐"),
            new("portfolio", "Nav_Portfolio", "💼"),
            new("query", "Nav_Query", "🔎"),
            new("valuations", "Nav_Valuations", "📋"),
            new("settings", "Nav_Settings", "⚙️"),
        };

        if (BuildInfo.IsDebug)
        {
            items.Add(new("catalog", "Nav_Catalog", "🧩"));
        }

        return items;
    }
}
