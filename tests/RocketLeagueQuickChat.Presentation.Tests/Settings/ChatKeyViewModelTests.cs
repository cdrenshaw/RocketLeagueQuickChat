using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Settings;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Settings;

public sealed class ChatKeyViewModelTests
{
    [Fact]
    public async Task Each_chat_shows_its_key()
    {
        using var app = await Harness.StartAsync();

        Assert.Equal(
            ["All chat key: T", "Team chat key: Y", "Party chat key: No key"],
            app.Page.ChatKeys.Keys.Select(key => key.Recorder.SpokenText));
        Assert.Equal(
            [null, null, "Party messages aren't typed until you set it."],
            app.Page.ChatKeys.Keys.Select(key => key.Caution));
        Assert.Equal(0, app.SettingsRepository.SaveCount);
    }

    [Fact]
    public async Task A_key_that_is_pressed_is_stored()
    {
        using var app = await Harness.StartAsync();
        var party = Key(app, Channel.Party);

        Press(party, VirtualKeys.U);
        await party.LastChange;

        Assert.Equal(VirtualKeys.U, app.SettingsRepository.Stored.ChannelKeys.Party);
        Assert.Equal("U", party.Recorder.Text);
        Assert.Null(party.Caution);
        Assert.Equal(1, app.SettingsRepository.SaveCount);
    }

    [Fact]
    public async Task The_same_key_again_stores_nothing()
    {
        using var app = await Harness.StartAsync();
        var all = Key(app, Channel.All);

        Press(all, VirtualKeys.T);
        await all.LastChange;

        Assert.Equal(0, app.SettingsRepository.SaveCount);
        Assert.False(all.Recorder.IsRecording);
    }

    [Theory]
    [InlineData(KeyModifiers.Control)]
    [InlineData(KeyModifiers.Alt)]
    [InlineData(KeyModifiers.Shift)]
    public async Task It_takes_no_combination(KeyModifiers modifiers)
    {
        using var app = await Harness.StartAsync();
        var party = Key(app, Channel.Party);
        party.Recorder.StartCommand.Execute(null);

        party.Recorder.Press(VirtualKeys.U, modifiers, isWindowsKeyDown: false);

        Assert.Equal(ChatKeyViewModel.ModifierMessage, party.Problem);
        Assert.True(party.Recorder.IsRecording);
    }

    [Fact]
    public async Task It_refuses_what_another_chat_or_a_quick_chat_uses_and_goes_on()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var party = Key(app, Channel.Party);

        Press(party, VirtualKeys.Y);
        Assert.Equal("Team chat uses Y. Give it a different key first.", party.Problem);

        party.Recorder.Press(VirtualKeys.F13, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Contains("\"GG\"", party.Problem, StringComparison.Ordinal);

        party.Recorder.Press(VirtualKeys.Enter, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Equal("RL Quick Chat presses Enter to send each message, so Enter can't open chat.", party.Problem);

        party.Recorder.Cancel();
        Assert.Null(party.Problem);
        Assert.Equal(0, app.SettingsRepository.SaveCount);
    }

    [Fact]
    public async Task Reset_brings_back_the_games_own_key()
    {
        using var app = await Harness.StartAsync();
        var team = Key(app, Channel.Team);
        var party = Key(app, Channel.Party);
        Press(team, VirtualKeys.U);
        await team.LastChange;
        Press(party, VirtualKeys.Space);
        await party.LastChange;

        team.ResetCommand.Execute(null);
        await team.LastChange;
        party.ResetCommand.Execute(null);
        await party.LastChange;

        Assert.Equal(ChannelKeyBindings.Default, app.SettingsRepository.Stored.ChannelKeys);
        Assert.Equal("Y", team.Recorder.Text);
        Assert.Equal("No key", party.Recorder.Text);
    }

    /// <summary>The other chat has that key now, so there the player has to start.</summary>
    [Fact]
    public async Task A_reset_that_clashes_says_so_until_something_changes()
    {
        using var app = await Harness.StartAsync();
        var all = Key(app, Channel.All);
        var team = Key(app, Channel.Team);
        Press(all, VirtualKeys.U);
        await all.LastChange;
        Press(team, VirtualKeys.T);
        await team.LastChange;

        all.ResetCommand.Execute(null);
        await all.LastChange;
        Assert.Equal("Team chat uses T. Give it a different key first.", all.Problem);
        Assert.Equal("U", all.Recorder.Text);

        // Coming back to the window changes nothing.
        app.Overview.Refresh();
        Assert.NotNull(all.Problem);

        team.ResetCommand.Execute(null);
        await team.LastChange;
        Assert.Null(all.Problem);
    }

    [Fact]
    public async Task A_key_that_cant_be_stored_goes_back_and_says_why_beside_it()
    {
        using var app = await Harness.StartAsync();
        var party = Key(app, Channel.Party);
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        Press(party, VirtualKeys.U);
        await party.LastChange;

        Assert.Equal("The disk is full.", party.Problem);
        Assert.Equal("No key", party.Recorder.Text);
        Assert.Empty(app.Notice.Text);

        Press(party, VirtualKeys.U);
        Assert.Null(party.Problem);
        await party.LastChange;
        Assert.Equal("U", party.Recorder.Text);
    }

    [Fact]
    public async Task Reset_ends_a_recording()
    {
        using var app = await Harness.StartAsync();
        var all = Key(app, Channel.All);
        all.Recorder.StartCommand.Execute(null);

        all.ResetCommand.Execute(null);
        await all.LastChange;

        Assert.False(all.Recorder.IsRecording);
        Assert.Equal(["Suspend", "Resume"], app.Hotkeys.CaptureCalls);
    }

    [Fact]
    public async Task A_refusal_comes_before_an_old_failure()
    {
        using var app = await Harness.StartAsync();
        var party = Key(app, Channel.Party);
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));
        Press(party, VirtualKeys.U);
        await party.LastChange;
        Assert.Equal("The disk is full.", party.Problem);

        party.Recorder.StartCommand.Execute(null);
        party.Recorder.Press(VirtualKeys.Y, KeyModifiers.None, isWindowsKeyDown: false);

        Assert.Equal("Team chat uses Y. Give it a different key first.", party.Problem);
    }

    [Fact]
    public async Task Reset_clears_an_old_failure()
    {
        using var app = await Harness.StartAsync();
        var party = Key(app, Channel.Party);
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));
        Press(party, VirtualKeys.U);
        await party.LastChange;
        Assert.NotNull(party.Problem);

        party.ResetCommand.Execute(null);

        Assert.Null(party.Problem);
    }

    [Fact]
    public async Task The_problem_is_announced_when_it_changes()
    {
        using var app = await Harness.StartAsync();
        var party = Key(app, Channel.Party);
        List<string?> changed = [];
        party.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        party.Recorder.StartCommand.Execute(null);
        party.Recorder.Press(VirtualKeys.Y, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Contains(nameof(ChatKeyViewModel.Problem), changed);

        party.Recorder.Cancel();
        changed.Clear();
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));
        Press(party, VirtualKeys.U);
        await party.LastChange;
        Assert.Contains(nameof(ChatKeyViewModel.Problem), changed);
    }

    private static ChatKeyViewModel Key(Harness app, Channel channel) => app.Page.ChatKeys.Keys.Single(key => key.Channel == channel);

    private static void Press(ChatKeyViewModel key, ushort virtualKey)
    {
        key.Recorder.StartCommand.Execute(null);
        key.Recorder.Press(virtualKey, KeyModifiers.None, isWindowsKeyDown: false);
    }
}
