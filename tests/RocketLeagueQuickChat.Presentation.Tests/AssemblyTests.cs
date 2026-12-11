namespace RocketLeagueQuickChat.Presentation.Tests;

public class AssemblyTests
{
    [Fact]
    public void The_layer_assembly_loads_under_its_name() =>
        Assert.Equal("RocketLeagueQuickChat.Presentation", typeof(AssemblyMarker).Assembly.GetName().Name);
}
