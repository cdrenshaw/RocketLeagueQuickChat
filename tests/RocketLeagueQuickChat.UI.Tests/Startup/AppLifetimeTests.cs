using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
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

    [Theory]
    [InlineData(true, UpdateRestart.InTray)]
    [InlineData(false, UpdateRestart.WithWindow)]
    public async Task A_waiting_update_is_installed_before_the_app_starts(bool startInTray, UpdateRestart expected)
    {
        using var app = await Harness.StartAsync(updates => updates.ReadyVersion = "2.0.0");

        Assert.True(AppLifetime.GivesWayToUpdate(new StartOptions(startInTray, IsAfterUpdate: false), app.Updates));

        Assert.Equal([expected], app.UpdateSource.Installs);
    }

    /// <summary>The install failed, and the updater started the old version again.</summary>
    [Fact]
    public async Task After_an_update_that_couldnt_be_installed_the_app_starts_as_usual()
    {
        using var app = await Harness.StartAsync(updates => updates.ReadyVersion = "2.0.0");

        Assert.False(AppLifetime.GivesWayToUpdate(new StartOptions(StartInTray: true, IsAfterUpdate: true), app.Updates));

        Assert.Empty(app.UpdateSource.Installs);
    }
}
