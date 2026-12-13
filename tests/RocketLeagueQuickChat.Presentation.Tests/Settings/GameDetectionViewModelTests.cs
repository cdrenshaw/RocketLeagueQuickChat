using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Settings;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Settings;

public sealed class GameDetectionViewModelTests
{
    [Fact]
    public async Task It_shows_what_is_stored_and_no_window_at_first()
    {
        using var app = await Harness.StartAsync();
        var detection = app.Page.GameDetection;

        Assert.Equal("RocketLeague.exe", detection.ProcessName.Text);
        Assert.Equal("Rocket League", detection.TitlePrefix.Text);
        Assert.False(detection.HasLastWindow);
    }

    [Fact]
    public async Task It_shows_the_last_window_and_whether_that_is_the_game()
    {
        using var app = await Harness.StartAsync();
        var detection = app.Page.GameDetection;

        Use(app, TestWindows.Game);
        Assert.True(detection.HasLastWindow);
        Assert.Equal("RocketLeague.exe", detection.LastProgram);
        Assert.Equal("Rocket League", detection.LastTitle);
        Assert.Equal("GameWindow", detection.LastClass);
        Assert.Equal("Recognized as Rocket League", detection.LastVerdict);

        Use(app, TestWindows.Notepad with { Title = "" });
        Assert.Equal("No title", detection.LastTitle);
        Assert.Equal("Not recognized as Rocket League", detection.LastVerdict);
    }

    /// <summary>The window keeps its old answer until the input thread has looked again.</summary>
    [Fact]
    public async Task The_verdict_follows_the_settings_at_once()
    {
        using var app = await Harness.StartAsync();
        Use(app, TestWindows.Game);

        await CommitAsync(app.Page.GameDetection.ProcessName, "Other.exe");
        Assert.False(app.Page.GameDetection.IsLastWindowTheGame);

        await CommitAsync(app.Page.GameDetection.ProcessName, "rocketleague.EXE");
        Assert.True(app.Page.GameDetection.IsLastWindowTheGame);
    }

    [Fact]
    public async Task What_is_typed_is_checked_beside_the_box()
    {
        using var app = await Harness.StartAsync();

        await CommitAsync(app.Page.GameDetection.ProcessName, "RocketLeague");
        await CommitAsync(app.Page.GameDetection.TitlePrefix, "  ");

        Assert.Equal("A program name ends in .exe, such as RocketLeague.exe.", app.Page.GameDetection.ProcessName.Problem);
        Assert.Equal("", app.Page.GameDetection.TitlePrefix.Text);
        Assert.Null(app.Page.GameDetection.TitlePrefix.Problem);
        Assert.Equal("", app.SettingsRepository.Stored.GameDetection.TitlePrefix);
    }

    [Fact]
    public async Task The_last_window_becomes_the_game_whatever_is_in_the_boxes()
    {
        using var app = await Harness.StartAsync();
        var detection = app.Page.GameDetection;
        Use(app, TestWindows.Notepad);
        await CommitAsync(detection.ProcessName, "nothing like it");

        await detection.UseLastWindowCommand.ExecuteAsync(null);

        Assert.Equal("notepad.exe", detection.ProcessName.Text);
        Assert.Null(detection.ProcessName.Problem);
        Assert.Equal("", detection.TitlePrefix.Text);
        Assert.True(detection.IsLastWindowTheGame);
        Assert.Equal("notepad.exe", app.SettingsRepository.Stored.GameDetection.ProcessName);
    }

    /// <summary>The one the player sees on the page, not one that came to the front a moment ago.</summary>
    [Fact]
    public async Task The_window_on_the_page_is_the_one_that_is_used()
    {
        using var app = await Harness.StartAsync();
        Use(app, TestWindows.Notepad);
        app.Foreground.LastOtherWindow = TestWindows.Game;

        await app.Page.GameDetection.UseLastWindowCommand.ExecuteAsync(null);

        Assert.Equal("notepad.exe", app.SettingsRepository.Stored.GameDetection.ProcessName);
    }

    [Fact]
    public async Task With_no_window_yet_the_button_does_nothing()
    {
        using var app = await Harness.StartAsync();

        await app.Page.GameDetection.UseLastWindowCommand.ExecuteAsync(null);

        Assert.Equal(0, app.SettingsRepository.SaveCount);
        Assert.Empty(app.Notice.Text);
    }

    [Fact]
    public async Task Reset_brings_back_the_games_own_names()
    {
        using var app = await Harness.StartAsync();
        var detection = app.Page.GameDetection;
        await CommitAsync(detection.ProcessName, "Other.exe");
        await CommitAsync(detection.TitlePrefix, new string('x', 500));

        await detection.ResetCommand.ExecuteAsync(null);

        Assert.Equal(GameDetection.Default, app.SettingsRepository.Stored.GameDetection);
        Assert.Equal("RocketLeague.exe", detection.ProcessName.Text);
        Assert.Equal("Rocket League", detection.TitlePrefix.Text);
        Assert.Null(detection.TitlePrefix.Problem);
    }

    /// <summary>Typed and stored while the reset was still under way.</summary>
    [Fact]
    public void A_box_shows_what_was_stored_after_the_reset() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var detection = app.Page.GameDetection;
        await CommitAsync(detection.ProcessName, "Other.exe");

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.SettingsRepository.SaveGate = gate;
        var reset = detection.ResetCommand.ExecuteAsync(null);
        await app.SettingsRepository.SaveWaiting;
        var commit = CommitAsync(detection.TitlePrefix, "Other");
        gate.SetResult();
        await reset;
        await commit;

        Assert.Equal(("RocketLeague.exe", "Other"), (app.SettingsRepository.Stored.GameDetection.ProcessName, app.SettingsRepository.Stored.GameDetection.TitlePrefix));
        Assert.Equal("RocketLeague.exe", detection.ProcessName.Text);
        Assert.Equal("Other", detection.TitlePrefix.Text);
    });

    [Fact]
    public async Task A_window_that_cant_be_stored_says_why()
    {
        using var app = await Harness.StartAsync();
        Use(app, TestWindows.Notepad);
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        await app.Page.GameDetection.UseLastWindowCommand.ExecuteAsync(null);

        Assert.Equal("The disk is full.", app.Notice.Text);
        Assert.Equal("RocketLeague.exe", app.Page.GameDetection.ProcessName.Text);
    }

    [Fact]
    public async Task Nothing_changes_after_dispose()
    {
        using var app = await Harness.StartAsync();

        app.Page.GameDetection.Dispose();
        Use(app, TestWindows.Notepad);

        Assert.False(app.Page.GameDetection.HasLastWindow);
    }

    [Fact]
    public async Task The_verdict_is_announced_when_it_changes()
    {
        using var app = await Harness.StartAsync();
        Use(app, TestWindows.Game);
        List<string?> changed = [];
        app.Page.GameDetection.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await CommitAsync(app.Page.GameDetection.ProcessName, "Other.exe");

        Assert.Contains(nameof(GameDetectionViewModel.LastVerdict), changed);
    }

    /// <summary>Windows reports it on the input thread.</summary>
    [Fact]
    public async Task A_change_of_window_waits_for_the_ui_thread()
    {
        using var app = await Harness.StartAsync();
        app.Foreground.LastOtherWindow = TestWindows.Notepad;

        app.Foreground.SwitchTo(TestWindows.Notepad);
        Assert.False(app.Page.GameDetection.HasLastWindow);

        app.Ui.Run();
        Assert.True(app.Page.GameDetection.HasLastWindow);
    }

    /// <summary>The wait in the middle can only let a mistake through, never fail without one.</summary>
    [Fact]
    public void The_button_waits_for_changes_that_are_queued_behind_a_slow_one() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var detection = app.Page.GameDetection;
        Use(app, TestWindows.Notepad);
        app.SettingsRepository.SaveGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        detection.ProcessName.Text = "First.exe";
        detection.ProcessName.CommitCommand.Execute(null);
        detection.ProcessName.Text = "Second.exe";
        detection.ProcessName.CommitCommand.Execute(null);

        var use = detection.UseLastWindowCommand.ExecuteAsync(null);
        await Task.Delay(100);
        app.SettingsRepository.SaveGate.SetResult();
        await use;
        await detection.ProcessName.LastChange;

        Assert.Equal("notepad.exe", app.SettingsRepository.Stored.GameDetection.ProcessName);
        Assert.Equal("notepad.exe", detection.ProcessName.Text);
    });

    private static void Use(Harness app, Application.Input.ForegroundWindow window)
    {
        app.Foreground.LastOtherWindow = window;
        app.Foreground.SwitchTo(window);
        app.Ui.Run();
    }

    private static Task CommitAsync(TextSettingViewModel setting, string text)
    {
        setting.Text = text;
        setting.CommitCommand.Execute(null);
        return setting.LastChange;
    }
}
