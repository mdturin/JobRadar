namespace JobRadar.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void Core_assembly_loads()
    {
        Assert.NotNull(typeof(JobRadar.Core.AssemblyMarker).Assembly);
    }
}
