using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Tests.Startup;

public sealed class AppLifetimeTests
{
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task Only_the_players_own_copy_corrects_Windows_entry(bool isOverridden, int refreshes)
    {
        var autostart = new FakeAutostart();

        await AppLifetime.RefreshAutostartAsync(
            new DataFolder(new AppPaths(@"C:\Data"), isOverridden),
            new AutostartService(autostart, NullLogger<AutostartService>.Instance));

        Assert.Equal(refreshes, autostart.RefreshCount);
    }
}
