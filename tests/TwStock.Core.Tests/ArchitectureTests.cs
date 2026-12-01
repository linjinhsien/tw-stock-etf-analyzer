using System.Xml.Linq;

namespace TwStock.Core.Tests;

public class ArchitectureTests
{
    /// <req>REQ-PLT-5</req>
    [Fact]
    public void REQ_PLT_5_core_references_no_other_TwStock_assembly()
    {
        var references = typeof(AssemblyMarker).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => n.StartsWith("TwStock.", StringComparison.Ordinal));

        Assert.Empty(references);
    }

    /// <req>REQ-PLT-5</req>
    [Fact]
    public void REQ_PLT_5_core_csproj_has_no_project_or_package_references()
    {
        var csproj = XDocument.Load(Path.Combine(RepoRoot(), "src", "TwStock.Core", "TwStock.Core.csproj"));

        Assert.Empty(csproj.Descendants("ProjectReference"));
        Assert.Empty(csproj.Descendants("PackageReference"));
    }

    /// <req>REQ-PLT-2</req>
    /// <req>REQ-PLT-4</req>
    [Theory]
    [InlineData("Newtonsoft.Json")]
    [InlineData("CefSharp")]
    public void REQ_PLT_2_and_PLT_4_banned_packages_are_not_referenced(string banned)
    {
        var files = Directory.EnumerateFiles(RepoRoot(), "*.csproj", SearchOption.AllDirectories)
            .Append(Path.Combine(RepoRoot(), "Directory.Packages.props"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

        foreach (var file in files)
        {
            var includes = XDocument.Load(file)
                .Descendants()
                .Where(e => e.Name.LocalName is "PackageReference" or "PackageVersion")
                .Select(e => (string?)e.Attribute("Include") ?? string.Empty);

            Assert.DoesNotContain(includes, i => i.StartsWith(banned, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TwStock.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("TwStock.sln not found above " + AppContext.BaseDirectory);
    }
}
