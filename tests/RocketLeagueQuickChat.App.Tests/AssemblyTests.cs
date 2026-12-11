using System.Reflection;

namespace RocketLeagueQuickChat.App.Tests;

public class AssemblyTests
{
    private static readonly Assembly Host = typeof(AssemblyMarker).Assembly;

    [Fact]
    public void The_executable_is_RLQC() => Assert.Equal("RLQC", Host.GetName().Name);

    [Fact]
    public void The_product_name_is_RL_Quick_Chat() =>
        Assert.Equal("RL Quick Chat", Host.GetCustomAttribute<AssemblyProductAttribute>()?.Product);
}
