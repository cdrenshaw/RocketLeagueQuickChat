using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

public sealed class StatusViewModelTests
{
    [Fact]
    public async Task It_follows_the_input_thread()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        Assert.Equal("Your keys aren't working", app.Status.Title);

        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.Armed, 1, []));
        app.Ui.Run();

        Assert.Equal("Armed: Rocket League is in front", app.Status.Title);
        Assert.Equal("Armed: Rocket League is in front", app.Status.Announcement);
        Assert.Equal("1 quick chat is ready.", app.Status.Subtitle);
        Assert.Equal(StatusLevel.Active, app.Status.Level);
    }

    /// <summary>The tray is all the player sees of an app that started with Windows.</summary>
    [Fact]
    public async Task The_tray_says_what_to_do_before_the_notice_is_accepted()
    {
        using var app = await Harness.StartAsync(TestChats.Settings with { DisclosureAcceptedVersion = 0 });

        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.SetupNotFinished, 0, []));
        app.Ui.Run();

        Assert.Equal("Finish setup", app.Status.Title);
        Assert.Equal("Open to finish setup", app.Status.TrayStatus);
        Assert.Equal("RL Quick Chat: Open to finish setup", app.Status.TrayText);
    }

    [Fact]
    public async Task It_shows_the_message_being_typed_and_goes_back()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var before = app.Status.Announcement;
        List<string?> changed = [];
        app.Status.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        app.Typing.Begin(new TypingRun(Guid.NewGuid(), "GG", Channel.All));
        app.Ui.Run();
        Assert.Equal("Typing \"GG\"", app.Status.Title);
        Assert.Equal("Typing", app.Status.TrayStatus);
        Assert.Equal("RL Quick Chat: Typing", app.Status.TrayText);

        app.Typing.End();
        app.Ui.Run();
        Assert.DoesNotContain("GG", app.Status.Title, StringComparison.Ordinal);

        // The state was the same all along, so a screen reader has nothing to say.
        Assert.Equal(app.Status.Title, before);
        Assert.DoesNotContain(nameof(StatusViewModel.Announcement), changed);
    }

    /// <summary>It would flicker with every message otherwise.</summary>
    [Fact]
    public async Task The_tray_icon_stays_as_it_is_while_a_message_is_typed()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.ListeningEverywhere, 1, []));
        app.Ui.Run();
        Assert.Equal(StatusLevel.Caution, app.Status.TrayLevel);

        app.Typing.Begin(new TypingRun(Guid.NewGuid(), "GG", Channel.All));
        app.Ui.Run();
        Assert.Equal(StatusLevel.Active, app.Status.Level);
        Assert.Equal(StatusLevel.Caution, app.Status.TrayLevel);

        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.SwitchedOff, 0, []));
        app.Typing.End();
        app.Ui.Run();
        Assert.Equal(StatusLevel.Paused, app.Status.TrayLevel);
    }

    [Fact]
    public async Task The_tooltip_changes_with_the_state()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        List<string?> changed = [];
        app.Status.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        app.Typing.Begin(new TypingRun(Guid.NewGuid(), "GG", Channel.All));
        app.Ui.Run();

        Assert.Contains(nameof(StatusViewModel.TrayText), changed);
    }

    [Fact]
    public async Task The_count_is_of_quick_chats_that_can_work_not_of_hotkeys_registered_now()
    {
        using var app = await Harness.StartAsync(
            TestChats.Chat("GG", TestChats.F13),
            TestChats.Chat("Nice shot!", TestChats.F14),
            TestChats.Chat("Off", TestChats.F15, enabled: false),
            TestChats.Chat("No key"));

        // During a message only some hotkeys are registered.
        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.Armed, 1, []));
        app.Ui.Run();

        Assert.Equal("2 quick chats are ready. 1 needs attention.", app.Status.Subtitle);
    }

    [Fact]
    public async Task Both_switches_show_what_is_stored()
    {
        using var app = await Harness.StartAsync(TestChats.Settings with { IsEnabled = false, OnlyWhenGameFocused = false });

        Assert.False(app.Status.Enabled.IsOn);
        Assert.True(app.Status.ListensEverywhere.IsOn);
        Assert.Equal(0, app.SettingsRepository.SaveCount);
    }

    [Fact]
    public async Task Switching_off_is_stored()
    {
        using var app = await Harness.StartAsync();

        app.Status.Enabled.IsOn = false;
        await app.Status.Enabled.LastChange;

        Assert.False(app.SettingsRepository.Stored.IsEnabled);
        Assert.False(app.Status.Enabled.IsOn);
        Assert.Equal(0, app.SettingsRepository.CallsOffThreadPool);
    }

    [Fact]
    public async Task Listening_everywhere_is_stored_and_the_caution_turns_it_off()
    {
        using var app = await Harness.StartAsync();

        app.Status.ListensEverywhere.IsOn = true;
        await app.Status.ListensEverywhere.LastChange;
        Assert.False(app.SettingsRepository.Stored.OnlyWhenGameFocused);

        app.Status.ListenOnlyInTheGameCommand.Execute(null);
        await app.Status.ListensEverywhere.LastChange;
        Assert.True(app.SettingsRepository.Stored.OnlyWhenGameFocused);
        Assert.False(app.Status.ListensEverywhere.IsOn);
    }

    [Fact]
    public async Task A_switch_that_cannot_be_stored_goes_back_and_says_why()
    {
        using var app = await Harness.StartAsync();
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        app.Status.Enabled.IsOn = false;
        await app.Status.Enabled.LastChange;

        Assert.True(app.Status.Enabled.IsOn);
        Assert.Equal("The disk is full.", app.Notice.Text);
        Assert.Equal(NoticeLevel.Problem, app.Notice.Level);
        Assert.Empty(app.CallsLog.Entries);
    }

    [Fact]
    public async Task An_unexpected_failure_is_logged_and_told_in_general_words()
    {
        using var app = await Harness.StartAsync();
        app.SettingsRepository.FailNext(new InvalidOperationException("secret detail"));

        app.Status.Enabled.IsOn = false;
        await app.Status.Enabled.LastChange;

        Assert.DoesNotContain("secret", app.Notice.Text, StringComparison.Ordinal);
        Assert.Equal([5003], app.CallsLog.EventIds);
    }

    [Fact]
    public async Task Nothing_changes_after_dispose()
    {
        using var app = await Harness.StartAsync();
        var title = app.Status.Title;

        app.Status.Dispose();
        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.SwitchedOff, 0, []));
        app.Ui.Run();

        Assert.Equal(title, app.Status.Title);
    }
}
