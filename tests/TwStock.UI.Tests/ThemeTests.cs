namespace TwStock.UI.Tests;

public class ThemeTests
{
    private static readonly string ThemeCss = File.ReadAllText(
        Path.Combine(RepoRoot(), "src", "TwStock.UI", "wwwroot", "css", "theme.css"));

    /// <req>REQ-UI-3</req>
    /// <req>REQ-TA-4</req>
    [Theory]
    [InlineData("--bg-primary: #0a0e17;")]
    [InlineData("--bg-card: #1a2332;")]
    [InlineData("--accent-up: #ef4444;")]
    [InlineData("--accent-down: #10b981;")]
    [InlineData(".up { color: var(--accent-up); }")]
    [InlineData(".down { color: var(--accent-down); }")]
    public void REQ_UI_3_theme_keeps_prototype_tokens_and_red_up_green_down(string rule)
    {
        Assert.Contains(rule, ThemeCss, StringComparison.Ordinal);
    }

    /// <req>REQ-PLT-6</req>
    [Fact]
    public void REQ_PLT_6_no_remote_assets_in_css_or_host_page()
    {
        var hostPage = File.ReadAllText(Path.Combine(RepoRoot(), "src", "TwStock.App", "wwwroot", "index.html"));

        foreach (var text in new[] { ThemeCss, hostPage })
        {
            Assert.DoesNotContain("http://", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("https://", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("@import", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <req>REQ-L10N-7</req>
    [Fact]
    public void REQ_L10N_7_font_stack_uses_Noto_Sans_TC_or_Microsoft_JhengHei()
    {
        Assert.Contains("--font-sans: \"Noto Sans TC\", \"Microsoft JhengHei\"", ThemeCss, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TwStock.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("TwStock.sln not found.");
    }
}
