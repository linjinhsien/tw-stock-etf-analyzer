namespace TwStock.Infrastructure.Tests;

public class ProjectReferenceTests
{
    /// <req>REQ-PLT-1</req>
    [Fact]
    public void REQ_PLT_1_targets_net8()
    {
        var tfm = typeof(TwStock.Infrastructure.AssemblyMarker).Assembly
            .GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
            .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>()
            .Single().FrameworkName;
        Assert.Equal(".NETCoreApp,Version=v8.0", tfm);
    }
}