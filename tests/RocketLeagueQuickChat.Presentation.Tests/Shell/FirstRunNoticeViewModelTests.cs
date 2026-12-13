using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

public sealed class FirstRunNoticeViewModelTests
{
    [Fact]
    public async Task It_shows_until_the_player_accepts_it()
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        Assert.True(app.FirstRun.IsNeeded);

        await app.FirstRun.AcceptCommand.ExecuteAsync(null);

        Assert.False(app.FirstRun.IsNeeded);
        Assert.Equal(Disclosure.CurrentVersion, app.SettingsRepository.Stored.DisclosureAcceptedVersion);
    }

    /// <summary>A button that goes gray under the player's finger takes the keyboard focus with it.</summary>
    [Fact]
    public void Its_button_stays_usable_while_the_answer_is_stored() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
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

        Assert.False(app.FirstRun.IsNeeded);
    }

    [Fact]
    public async Task It_stays_when_accepting_cannot_be_stored()
    {
        using var app = await Harness.StartAsync(AppSettings.Default);
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        await app.FirstRun.AcceptCommand.ExecuteAsync(null);

        Assert.True(app.FirstRun.IsNeeded);
        Assert.Equal("The disk is full.", app.Notice.Text);
    }
}
