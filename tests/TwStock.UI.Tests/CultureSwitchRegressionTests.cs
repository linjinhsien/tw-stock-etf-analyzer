using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using TwStock.UI.Layout;
using TwStock.UI.Localization;

namespace TwStock.UI.Tests;

/// <summary>
/// Regression: after switching to English, the next click (e.g. a menu link) showed Chinese again.
/// Cause: the switch ran inside a click handler, and WinForms runs handlers under ExecutionContext.Run, which
/// rolls back CultureInfo.CurrentCulture/CurrentUICulture (stored per async context) when the handler returns.
/// These tests run the switch the same way and check that the new language survives.
/// </summary>
public sealed class CultureSwitchRegressionTests : BunitContext
{
    public CultureSwitchRegressionTests()
    {
        Services.AddTwStockUi();
    }

    private static void RunLikeAClickHandler(Action action) =>
        ExecutionContext.Run(ExecutionContext.Capture()!, _ => action(), null);

    /// <req>REQ-L10N-3</req>
    [Theory]
    [InlineData("zh-TW", "en-US")]
    [InlineData("en-US", "zh-TW")]
    public void REQ_L10N_3_language_survives_the_handler_that_switched_it(string from, string to)
    {
        var state = Services.GetRequiredService<CultureState>();
        state.Set(from);

        RunLikeAClickHandler(() => state.Set(to));

        Assert.Equal(to, state.Current.Name);
        Assert.Equal(to, CultureInfo.CurrentUICulture.Name);
        Assert.Equal(to, CultureInfo.CurrentCulture.Name);
    }

    /// <req>REQ-L10N-3</req>
    [Fact]
    public void REQ_L10N_3_later_renders_keep_the_chosen_language()
    {
        var state = Services.GetRequiredService<CultureState>();
        state.Set("zh-TW");
        RunLikeAClickHandler(() => state.Set("en-US"));

        // A later, unrelated render (such as navigating via the menu) must still be English.
        var nav = Render<NavMenu>();
        Assert.Contains("Analysis", nav.Find("nav").TextContent);
        Assert.DoesNotContain("個股分析", nav.Find("nav").TextContent);

        RunLikeAClickHandler(() => state.Set("zh-TW"));
        var navAgain = Render<NavMenu>();
        Assert.Contains("個股分析", navAgain.Find("nav").TextContent);
    }

    /// <req>REQ-L10N-3</req>
    [Fact]
    public void REQ_L10N_3_switching_back_and_forth_repeatedly()
    {
        var state = Services.GetRequiredService<CultureState>();

        foreach (var culture in new[] { "en-US", "zh-TW", "en-US", "zh-TW", "en-US" })
        {
            RunLikeAClickHandler(() => state.Set(culture));
            Assert.Equal(culture, CultureInfo.CurrentUICulture.Name);
        }

        RunLikeAClickHandler(() => state.Set("zh-TW"));
    }

    /// <req>REQ-L10N-3</req>
    [Fact]
    public void REQ_L10N_3_new_threads_use_the_chosen_language()
    {
        var state = Services.GetRequiredService<CultureState>();
        RunLikeAClickHandler(() => state.Set("en-US"));

        string? seen = null;
        var thread = new Thread(() => seen = CultureInfo.CurrentUICulture.Name);
        thread.Start();
        thread.Join();

        Assert.Equal("en-US", seen);
        state.Set("zh-TW");
    }
}
