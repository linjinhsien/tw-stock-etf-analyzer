using System.Globalization;
using System.Resources;
using TwStock.Core.Analysis;
using TwStock.UI.Localization;

namespace TwStock.UI.Tests;

/// <summary>Every analysis rule has display text in both languages, so no alert or score reason is shown as a raw key.</summary>
public class AnalysisResourceTests
{
    private static readonly ResourceManager Manager = new(SharedResource.BaseName, typeof(SharedResource).Assembly);

    public static TheoryData<string> RequiredKeys()
    {
        var keys = new TheoryData<string>();
        foreach (var rule in Enum.GetNames<AlertRule>())
        {
            keys.Add($"Alert_{rule}");
            keys.Add($"Alert_{rule}_Desc");
        }

        foreach (var kind in Enum.GetNames<AlertKind>())
        {
            keys.Add($"AlertKind_{kind}");
        }

        foreach (var rule in Enum.GetNames<ScoreRule>())
        {
            keys.Add($"Score_{rule}");
        }

        foreach (var component in Enum.GetNames<ScoreComponent>())
        {
            keys.Add($"ScoreComponent_{component}");
        }

        foreach (var rule in Enum.GetNames<ChipRule>())
        {
            keys.Add($"Chip_{rule}");
        }

        foreach (var bias in Enum.GetNames<ChipBias>())
        {
            keys.Add($"Chip_Bias_{bias}");
        }

        return keys;
    }

    /// <req>REQ-TA-3</req>
    /// <req>REQ-TA-6</req>
    /// <req>REQ-CHP-2</req>
    /// <req>REQ-L10N-2</req>
    [Theory]
    [MemberData(nameof(RequiredKeys))]
    public void Rule_text_exists_in_both_languages(string key)
    {
        var en = ResourceKeyAudit.ReadKeys(Manager, CultureInfo.InvariantCulture);
        var zh = ResourceKeyAudit.ReadKeys(Manager, CultureInfo.GetCultureInfo("zh-TW"));

        Assert.Contains(key, en);
        Assert.Contains(key, zh);
    }

    /// <req>REQ-TA-3</req>
    [Fact]
    public void Alert_descriptions_format_with_their_arguments()
    {
        var zh = CultureInfo.GetCultureInfo("zh-TW");
        var text = string.Format(zh, Manager.GetString("Alert_KdOverbought_Desc", zh)!, 85.123m, 82.4m);

        Assert.Equal("K=85.1，D=82.4，股價可能面臨回檔壓力。", text);
    }
}
