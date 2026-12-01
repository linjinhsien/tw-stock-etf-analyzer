namespace TwStock.Core.Tests;

public class ProjectReferenceTests
{
    /// <req>REQ-PLT-1</req>
    [Fact]
    public void REQ_PLT_1_targets_net8()
    {
        var tfm = typeof(TwStock.Core.AssemblyMarker).Assembly
            .GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
            .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>()
            .Single().FrameworkName;
        Assert.Equal(".NETCoreApp,Version=v8.0", tfm);
    }
}