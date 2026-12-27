using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Settings;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

/// <summary>Going between the quick chats and the settings.</summary>
public sealed class ShellPageTests
{
    [Fact]
    public async Task It_starts_with_the_quick_chats()
    {
        using var app = await Harness.StartAsync();
        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);

        app.Shell.ShowSettingsCommand.Execute(null);
        Assert.Equal(ShellPage.Settings, app.Shell.Page);

        app.Shell.ShowQuickChatsCommand.Execute(null);
        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);
    }

    [Fact]
    public async Task An_open_editor_waits_with_everything_in_it()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";

        app.Shell.ShowSettingsCommand.Execute(null);
        app.Shell.ShowQuickChatsCommand.Execute(null);

        Assert.Same(editor, app.List.Editor);
        Assert.Equal("Well played", editor.Message);
        Assert.Equal(0, app.Dialogs.AskedCount);
    }

    [Fact]
    public async Task Adding_goes_to_the_quick_chats()
    {
        using var app = await Harness.StartAsync();
        app.Shell.ShowSettingsCommand.Execute(null);

        await app.Shell.AddCommand.ExecuteAsync(null);

        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);
        Assert.NotNull(app.List.Editor);
    }

    [Fact]
    public async Task Saving_saves_only_what_is_on_screen()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Well played";

        app.Shell.ShowSettingsCommand.Execute(null);
        app.Shell.SaveCommand.Execute(null);
        await TaskOf(app);
        Assert.NotNull(app.List.Editor);
        Assert.Equal("GG", Assert.Single(app.Stored).Message);

        app.Shell.ShowQuickChatsCommand.Execute(null);
        app.Shell.SaveCommand.Execute(null);
        await TaskOf(app);
        Assert.Equal("Well played", Assert.Single(app.Stored).Message);

        // With no editor there is nothing to save.
        app.Shell.SaveCommand.Execute(null);
    }

    /// <summary>The shortcuts still arrive then.</summary>
    [Fact]
    public void While_a_question_is_on_screen_the_page_stays() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Well played";
        app.Dialogs.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.Answer = SaveChoice.Cancel;
        var leaving = app.Shell.CloseAsync();

        app.Shell.ShowSettingsCommand.Execute(null);
        app.List.Editor!.SetChannelKeyCommand.Execute(null);
        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);

        app.Dialogs.Gate.SetResult();
        Assert.Equal(WindowClosing.Stay, await leaving);
        app.Shell.ShowSettingsCommand.Execute(null);
        Assert.Equal(ShellPage.Settings, app.Shell.Page);
    });

    /// <summary>Saving behind the question would make "Don't save" a lie, and take away the editor that "Cancel" goes back to.</summary>
    [Fact]
    public void While_the_player_is_asked_whether_to_save_only_the_answer_counts() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";
        app.Dialogs.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.Answer = SaveChoice.Discard;
        var leaving = app.Shell.CloseAsync();

        app.Shell.SaveCommand.Execute(null);
        await editor.FinishSavingAsync();
        Assert.Same(editor, app.List.Editor);

        app.Dialogs.Gate.SetResult();
        Assert.Equal(WindowClosing.Hide, await leaving);
        Assert.Equal("GG", Assert.Single(app.Stored).Message);
    });

    /// <summary>A question about something that isn't on screen would make no sense.</summary>
    [Fact]
    public async Task Leaving_from_the_settings_asks_beside_the_unsaved_changes()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Well played";
        app.Shell.ShowSettingsCommand.Execute(null);
        app.Dialogs.Answer = SaveChoice.Cancel;

        Assert.Equal(WindowClosing.Stay, await app.Shell.CloseAsync());

        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);
        Assert.Equal(1, app.Dialogs.AskedCount);
    }

    [Fact]
    public async Task With_nothing_unsaved_leaving_changes_no_page()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        _ = await app.EditAsync("GG");
        app.Shell.ShowSettingsCommand.Execute(null);

        Assert.Equal(WindowClosing.Hide, await app.Shell.CloseAsync());

        Assert.Equal(ShellPage.Settings, app.Shell.Page);
    }

    /// <summary>The menu is on both pages, and what it adds is on the first.</summary>
    [Fact]
    public async Task Adding_the_examples_goes_to_them()
    {
        using var app = await Harness.StartAsync();
        app.Shell.ShowSettingsCommand.Execute(null);

        await app.Shell.AddExamplesCommand.ExecuteAsync(null);

        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);
        Assert.Equal(ExampleChats.All.Count, app.List.Cards.Count);
    }

    [Fact]
    public async Task Set_the_key_leads_to_the_settings_and_back()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Message = "GG";
        editor.Channel = Channel.Party;
        var party = Party(app);
        var wanted = 0;
        party.Wanted += (_, _) => wanted++;

        editor.SetChannelKeyCommand.Execute(null);
        Assert.Equal(ShellPage.Settings, app.Shell.Page);
        Assert.Equal(1, wanted);

        party.Recorder.StartCommand.Execute(null);
        party.Recorder.Press(VirtualKeys.U, KeyModifiers.None, isWindowsKeyDown: false);
        await party.LastChange;
        Assert.Equal(ShellPage.Settings, app.Shell.Page);

        await party.OnKeyReleasedAsync();
        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);
        Assert.Same(editor, app.List.Editor);
        Assert.Equal("GG", editor.Message);
        Assert.False(editor.IsChannelKeyMissing);
    }

    [Fact]
    public async Task A_key_the_player_sets_without_being_sent_there_leads_nowhere()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Channel = Channel.Party;
        var party = Party(app);
        editor.SetChannelKeyCommand.Execute(null);
        party.Recorder.StartCommand.Execute(null);
        party.Recorder.Cancel();

        // The second try is the player's own.
        party.Recorder.StartCommand.Execute(null);
        party.Recorder.Press(VirtualKeys.U, KeyModifiers.None, isWindowsKeyDown: false);
        await party.OnKeyReleasedAsync();

        Assert.Equal(ShellPage.Settings, app.Shell.Page);
    }

    [Fact]
    public async Task A_key_that_couldnt_be_stored_keeps_the_player_where_it_says_why()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Channel = Channel.Party;
        var party = Party(app);
        editor.SetChannelKeyCommand.Execute(null);
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        party.Recorder.StartCommand.Execute(null);
        party.Recorder.Press(VirtualKeys.U, KeyModifiers.None, isWindowsKeyDown: false);
        await party.LastChange;
        await party.OnKeyReleasedAsync();

        Assert.Equal(ShellPage.Settings, app.Shell.Page);
        Assert.Equal("The disk is full.", party.Problem);
    }

    /// <summary>The key usually comes up before it's stored.</summary>
    [Fact]
    public void A_key_that_fails_to_be_stored_after_it_came_up_keeps_the_player_there_too() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Channel = Channel.Party;
        var party = Party(app);
        editor.SetChannelKeyCommand.Execute(null);
        app.SettingsRepository.FailNext(new UserFacingException("The disk is full."));

        party.Recorder.StartCommand.Execute(null);
        party.Recorder.Press(VirtualKeys.U, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Null(party.Problem);
        await party.OnKeyReleasedAsync();

        Assert.Equal("The disk is full.", party.Problem);
        Assert.Equal(ShellPage.Settings, app.Shell.Page);
    });

    /// <summary>The player went elsewhere before it could record.</summary>
    [Fact]
    public async Task A_key_the_editor_never_got_is_forgotten_once_the_player_leaves()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Channel = Channel.Party;
        var party = Party(app);
        editor.SetChannelKeyCommand.Execute(null);
        app.Shell.ShowQuickChatsCommand.Execute(null);
        app.Shell.ShowSettingsCommand.Execute(null);

        party.Recorder.StartCommand.Execute(null);
        party.Recorder.Press(VirtualKeys.U, KeyModifiers.None, isWindowsKeyDown: false);
        await party.OnKeyReleasedAsync();

        Assert.Equal(ShellPage.Settings, app.Shell.Page);
    }

    [Fact]
    public async Task Exit_from_the_settings_asks_beside_the_unsaved_changes()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Well played";
        app.Shell.ShowSettingsCommand.Execute(null);
        app.Dialogs.Answer = SaveChoice.Cancel;

        await app.Shell.ExitCommand.ExecuteAsync(null);

        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);
        Assert.Equal(0, app.App.ExitCount);
    }

    private static ChatKeyViewModel Party(Harness app) => app.Page.ChatKeys.Keys.Single(key => key.Channel == Channel.Party);

    private static Task TaskOf(Harness app) => app.List.Editor?.SaveCommand.ExecutionTask ?? Task.CompletedTask;
}
