using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

public sealed class ShellViewModelTests
{
    [Fact]
    public async Task Open_shows_the_window()
    {
        using var app = await Harness.StartAsync();

        app.Shell.OpenCommand.Execute(null);

        Assert.Equal(1, app.App.ShowCount);
    }

    [Fact]
    public async Task Exit_ends_the_app_without_showing_anything()
    {
        using var app = await Harness.StartAsync();

        await app.Shell.ExitCommand.ExecuteAsync(null);

        Assert.Equal(1, app.App.ExitCount);
        Assert.Equal(0, app.App.ShowCount);
        Assert.Equal(0, app.Dialogs.AskedCount);
    }

    [Theory]
    [InlineData(SaveChoice.Cancel, 0)]
    [InlineData(SaveChoice.Discard, 1)]
    [InlineData(SaveChoice.Save, 1)]
    public async Task Exit_with_unsaved_changes_shows_the_window_and_asks(SaveChoice answer, int exits)
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";
        app.Dialogs.Answer = answer;

        await app.Shell.ExitCommand.ExecuteAsync(null);

        Assert.Equal(1, app.App.ShowCount);
        Assert.Equal(1, app.Dialogs.AskedCount);
        Assert.Equal(exits, app.App.ExitCount);
        Assert.Equal(answer == SaveChoice.Save ? "Well played" : "GG", Assert.Single(app.Stored).Message);
    }

    /// <summary>Closing the window asked first, and then the player chose Exit in the tray menu.</summary>
    [Theory]
    [InlineData(SaveChoice.Cancel, 0)]
    [InlineData(SaveChoice.Discard, 1)]
    [InlineData(SaveChoice.Save, 1)]
    public void Exit_while_the_question_is_open_goes_by_its_answer(SaveChoice answer, int exits) => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Well played";
        app.Dialogs.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.Answer = answer;
        var close = app.List.TryCloseEditorAsync();

        // For the question itself, and again for a player who looks for it after choosing Exit.
        Assert.Equal(1, app.App.ShowCount);
        var exit = app.Shell.ExitCommand.ExecuteAsync(null);
        Assert.Equal(2, app.App.ShowCount);
        Assert.Equal(0, app.App.ExitCount);
        app.Dialogs.Gate.SetResult();
        await exit;

        Assert.Equal(answer != SaveChoice.Cancel, await close);
        Assert.Equal(exits, app.App.ExitCount);
        Assert.Equal(1, app.Dialogs.AskedCount);
        Assert.Equal(exits == 0, app.List.Editor is not null);
        Assert.Equal(answer == SaveChoice.Save ? "Well played" : "GG", Assert.Single(app.Stored).Message);
    });

    /// <summary>An answer that kept the editor open earlier says nothing about this time.</summary>
    [Fact]
    public async Task Exit_asks_again_after_an_earlier_cancel()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Well played";
        app.Dialogs.Answer = SaveChoice.Cancel;
        Assert.False(await app.List.TryCloseEditorAsync());

        app.Dialogs.Answer = SaveChoice.Discard;
        await app.Shell.ExitCommand.ExecuteAsync(null);

        Assert.Equal(2, app.Dialogs.AskedCount);
        Assert.Equal(1, app.App.ExitCount);
    }

    // Closing the window

    [Theory]
    [InlineData(false, WindowClosing.Hide)]
    [InlineData(true, WindowClosing.Exit)]
    public async Task The_first_close_says_that_the_app_goes_on(bool wantsToExit, WindowClosing expected)
    {
        using var app = await Harness.StartAsync();
        app.Dialogs.CloseNotice = () => Task.FromResult(wantsToExit);

        Assert.Equal(expected, await app.Shell.CloseAsync());

        Assert.Equal(["close notice"], app.Dialogs.Asked);
        Assert.True(app.SettingsRepository.Stored.CloseNoticeShown);

        // A window can be closed from the taskbar while it's minimized.
        Assert.Equal(1, app.App.ShowCount);
    }

    [Fact]
    public async Task It_is_said_only_once()
    {
        using var app = await Harness.StartAsync();
        _ = await app.Shell.CloseAsync();

        Assert.Equal(WindowClosing.Hide, await app.Shell.CloseAsync());

        Assert.Equal(["close notice"], app.Dialogs.Asked);
    }

    [Fact]
    public async Task It_stays_said_in_the_next_run()
    {
        using var app = await Harness.StartAsync(TestChats.Settings with { CloseNoticeShown = true });

        Assert.Equal(WindowClosing.Hide, await app.Shell.CloseAsync());

        Assert.Empty(app.Dialogs.Asked);
        Assert.Equal(0, app.App.ShowCount);
    }

    /// <summary>Going back to the editor isn't closing, so the notice waits for the close that comes later.</summary>
    [Theory]
    [InlineData(SaveChoice.Cancel, WindowClosing.Stay, "save")]
    [InlineData(SaveChoice.Discard, WindowClosing.Hide, "save|close notice")]
    public async Task Unsaved_changes_come_before_the_notice(SaveChoice answer, WindowClosing expected, string asked)
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Well played";
        app.Dialogs.Answer = answer;

        Assert.Equal(expected, await app.Shell.CloseAsync());

        Assert.Equal(asked.Split('|'), app.Dialogs.Asked);
    }

    [Fact]
    public void Closing_again_while_something_is_asked_only_brings_the_question_back() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.CloseNotice = () => gate.Task;
        var first = app.Shell.CloseAsync();

        Assert.Equal(WindowClosing.Stay, await app.Shell.CloseAsync());

        Assert.Equal(["close notice"], app.Dialogs.Asked);
        Assert.Equal(2, app.App.ShowCount);
        gate.SetResult(false);
        Assert.Equal(WindowClosing.Hide, await first);
    });

    /// <summary>Nothing works before that, so there is nothing to keep in the tray.</summary>
    [Fact]
    public async Task Closing_before_setup_is_finished_ends_the_app()
    {
        using var app = await Harness.StartAsync(TestChats.Settings with { DisclosureAcceptedVersion = 0 });

        Assert.Equal(WindowClosing.Exit, await app.Shell.CloseAsync());

        Assert.Empty(app.Dialogs.Asked);
        Assert.False(app.SettingsRepository.Stored.CloseNoticeShown);
    }

    /// <summary>They'll learn it the next time.</summary>
    [Fact]
    public async Task A_notice_that_cannot_be_stored_still_closes_the_window()
    {
        using var app = await Harness.StartAsync();
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        Assert.Equal(WindowClosing.Hide, await app.Shell.CloseAsync());

        Assert.Equal("The disk is full.", app.Notice.Text);
        Assert.False(app.SettingsRepository.Stored.CloseNoticeShown);
    }

    [Fact]
    public async Task Coming_back_reads_the_keyboard_layout_again()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Layouts.Clear();
        app.Foreground.LastOtherWindow = TestWindows.Game;

        await app.Shell.RefreshAsync();

        Assert.Equal([TestWindows.Game.ThreadId], app.Layouts.ThreadIds);
    }

    [Fact]
    public async Task Coming_back_checks_the_keys_again()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;

        await app.Shell.RefreshAsync();
        Assert.Equal("Another app is using F13.", app.Card("GG").Problem);

        app.Hotkeys.ProbeResults.Clear();
        await app.Shell.RefreshAsync();
        Assert.Null(app.Card("GG").Problem);
    }
}
