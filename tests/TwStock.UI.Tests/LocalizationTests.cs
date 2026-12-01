using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using TwStock.UI.Layout;
using TwStock.UI.Localization;

namespace TwStock.UI.Tests;

// CultureState changes process-wide default cultures, so these tests must not run in parallel (see xunit.runner.json).
public sealed class LocalizationTests : BunitContext
{
    public LocalizationTests()
    {
        Services.AddTwStockUi();
    }

    /// <req>REQ-L10N-10</req>
    [Fact]
    public void REQ_L10N_10_zh_TW_and_en_US_have_the_same_keys()
    {
        var manager = new System.Resources.ResourceManager(SharedResource.BaseName, typeof(SharedResource).Assembly);
        var neutral = ResourceKeyAudit.ReadKeys(manager, CultureInfo.InvariantCulture);
        var zhTw = ResourceKeyAudit.ReadKeys(manager, CultureInfo.GetCultureInfo("zh-TW"));

        Assert.NotEmpty(neutral);
        Assert.Empty(ResourceKeyAudit.Compare(neutral, zhTw));
        Assert.Empty(ResourceKeyAudit.Compare(zhTw, neutral));
    }

    /// <req>REQ-L10N-9</req>
    [Fact]
    public void REQ_L10N_9_audit_reports_keys_missing_from_the_specific_culture()
    {
        var missing = ResourceKeyAudit.Compare(["A", "B", "C"], ["A"]);

        Assert.Equal(["B", "C"], missing);
    }

    /// <req>REQ-L10N-9</req>
    [Fact]
    public void REQ_L10N_9_shipped_zh_TW_resources_have_no_missing_keys()
    {
        Assert.Empty(ResourceKeyAudit.MissingKeys(CultureInfo.GetCultureInfo("zh-TW")));
    }

    /// <req>REQ-L10N-1</req>
    [Fact]
    public void REQ_L10N_1_default_culture_is_zh_TW()
    {
        var state = new CultureState();

        Assert.Equal("zh-TW", state.Current.Name);
        Assert.Equal("zh-TW", CultureInfo.CurrentUICulture.Name);
        Assert.Equal(["zh-TW", "en-US"], CultureState.Supported.Select(c => c.Name));
    }

    /// <req>REQ-L10N-1</req>
    /// <req>REQ-L10N-8</req>
    [Theory]
    [InlineData("zh-TW", "Nav_Analysis", "個股分析")]
    [InlineData("en-US", "Nav_Analysis", "Analysis")]
    [InlineData("zh-TW", "Term_Nav", "淨值")]
    [InlineData("zh-TW", "Term_Premium", "溢價")]
    [InlineData("zh-TW", "Term_Discount", "折價")]
    [InlineData("zh-TW", "Term_Dividend", "配息")]
    [InlineData("zh-TW", "Term_Yield", "殖利率")]
    [InlineData("zh-TW", "Term_HighDividend", "高股息")]
    [InlineData("zh-TW", "Term_Bond", "債券型")]
    public void REQ_L10N_8_localized_strings(string culture, string key, string expected)
    {
        Services.GetRequiredService<CultureState>().Set(culture);
        var text = Services.GetRequiredService<IStringLocalizer<SharedResource>>();

        Assert.Equal(expected, text[key].Value);
        Assert.False(text[key].ResourceNotFound);
    }

    /// <req>REQ-L10N-3</req>
    [Fact]
    public void REQ_L10N_3_switching_language_updates_visible_text_without_restart()
    {
        var culture = Services.GetRequiredService<CultureState>();
        culture.Set("zh-TW");

        var cut = Render<MainLayout>(p => p.Add(x => x.Body, b => b.AddContent(0, "body")));
        Assert.Contains("個股分析", cut.Find("nav").TextContent);
        Assert.Equal("zh-TW", cut.Find(".shell").GetAttribute("lang"));

        cut.Find("button[data-culture='en-US']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Analysis", cut.Find("nav").TextContent);
            Assert.DoesNotContain("個股分析", cut.Find("nav").TextContent);
            Assert.Equal("en-US", cut.Find(".shell").GetAttribute("lang"));
            Assert.Equal("true", cut.Find("button[data-culture='en-US']").GetAttribute("aria-pressed"));
        });

        culture.Set("zh-TW");
    }

    /// <req>REQ-L10N-4</req>
    [Fact]
    public void REQ_L10N_4_culture_drives_number_and_date_formatting()
    {
        Services.GetRequiredService<CultureState>().Set("zh-TW");

        Assert.Equal("zh-TW", CultureInfo.CurrentCulture.Name);
        Assert.Equal("1,234.5", 1234.5m.ToString("N1", CultureInfo.CurrentCulture));
        Assert.Equal("2026/11/30", new DateOnly(2026, 11, 30).ToString("d", CultureInfo.CurrentCulture));
    }
}
