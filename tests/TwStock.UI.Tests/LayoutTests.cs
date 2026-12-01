using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using TwStock.UI.Layout;
using TwStock.UI.Localization;
using TwStock.UI.Pages;

namespace TwStock.UI.Tests;

public sealed class LayoutTests : BunitContext
{
    private static readonly Assembly UiAssembly = typeof(SharedResource).Assembly;

    public LayoutTests()
    {
        Services.AddTwStockUi();
        Services.GetRequiredService<CultureState>().Set("zh-TW");
    }

    /// <req>REQ-UI-1</req>
    [Fact]
    public void REQ_UI_1_menu_lists_every_required_page()
    {
        var expected = new List<string> { "", "etf", "ranking", "watchlist", "portfolio", "query", "valuations", "settings" };
        if (BuildInfo.IsDebug)
        {
            expected.Add("catalog");
        }

        Assert.Equal(expected, NavItems.All.Select(i => i.Href));
    }

    /// <req>REQ-UI-1</req>
    [Fact]
    public void REQ_UI_1_every_menu_entry_has_a_routable_page()
    {
        var routes = UiAssembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes<RouteAttribute>())
            .Select(r => r.Template.TrimStart('/'))
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(NavItems.All, item => Assert.Contains(item.Href, routes));
    }

    /// <req>REQ-UI-1</req>
    [Fact]
    public void REQ_UI_1_nav_renders_a_link_per_page()
    {
        var cut = Render<NavMenu>();

        Assert.Equal(NavItems.All.Count, cut.FindAll("a.nav-link").Count);
        Assert.Contains("投資組合", cut.Markup);
        Assert.Contains("查詢主控台", cut.Markup);
    }

    /// <req>REQ-CMP-5</req>
    [Fact]
    public void REQ_CMP_5_catalog_is_routable_only_in_debug_builds()
    {
        var routable = typeof(Catalog).GetCustomAttributes<RouteAttribute>().Any();

        Assert.Equal(BuildInfo.IsDebug, routable);
        Assert.Equal(BuildInfo.IsDebug, NavItems.All.Any(i => i.Href == "catalog"));
    }

    /// <req>REQ-RPT-2</req>
    [Fact]
    public void Layout_shows_disclaimer()
    {
        var cut = Render<NavMenu>();

        Assert.Contains("僅供參考，不構成投資建議。", cut.Find(".disclaimer").TextContent);
    }

    /// <req>REQ-NFR-6</req>
    [Fact]
    public void REQ_NFR_6_language_buttons_are_real_buttons_with_pressed_state()
    {
        var cut = Render<LanguageSwitcher>();
        var buttons = cut.FindAll("button");

        Assert.Equal(2, buttons.Count);
        Assert.All(buttons, b => Assert.Equal("button", b.GetAttribute("type")));
        Assert.Equal("true", cut.Find("button[data-culture='zh-TW']").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("button[data-culture='en-US']").GetAttribute("aria-pressed"));
    }
}
