using System.Runtime.Versioning;
using Xunit;

namespace Furniture.Core.Tests;

public class ArchitectureTests
{
    [Fact]
    public void Core_references_only_the_base_class_library()
    {
        var references = typeof(CoreAssembly).Assembly.GetReferencedAssemblies();
        Assert.All(references, r => Assert.StartsWith("System.", r.Name));
        Assert.DoesNotContain(references, r => r.Name!.StartsWith("System.Windows"));
    }

    [Fact]
    public void Core_does_not_target_windows()
    {
        var platform = typeof(CoreAssembly).Assembly
            .GetCustomAttributes(typeof(TargetPlatformAttribute), false);
        Assert.Empty(platform);
    }
}
