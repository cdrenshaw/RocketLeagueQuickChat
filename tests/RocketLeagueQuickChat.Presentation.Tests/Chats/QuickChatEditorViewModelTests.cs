using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Chats;

public sealed class QuickChatEditorViewModelTests
{
    // Saving

    [Fact]
    public async Task Saving_a_new_quick_chat_stores_it_and_closes_the_editor()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Message = "  GG go!  ";
        editor.Channel = Channel.Team;
        editor.Key.Chord = TestChats.F13;

        await editor.SaveCommand.ExecuteAsync(null);

        var chat = Assert.Single(app.Stored);
        Assert.Equal(("GG go!", Channel.Team, TestChats.F13), (chat.Message, chat.Channel, chat.Trigger));
        Assert.True(chat.IsEnabled);
        Assert.Null(app.List.Editor);
        Assert.Equal("GG go!", Assert.Single(app.List.Cards).Message);
    }

    [Fact]
    public async Task The_cards_switch_survives_a_save()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var editor = await app.EditAsync("GG");
        app.Card("GG").Enabled.IsOn = false;
        await app.Card("GG").Enabled.LastChange;

        editor.Message = "Well played";
        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal("Well played", app.Stored[0].Message);
        Assert.False(app.Stored[0].IsEnabled);
    }

    [Fact]
    public async Task An_empty_message_is_only_mentioned_when_it_is_due()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        var focus = Focus(editor);
        Assert.Null(editor.MessageProblem);

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal("Type a message.", editor.MessageProblem);
        Assert.Equal([EditorField.Message], focus);
        Assert.DoesNotContain("SaveAsync", app.Repository.Calls);
        Assert.Same(editor, app.List.Editor);

        editor.Message = "GG";
        Assert.Null(editor.MessageProblem);
        editor.Message = "";
        Assert.Equal("Type a message.", editor.MessageProblem);
    }

    [Fact]
    public async Task A_key_that_got_taken_is_explained_beside_the_key()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var editor = await app.AddAsync();
        editor.Message = "Thanks!";
        editor.Key.Chord = TestChats.F13;
        var focus = Focus(editor);

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal("F13 is already used by \"GG\".", editor.KeyProblem);
        Assert.Null(editor.MessageProblem);
        Assert.Null(editor.GeneralProblem);
        Assert.Equal([EditorField.Key], focus);

        editor.Key.Chord = TestChats.F14;
        Assert.Null(editor.KeyProblem);
    }

    [Fact]
    public async Task A_failure_that_belongs_to_no_field_is_shown_by_itself()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Message = "GG";

        app.Repository.FailNext(new UserFacingException("The disk is full."));
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal("The disk is full.", editor.GeneralProblem);
        Assert.Empty(app.CallsLog.Entries);

        app.Repository.FailNext(new InvalidOperationException("secret detail"));
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal(ServiceCalls.UnexpectedMessage, editor.GeneralProblem);
        Assert.Equal([5003], app.CallsLog.EventIds);

        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Null(app.List.Editor);
    }

    [Fact]
    public async Task A_key_another_app_holds_keeps_the_editor_open_to_say_so()
    {
        using var app = await Harness.StartAsync();
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        var editor = await app.AddAsync();
        editor.Message = "GG";
        editor.Key.Chord = TestChats.F13;

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Same(editor, app.List.Editor);
        Assert.StartsWith("Saved. Another app is using F13", editor.SavedWarning, StringComparison.Ordinal);
        Assert.True(editor.IsExisting);
        Assert.Equal("Edit quick chat", editor.Heading);
        Assert.False(editor.IsDirty);
        Assert.True(app.Card("GG").IsBeingEdited);

        // It may still be chosen again: it's this quick chat's own key now.
        editor.Key.StartCommand.Execute(null);
        editor.Key.Press(VirtualKeys.F13, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Null(editor.Key.Refusal);
        Assert.False(editor.Key.IsRecording);

        // Trying another key changes the same quick chat rather than adding a second one.
        editor.Key.Chord = TestChats.F14;
        Assert.Null(editor.SavedWarning);
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal(TestChats.F14, Assert.Single(app.Stored).Trigger);
        Assert.Null(app.List.Editor);
    }

    [Fact]
    public async Task Once_the_other_app_lets_go_of_the_key_the_warning_goes_too()
    {
        using var app = await Harness.StartAsync();
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        var editor = await app.AddAsync();
        editor.Message = "GG";
        editor.Key.Chord = TestChats.F13;
        await editor.SaveCommand.ExecuteAsync(null);

        await app.Shell.RefreshAsync();
        Assert.NotNull(editor.SavedWarning);

        app.Hotkeys.ProbeResults.Clear();
        await app.Shell.RefreshAsync();
        Assert.Null(app.Card("GG").Problem);
        Assert.Null(editor.SavedWarning);
    }

    /// <summary>The last check knows only the key it had before, and that one is free now as far as this editor can tell.</summary>
    [Fact]
    public async Task A_warning_about_a_new_key_outlives_what_the_last_check_saw()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        app.Hotkeys.ProbeResults[TestChats.F14] = ProbeResult.InUse;
        await app.Overview.CheckKeysAsync();
        var editor = await app.EditAsync("GG");
        editor.Key.Chord = TestChats.F14;

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Same(editor, app.List.Editor);
        Assert.StartsWith("Saved. Another app is using F14", editor.SavedWarning, StringComparison.Ordinal);
    }

    /// <summary>The warning is there to be read, so the second press must neither save again nor close the editor.</summary>
    [Fact]
    public void A_second_press_during_a_save_is_ignored() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        var editor = await app.AddAsync();
        editor.Message = "GG";
        editor.Key.Chord = TestChats.F13;
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var save = editor.SaveCommand.ExecuteAsync(null);
        Assert.True(editor.SaveCommand.CanExecute(null));
        await editor.SaveCommand.ExecuteAsync(null);
        app.Repository.Gate.SetResult();
        await save;

        Assert.Single(app.Repository.Calls, "SaveAsync");
        Assert.Same(editor, app.List.Editor);
        Assert.StartsWith("Saved. Another app is using F13", editor.SavedWarning, StringComparison.Ordinal);
    });

    [Fact]
    public async Task A_warning_already_under_the_key_is_not_repeated()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Message = "GG";
        editor.Key.Chord = new KeyChord(VirtualKeys.Space);
        Assert.Contains("Space only types this quick chat", editor.KeyWarning, StringComparison.Ordinal);

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Null(app.List.Editor);
    }

    [Fact]
    public void Edits_made_while_saving_are_kept() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Message = "GG";
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var save = editor.SaveCommand.ExecuteAsync(null);
        editor.Message = "GG go!";
        app.Repository.Gate.SetResult();
        await save;

        Assert.Same(editor, app.List.Editor);
        Assert.True(editor.IsDirty);
        Assert.True(editor.IsExisting);
        Assert.Equal("GG", Assert.Single(app.Stored).Message);

        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal("GG go!", Assert.Single(app.Stored).Message);
    });

    [Fact]
    public void Closing_during_a_save_waits_for_it_and_asks_nothing() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Message = "GG";
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var save = editor.SaveCommand.ExecuteAsync(null);
        var close = app.List.TryCloseEditorAsync();
        Assert.False(close.IsCompleted);
        app.Repository.Gate.SetResult();

        Assert.True(await close);
        await save;
        Assert.Null(app.List.Editor);
        Assert.Equal(0, app.Dialogs.AskedCount);
        Assert.False(app.Notice.IsOpen);
        _ = Assert.Single(app.Stored);
    });

    [Fact]
    public void A_warning_from_a_save_the_player_did_not_wait_for_becomes_a_notice() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        var editor = await app.AddAsync();
        editor.Message = "GG";
        editor.Key.Chord = TestChats.F13;
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var save = editor.SaveCommand.ExecuteAsync(null);
        var close = app.List.TryCloseEditorAsync();
        app.Repository.Gate.SetResult();

        Assert.True(await close);
        await save;
        Assert.StartsWith("\"GG\": Saved. Another app is using F13", app.Notice.Text, StringComparison.Ordinal);
        Assert.True(app.Notice.IsOpen);
    });

    [Fact]
    public async Task A_warning_already_read_in_the_editor_is_not_repeated_as_a_notice()
    {
        using var app = await Harness.StartAsync();
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        var editor = await app.AddAsync();
        editor.Message = "GG";
        editor.Key.Chord = TestChats.F13;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.NotNull(editor.SavedWarning);

        Assert.True(await app.List.TryCloseEditorAsync());

        Assert.False(app.Notice.IsOpen);
    }

    [Fact]
    public async Task Saving_stops_a_recording()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Key.StartCommand.Execute(null);

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["Suspend", "Resume"], app.Hotkeys.CaptureCalls);
    }

    // What it says while the player types

    [Fact]
    public async Task The_counter_counts_what_would_be_saved()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        Assert.Equal("0 / 250", editor.Counter);

        editor.Message = " GG ";
        Assert.Equal("2 / 250", editor.Counter);
        Assert.StartsWith("Takes", editor.EstimateText, StringComparison.Ordinal);

        editor.Message = new string('x', 251);
        Assert.Equal("251 / 250", editor.Counter);
        Assert.Equal("Keep it to 250 characters or fewer.", editor.MessageProblem);
        Assert.Null(editor.EstimateText);
    }

    [Fact]
    public async Task Characters_the_layout_cannot_type_are_named_but_can_be_saved()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();

        editor.Message = "Olé";
        Assert.Equal("Your keyboard layout (US) can't type 'é'.", editor.TypingProblem);
        Assert.Null(editor.MessageProblem);

        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Olé", Assert.Single(app.Stored).Message);
    }

    [Fact]
    public async Task It_says_which_key_opens_the_chat()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        Assert.Equal("Opens with T in Rocket League.", editor.ChannelHint);
        Assert.False(editor.IsChannelKeyMissing);

        editor.Channel = Channel.Party;
        Assert.Equal("Party chat has no key yet, so this quick chat won't type.", editor.ChannelHint);
        Assert.True(editor.IsChannelKeyMissing);

        _ = await app.Settings.SetChannelKeyAsync(Channel.Party, VirtualKeys.U, Harness.Token);
        app.Ui.Run();
        Assert.Equal("Opens with U in Rocket League.", editor.ChannelHint);
        Assert.False(editor.IsChannelKeyMissing);
    }

    /// <summary>It's stored, and its key is still being checked, so the editor doesn't know its id yet.</summary>
    [Fact]
    public void A_new_quick_chat_never_clashes_with_itself() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Message = "GG";
        editor.Key.Chord = TestChats.F13;
        app.Hotkeys.ProbeGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var save = editor.SaveCommand.ExecuteAsync(null);
        while (app.Ui.Pending == 0)
        {
            await Task.Delay(1, Harness.Token);
        }

        app.Ui.Run();
        Assert.Equal("GG", Assert.Single(app.List.Cards).Message);
        Assert.Null(editor.KeyProblem);

        app.Hotkeys.ProbeGate.SetResult();
        await save;
        Assert.Null(app.List.Editor);
    });

    /// <summary>The player may change it on the other page while this editor is open.</summary>
    [Fact]
    public async Task A_chat_key_that_changes_is_compared_with_this_key_again()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Key.Chord = new KeyChord(VirtualKeys.U);
        Assert.Null(editor.KeyProblem);

        _ = await app.Settings.SetChannelKeyAsync(Channel.Party, VirtualKeys.U, Harness.Token);
        app.Ui.Run();
        Assert.Contains("Party chat", editor.KeyProblem, StringComparison.Ordinal);

        _ = await app.Settings.SetChannelKeyAsync(Channel.Party, null, Harness.Token);
        app.Ui.Run();
        Assert.Null(editor.KeyProblem);
    }

    [Fact]
    public async Task Enter_cant_be_its_key()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Key.StartCommand.Execute(null);

        editor.Key.Press(VirtualKeys.Enter, KeyModifiers.None, isWindowsKeyDown: false);

        Assert.Equal("RL Quick Chat presses Enter to send each message, so Enter can't be a quick chat key.", editor.Key.Refusal);
        Assert.True(editor.Key.IsRecording);
    }

    // Unsaved changes

    [Fact]
    public async Task Only_real_changes_count_as_unsaved()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var editor = await app.EditAsync("GG");
        Assert.False(editor.IsDirty);

        editor.Message = "GG ";
        Assert.False(editor.IsDirty);
        editor.Message = "GG!";
        Assert.True(editor.IsDirty);
        editor.Message = "GG";

        editor.Channel = Channel.Team;
        Assert.True(editor.IsDirty);
        editor.Channel = Channel.All;

        editor.Key.ClearCommand.Execute(null);
        Assert.True(editor.IsDirty);
        editor.Key.Chord = TestChats.F13;
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public async Task Its_own_key_is_not_taken_and_another_quick_chats_is()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13), TestChats.Chat("Other", TestChats.F14));
        var editor = await app.EditAsync("GG");
        editor.Key.StartCommand.Execute(null);

        editor.Key.Press(TestChats.F14.Key, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Equal("F14 is already used by \"Other\".", editor.Key.Refusal);

        editor.Key.Press(VirtualKeys.T, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Contains("opens All chat", editor.Key.Refusal, StringComparison.Ordinal);

        editor.Key.Press(TestChats.F13.Key, KeyModifiers.None, isWindowsKeyDown: false);
        Assert.Equal(TestChats.F13, editor.Key.Chord);
        Assert.False(editor.IsDirty);
    }

    private static List<EditorField> Focus(QuickChatEditorViewModel editor)
    {
        List<EditorField> focus = [];
        editor.FocusRequested += (_, field) => focus.Add(field);
        return focus;
    }
}
