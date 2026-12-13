using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Settings;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Settings;

public sealed class GeneralSettingsViewModelTests
{
    [Theory]
    [InlineData(AutostartState.Off, false, false)]
    [InlineData(AutostartState.On, true, false)]
    [InlineData(AutostartState.DisabledInTaskManager, false, true)]
    public async Task Coming_back_shows_what_Windows_has(AutostartState state, bool isOn, bool isTurnedOff)
    {
        using var app = await Harness.StartAsync();
        app.Autostart.State = state;

        await app.Shell.RefreshAsync();

        Assert.Equal(isOn, app.Page.General.StartWithWindows.IsOn);
        Assert.Equal(isTurnedOff, app.Page.General.IsTurnedOffInWindows);
        Assert.Equal(state, app.Autostart.State);
    }

    [Fact]
    public async Task Start_with_Windows_is_turned_on_and_off()
    {
        using var app = await Harness.StartAsync();
        var general = app.Page.General;

        general.StartWithWindows.IsOn = true;
        await general.StartWithWindows.LastChange;
        Assert.Equal(AutostartState.On, app.Autostart.State);
        Assert.True(general.StartWithWindows.IsOn);

        general.StartWithWindows.IsOn = false;
        await general.StartWithWindows.LastChange;
        Assert.Equal(AutostartState.Off, app.Autostart.State);
        Assert.False(general.StartWithWindows.IsOn);
    }

    /// <summary>Only the player can undo that, and only in Windows.</summary>
    [Fact]
    public async Task What_the_player_turned_off_in_Windows_goes_back_off_and_leads_there()
    {
        using var app = await Harness.StartAsync();
        app.Autostart.StaysDisabledInTaskManager = true;
        var general = app.Page.General;

        general.StartWithWindows.IsOn = true;
        await general.StartWithWindows.LastChange;

        Assert.False(general.StartWithWindows.IsOn);
        Assert.True(general.IsTurnedOffInWindows);

        await general.OpenStartupAppsCommand.ExecuteAsync(null);
        Assert.Equal([GeneralSettingsViewModel.StartupAppsPage], app.Launcher.Opened);
    }

    [Fact]
    public async Task If_Windows_refuses_the_switch_goes_back_and_it_says_why()
    {
        using var app = await Harness.StartAsync();
        app.Autostart.Failure = new UnauthorizedAccessException("Access is denied.");

        app.Page.General.StartWithWindows.IsOn = true;
        await app.Page.General.StartWithWindows.LastChange;

        Assert.False(app.Page.General.StartWithWindows.IsOn);
        Assert.Equal(AutostartService.ChangeFailedMessage, app.Notice.Text);
    }

    /// <summary>The entry belongs to the copy the player really uses.</summary>
    [Fact]
    public async Task A_trial_run_leaves_Windows_entry_alone()
    {
        using var app = await Harness.StartAsync(isTrialRun: true, TestChats.Settings);
        app.Autostart.State = AutostartState.On;

        await app.Shell.RefreshAsync();

        Assert.False(app.Page.General.CanStartWithWindows);
        Assert.False(app.Page.General.StartWithWindows.IsOn);
    }

    /// <summary>Whatever the page shows.</summary>
    [Fact]
    public async Task A_trial_run_cant_turn_it_on()
    {
        using var app = await Harness.StartAsync(isTrialRun: true, TestChats.Settings);

        app.Page.General.StartWithWindows.IsOn = true;
        await app.Page.General.StartWithWindows.LastChange;

        Assert.Equal(AutostartState.Off, app.Autostart.State);
        Assert.False(app.Page.General.StartWithWindows.IsOn);
    }

    /// <summary>A switch that has to go back must do that after the click is over.</summary>
    [Fact]
    public void The_registry_is_changed_off_the_ui_thread() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();

        app.Page.General.StartWithWindows.IsOn = true;
        await app.Page.General.StartWithWindows.LastChange;

        Assert.NotEqual(Environment.CurrentManagedThreadId, app.Autostart.LastWriteThreadId);
    });

    [Fact]
    public async Task The_theme_is_stored_and_then_used()
    {
        using var app = await Harness.StartAsync(TestChats.Settings with { Theme = Theme.Light });
        var theme = app.Page.General.ThemeChoice;
        Assert.Equal(Theme.Light, theme.Value);

        theme.Value = Theme.Dark;
        await theme.LastChange;

        Assert.Equal(Theme.Dark, app.SettingsRepository.Stored.Theme);
        Assert.Equal([Theme.Dark], app.Themes.Used);
        Assert.Equal(Theme.Dark, theme.Value);
    }

    [Fact]
    public async Task A_theme_that_cant_be_stored_isnt_used()
    {
        using var app = await Harness.StartAsync();
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        app.Page.General.ThemeChoice.Value = Theme.Dark;
        await app.Page.General.ThemeChoice.LastChange;

        Assert.Equal(Theme.System, app.Page.General.ThemeChoice.Value);
        Assert.Empty(app.Themes.Used);
        Assert.Equal("The disk is full.", app.Notice.Text);
    }
}
