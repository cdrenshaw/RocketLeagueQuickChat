using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Typing;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Settings;

public sealed class TypingSettingsViewModelTests
{
    [Fact]
    public async Task It_shows_what_is_stored()
    {
        using var app = await Harness.StartAsync();
        var typing = app.Page.Typing;

        Assert.Equal("25", typing.ChatOpenWait.Text);
        Assert.Equal("10", typing.BatchPause.Text);
        Assert.True(typing.FastTyping.IsOn);
        Assert.Equal(0, app.SettingsRepository.SaveCount);
    }

    [Fact]
    public async Task Each_one_is_stored_on_its_own()
    {
        using var app = await Harness.StartAsync();
        var typing = app.Page.Typing;

        await CommitAsync(typing.ChatOpenWait, " 0040 ");
        await CommitAsync(typing.BatchPause, "15");
        typing.FastTyping.IsOn = false;
        await typing.FastTyping.LastChange;

        Assert.Equal(TypingSettings.Create(40, 15, pressesOnly: false).Value, app.SettingsRepository.Stored.Typing);
        Assert.Equal("40", typing.ChatOpenWait.Text);
        Assert.False(typing.FastTyping.IsOn);
    }

    [Theory]
    [InlineData("1001")]
    [InlineData("-5")]
    [InlineData("12.5")]
    [InlineData("1,000")]
    [InlineData("fast")]
    [InlineData("")]
    [InlineData("99999999999")]
    public async Task What_isnt_a_wait_says_what_is(string text)
    {
        using var app = await Harness.StartAsync();

        await CommitAsync(app.Page.Typing.ChatOpenWait, text);

        Assert.Equal("Wait for chat to open: use 0 to 1000 ms.", app.Page.Typing.ChatOpenWait.Problem);
        Assert.Equal(text, app.Page.Typing.ChatOpenWait.Text);
        Assert.Equal(TypingSettings.Default, app.SettingsRepository.Stored.Typing);
    }

    [Fact]
    public async Task Reset_brings_back_the_defaults_whatever_is_in_the_boxes()
    {
        using var app = await Harness.StartAsync();
        var typing = app.Page.Typing;
        await CommitAsync(typing.ChatOpenWait, "40");
        await CommitAsync(typing.BatchPause, "too long");
        typing.FastTyping.IsOn = false;

        await typing.ResetCommand.ExecuteAsync(null);

        Assert.Equal(TypingSettings.Default, app.SettingsRepository.Stored.Typing);
        Assert.Equal("25", typing.ChatOpenWait.Text);
        Assert.Equal("10", typing.BatchPause.Text);
        Assert.Null(typing.BatchPause.Problem);
        Assert.True(typing.FastTyping.IsOn);
    }

    /// <summary>The box is left by the click on the button, so its text is still on the way.</summary>
    [Fact]
    public void Reset_wins_over_the_box_that_was_left_for_it() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var typing = app.Page.Typing;
        typing.ChatOpenWait.Text = "40";
        typing.ChatOpenWait.CommitCommand.Execute(null);

        await typing.ResetCommand.ExecuteAsync(null);

        Assert.Equal(TypingSettings.Default, app.SettingsRepository.Stored.Typing);
        Assert.Equal("25", typing.ChatOpenWait.Text);
    });

    /// <summary>Typed and stored while the reset was still under way.</summary>
    [Fact]
    public void A_box_shows_what_was_stored_after_the_reset() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var typing = app.Page.Typing;
        await CommitAsync(typing.ChatOpenWait, "40");

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.SettingsRepository.SaveGate = gate;
        var reset = typing.ResetCommand.ExecuteAsync(null);
        await app.SettingsRepository.SaveWaiting;
        var commit = CommitAsync(typing.BatchPause, "50");
        gate.SetResult();
        await reset;
        await commit;

        Assert.Equal(TypingSettings.Create(25, 50, pressesOnly: true).Value, app.SettingsRepository.Stored.Typing);
        Assert.Equal("25", typing.ChatOpenWait.Text);
        Assert.Equal("50", typing.BatchPause.Text);
    });

    [Fact]
    public async Task A_reset_that_fails_leaves_the_boxes_alone_and_says_why()
    {
        using var app = await Harness.StartAsync();
        await CommitAsync(app.Page.Typing.BatchPause, "40");
        app.Page.Typing.ChatOpenWait.Text = "4";
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        await app.Page.Typing.ResetCommand.ExecuteAsync(null);

        Assert.Equal("4", app.Page.Typing.ChatOpenWait.Text);
        Assert.Equal("40", app.Page.Typing.BatchPause.Text);
        Assert.Equal("The disk is full.", app.Notice.Text);
    }

    [Fact]
    public async Task Fast_typing_that_cant_be_stored_goes_back()
    {
        using var app = await Harness.StartAsync(TestChats.Settings);
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        app.Page.Typing.FastTyping.IsOn = false;
        await app.Page.Typing.FastTyping.LastChange;

        Assert.True(app.Page.Typing.FastTyping.IsOn);
        Assert.Equal("The disk is full.", app.Notice.Text);
    }

    [Fact]
    public async Task Fast_typing_stays_off_once_it_is_stored()
    {
        using var app = await Harness.StartAsync();

        app.Page.Typing.FastTyping.IsOn = false;
        await app.Page.Typing.FastTyping.LastChange;

        Assert.False(app.Page.Typing.FastTyping.IsOn);
    }

    [Fact]
    public async Task Blanks_around_a_wait_are_fine_and_separators_are_not()
    {
        using var app = await Harness.StartAsync();

        await CommitAsync(app.Page.Typing.ChatOpenWait, " 40 ");

        Assert.Equal(40, app.SettingsRepository.Stored.Typing.ChatOpenWaitMs);
        Assert.Null(app.Page.Typing.ChatOpenWait.Problem);

        await CommitAsync(app.Page.Typing.ChatOpenWait, "1,000");

        Assert.Equal(40, app.SettingsRepository.Stored.Typing.ChatOpenWaitMs);
        Assert.NotNull(app.Page.Typing.ChatOpenWait.Problem);
    }

    /// <summary>The wait in the middle can only let a mistake through, never fail without one.</summary>
    [Fact]
    public void Reset_waits_for_changes_that_are_queued_behind_a_slow_one() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var typing = app.Page.Typing;
        app.SettingsRepository.SaveGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        typing.FastTyping.IsOn = false;
        typing.FastTyping.IsOn = true;
        typing.FastTyping.IsOn = false;

        var reset = typing.ResetCommand.ExecuteAsync(null);
        await Task.Delay(100);
        app.SettingsRepository.SaveGate.SetResult();
        await reset;
        await typing.FastTyping.LastChange;

        Assert.Equal(TypingSettings.Default, app.SettingsRepository.Stored.Typing);
        Assert.True(typing.FastTyping.IsOn);
    });

    private static Task CommitAsync(TextSettingViewModel setting, string text)
    {
        setting.Text = text;
        setting.CommitCommand.Execute(null);
        return setting.LastChange;
    }
}
