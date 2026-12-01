namespace TwStock.Infrastructure.Tests;

/// <summary>Recorded responses (tools/record-samples.ps1), trimmed to a few rows that cover the edge cases (REQ-TST-2).</summary>
internal static class Samples
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "TestData");

    public static byte[] Bytes(string name) => File.ReadAllBytes(Path.Combine(Folder, name));

    public static string Text(string name) => File.ReadAllText(Path.Combine(Folder, name), System.Text.Encoding.UTF8);
}
