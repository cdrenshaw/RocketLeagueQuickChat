using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Settings;

public sealed class SettingsViewModelTests
{
    [Fact]
    public async Task It_follows_what_is_stored()
    {
        using var app = await Harness.StartAsync();

        _ = await app.Settings.SetChannelKeyAsync(Channel.Party, VirtualKeys.U, Harness.Token);
        _ = await app.Settings.SetChatOpenWaitAsync(40, Harness.Token);
        app.Ui.Run();

        Assert.Equal("U", app.Page.ChatKeys.Keys[2].Recorder.Text);
        Assert.Equal("40", app.Page.Typing.ChatOpenWait.Text);
    }

    [Fact]
    public async Task Listening_everywhere_is_the_same_switch_as_in_the_menu()
    {
        using var app = await Harness.StartAsync();

        Assert.Same(app.Status.ListensEverywhere, app.Page.ListensEverywhere);
    }

    [Fact]
    public async Task Nothing_changes_after_dispose()
    {
        using var app = await Harness.StartAsync();

        app.Page.Dispose();
        _ = await app.Settings.SetChatOpenWaitAsync(40, Harness.Token);
        app.Ui.Run();

        Assert.Equal("25", app.Page.Typing.ChatOpenWait.Text);
    }

    [Fact]
    public async Task About_opens_each_thing_it_names()
    {
        using var app = await Harness.StartAsync();
        var about = app.Page.About;

        await about.OpenRepositoryCommand.ExecuteAsync(null);
        await about.OpenLicenseCommand.ExecuteAsync(null);
        await about.OpenNoticesCommand.ExecuteAsync(null);
        await about.OpenDataFolderCommand.ExecuteAsync(null);
        await about.OpenLogsFolderCommand.ExecuteAsync(null);

        var info = Harness.Info;
        Assert.Equal([info.RepositoryUrl, info.LicenseFile, info.NoticesFile, info.DataFolder, info.LogsFolder], app.Launcher.Opened);
        Assert.Equal("Version 1.2.3", about.Version);
        Assert.Equal(DisclosureText.Sections, about.Sections);
    }

    [Fact]
    public async Task What_Windows_cant_open_is_said()
    {
        using var app = await Harness.StartAsync();
        app.Launcher.Failure = new UserFacingException("Windows couldn't open it.");

        await app.Page.About.OpenLogsFolderCommand.ExecuteAsync(null);

        Assert.Equal("Windows couldn't open it.", app.Notice.Text);
    }
}
