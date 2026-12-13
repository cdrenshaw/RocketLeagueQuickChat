using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Settings;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Settings;

public sealed class UpdatesViewModelTests
{
    [Fact]
    public async Task It_says_which_version_this_is()
    {
        using var app = await Harness.StartAsync();

        Assert.Equal("Version 1.2.3", app.Page.Updates.Version);
        Assert.Equal("Not checked yet.", app.Page.Updates.Status);
        Assert.True(app.Page.Updates.IsAvailable);
        Assert.False(app.Page.Updates.IsReady);
    }

    [Fact]
    public async Task A_copy_that_cant_update_itself_says_where_new_versions_are()
    {
        using var app = await Harness.StartAsync(updates => updates.IsSupported = false);

        Assert.False(app.Page.Updates.IsAvailable);
        Assert.Contains("GitHub", app.Page.Updates.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Checking_shows_that_it_is_under_way_and_then_the_result()
    {
        using var app = await Harness.StartAsync();
        var updates = app.Page.Updates;
        var hold = new TaskCompletionSource();
        app.UpdateSource.Hold = hold;

        var check = updates.CheckNowCommand.ExecuteAsync(null);
        app.Ui.Run();
        Assert.True(updates.IsChecking);
        Assert.Equal("Checking for updates…", updates.Status);

        hold.SetResult();
        await check;
        app.Ui.Run();
        Assert.False(updates.IsChecking);
        Assert.Equal("You have the latest version.", updates.Status);
        Assert.False(app.Notice.IsOpen);
    }

    [Fact]
    public async Task A_new_version_can_be_installed_once_it_is_downloaded()
    {
        using var app = await Harness.StartAsync();
        app.UpdateSource.Returns("2.0.0");

        await app.Page.Updates.CheckNowCommand.ExecuteAsync(null);
        app.Ui.Run();

        Assert.True(app.Page.Updates.IsReady);
        Assert.StartsWith("Version 2.0.0 is ready.", app.Page.Updates.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_check_that_fails_says_so()
    {
        using var app = await Harness.StartAsync();
        app.UpdateSource.Throws(new HttpRequestException("No network."));

        await app.Page.Updates.CheckNowCommand.ExecuteAsync(null);
        app.Ui.Run();

        Assert.Equal((true, NoticeLevel.Problem), (app.Notice.IsOpen, app.Notice.Level));
        Assert.Equal(UpdateCoordinator.CheckFailedMessage, app.Notice.Text);
        Assert.Equal("The last check failed.", app.Page.Updates.Status);
    }

    [Fact]
    public async Task A_check_that_the_end_of_the_app_cuts_off_is_no_problem()
    {
        using var app = await Harness.StartAsync();
        app.UpdateSource.Hold = new TaskCompletionSource();
        var check = app.Page.Updates.CheckNowCommand.ExecuteAsync(null);

        app.Updates.Dispose();
        await check;

        Assert.False(app.Notice.IsOpen);
        Assert.Empty(app.CallsLog.Entries);
    }

    [Fact]
    public async Task Checking_automatically_is_stored()
    {
        using var app = await Harness.StartAsync();
        var updates = app.Page.Updates;
        Assert.True(updates.ChecksAutomatically.IsOn);

        updates.ChecksAutomatically.IsOn = false;
        await updates.ChecksAutomatically.LastChange;

        Assert.False(app.Configuration.Current.Settings.CheckForUpdates);
        Assert.False(updates.ChecksAutomatically.IsOn);
    }

    [Fact]
    public async Task Nothing_changes_after_dispose()
    {
        using var app = await Harness.StartAsync();
        app.UpdateSource.Returns("2.0.0");

        app.Page.Updates.Dispose();
        _ = await app.Updates.CheckNowAsync(Harness.Token);
        app.Ui.Run();

        Assert.False(app.Page.Updates.IsReady);
    }

    // Restart to update

    [Fact]
    public void Restarting_ends_the_app_and_has_the_update_installed() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(updates => updates.ReadyVersion = "2.0.0");

        app.Page.Updates.RestartCommand.Execute(null);
        await app.App.Exited.Task;
        _ = app.Updates.OnExiting();

        Assert.Equal(1, app.App.ExitCount);
        Assert.Equal(0, app.App.ShowCount);
        Assert.Equal([UpdateRestart.WithWindow], app.UpdateSource.Installs);
    });

    /// <summary>The player decided to stay, so a later Exit mustn't bring the app back.</summary>
    [Fact]
    public void Staying_for_unsaved_changes_forgets_the_restart() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(updates => updates.ReadyVersion = "2.0.0", TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Well played";
        app.Dialogs.Answer = SaveChoice.Cancel;

        app.Page.Updates.RestartCommand.Execute(null);
        await Task.Yield();
        Assert.Equal((1, 0), (app.Dialogs.AskedCount, app.App.ExitCount));

        app.Dialogs.Answer = SaveChoice.Discard;
        await app.Shell.ExitCommand.ExecuteAsync(null);
        _ = app.Updates.OnExiting();

        Assert.Empty(app.UpdateSource.Installs);
    });

    [Fact]
    public void Restarting_while_a_quick_chat_is_typed_says_to_wait_and_shows_the_window() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(updates => updates.ReadyVersion = "2.0.0");
        app.Typing.Begin(new TypingRun(Guid.NewGuid(), "GG", Channel.All));

        app.Page.Updates.RestartCommand.Execute(null);
        await Task.Yield();

        Assert.Equal((1, 0), (app.App.ShowCount, app.App.ExitCount));
        Assert.Equal((UpdateCoordinator.StillTypingMessage, NoticeLevel.Problem), (app.Notice.Text, app.Notice.Level));
    });
}
