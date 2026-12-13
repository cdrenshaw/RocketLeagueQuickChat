using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

public sealed class FirstRunNoticeViewModelTests
{
    [Fact]
    public async Task It_shows_until_the_player_accepts_it()
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        Assert.True(app.FirstRun.IsNeeded);
        app.FirstRun.IsUnderstood = true;

        await app.FirstRun.AcceptCommand.ExecuteAsync(null);

        Assert.False(app.FirstRun.IsNeeded);
        Assert.Null(app.FirstRun.Problem);
        Assert.Equal(Disclosure.CurrentVersion, app.SettingsRepository.Stored.DisclosureAcceptedVersion);
    }

    /// <summary>Said again each time, or a screen reader would be silent the second time.</summary>
    [Fact]
    public async Task Without_the_tick_it_says_what_is_missing()
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        List<string?> said = [];
        app.FirstRun.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FirstRunNoticeViewModel.Problem))
            {
                said.Add(app.FirstRun.Problem);
            }
        };

        await app.FirstRun.AcceptCommand.ExecuteAsync(null);
        await app.FirstRun.AcceptCommand.ExecuteAsync(null);

        Assert.True(app.FirstRun.IsNeeded);
        Assert.Equal(0, app.SettingsRepository.Stored.DisclosureAcceptedVersion);
        Assert.Equal(["Tick \"I understand\" to continue.", null, "Tick \"I understand\" to continue."], said);

        app.FirstRun.IsUnderstood = true;
        Assert.Null(app.FirstRun.Problem);
    }

    /// <summary>A button that goes gray under the player's finger takes the keyboard focus with it.</summary>
    [Fact]
    public void Its_button_stays_usable_while_the_answer_is_stored() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        app.FirstRun.IsUnderstood = true;
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.SettingsRepository.SaveGate = gate;

        var accept = app.FirstRun.AcceptCommand.ExecuteAsync(null);

        Assert.False(accept.IsCompleted);
        Assert.True(app.FirstRun.AcceptCommand.CanExecute(null));
        gate.SetResult();
        await accept;
    });

    [Fact]
    public async Task It_stays_away_once_accepted()
    {
        using var app = await Harness.StartAsync();

        await app.FirstRun.ShowAsync();

        Assert.False(app.FirstRun.IsNeeded);
        Assert.Empty(app.Dialogs.Asked);
        Assert.Equal(0, app.App.ExitCount);
    }

    /// <summary>The window's bar for messages is behind the dialog.</summary>
    [Fact]
    public async Task It_stays_and_says_why_when_accepting_cannot_be_stored()
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        app.FirstRun.IsUnderstood = true;
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        await app.FirstRun.AcceptCommand.ExecuteAsync(null);

        Assert.True(app.FirstRun.IsNeeded);
        Assert.Equal("The disk is full.", app.FirstRun.Problem);
        Assert.False(app.Notice.IsOpen);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task Leaving_it_ends_the_app(bool accepts, int exits)
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        app.Dialogs.FirstRun = _ => Task.FromResult(accepts);

        await app.FirstRun.ShowAsync();

        Assert.Equal(["first run"], app.Dialogs.Asked);
        Assert.Equal(exits, app.App.ExitCount);
    }

    /// <summary>The window is shown again and again: from the tray, or because the app was started a second time.</summary>
    [Fact]
    public void It_is_on_screen_once() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.FirstRun = _ => gate.Task;
        var first = app.FirstRun.ShowAsync();

        await app.FirstRun.ShowAsync();

        Assert.Equal(["first run"], app.Dialogs.Asked);
        Assert.Equal(0, app.App.ExitCount);
        gate.SetResult(true);
        await first;
    });

    [Theory]
    [InlineData(AutostartState.Off, false, true)]
    [InlineData(AutostartState.On, false, false)]
    [InlineData(AutostartState.DisabledInTaskManager, false, false)]
    [InlineData(AutostartState.Off, true, false)]
    public async Task Start_with_Windows_is_offered_only_when_it_can_be_turned_on(AutostartState state, bool isTrialRun, bool expected)
    {
        using var app = await Harness.StartAsync(isTrialRun, AppSettings.Default);
        app.Autostart.State = state;

        await app.FirstRun.ShowAsync();

        Assert.Equal(expected, app.FirstRun.OffersStartWithWindows);
        Assert.False(app.FirstRun.StartsWithWindows);
    }

    [Theory]
    [InlineData(true, AutostartState.On)]
    [InlineData(false, AutostartState.Off)]
    public async Task Start_with_Windows_is_turned_on_only_if_the_player_wants_it(bool wants, AutostartState expected)
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        app.FirstRun.IsUnderstood = true;
        app.FirstRun.StartsWithWindows = wants;

        await app.FirstRun.AcceptCommand.ExecuteAsync(null);
        await app.Page.General.StartWithWindows.LastChange;

        Assert.Equal(expected, app.Autostart.State);
    }

    /// <summary>Not before they have agreed to anything.</summary>
    [Fact]
    public async Task Start_with_Windows_waits_for_the_tick()
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        app.FirstRun.StartsWithWindows = true;

        await app.FirstRun.AcceptCommand.ExecuteAsync(null);
        await app.Page.General.StartWithWindows.LastChange;

        Assert.Equal(AutostartState.Off, app.Autostart.State);
    }

    [Fact]
    public async Task A_screen_reader_gets_all_of_it()
    {
        using var app = await Harness.StartAsync(AppSettings.Default);

        Assert.All(
            DisclosureText.Sections.SelectMany(s => s.Points.Append(s.Heading)),
            text => Assert.Contains(text, app.FirstRun.SpokenText, StringComparison.Ordinal));
    }
}
