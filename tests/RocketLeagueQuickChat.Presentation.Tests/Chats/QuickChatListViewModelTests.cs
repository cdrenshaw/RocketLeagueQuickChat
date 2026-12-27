using System.Collections.Specialized;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Chats;

public sealed class QuickChatListViewModelTests
{
    // The examples

    [Fact]
    public async Task The_examples_come_in_ready_to_use()
    {
        using var app = await Harness.StartAsync();
        List<string?> focused = [];
        app.List.FocusRequested += (_, card) => focused.Add(card?.Message);

        await app.List.AddExamplesCommand.ExecuteAsync(null);

        Assert.Equal(
            [
                "F1, All chat, Problem., on",
                "F2, All chat, Oops, quick chat!, on",
                "F3, All chat, Kobe!, on",
                "F4, All chat, This is Fortnite!, on",
                "F5, Team chat, Spanish!, on",
            ],
            app.List.Cards.Select(c => c.Name));
        Assert.Equal("Added 5 examples.", app.Notice.Text);
        Assert.Equal("Problem.", Assert.Single(focused));
        Assert.Equal(
            "F1 types \"Problem.\" in All chat. F2 types \"Oops, quick chat!\" in All chat. F3 types \"Kobe!\" in All chat. "
            + "F4 types \"This is Fortnite!\" in All chat. F5 types \"Spanish!\" in Team chat.",
            app.List.ExamplesText);
    }

    [Fact]
    public async Task Examples_that_are_there_are_not_added_again()
    {
        using var app = await Harness.StartAsync();
        await app.List.AddExamplesCommand.ExecuteAsync(null);

        await app.List.AddExamplesCommand.ExecuteAsync(null);

        Assert.Equal(ExampleChats.All.Count, app.Stored.Count);
        Assert.Equal("The examples are in your list already.", app.Notice.Text);
    }

    [Fact]
    public async Task An_example_whose_key_is_taken_says_what_is_left_to_do()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", new KeyChord(VirtualKeys.F1)));

        await app.List.AddExamplesCommand.ExecuteAsync(null);
        app.Time.Advance(TimeSpan.FromMinutes(5));
        app.Ui.Run();

        Assert.Equal($"Added {ExampleChats.All.Count} examples. \"Problem.\" needs a key, because F1 is taken.", app.Notice.Text);
        Assert.True(app.Notice.IsOpen);
        Assert.Equal("No key, All chat, Problem., on", app.Card("Problem.").Name);
    }

    [Fact]
    public async Task Examples_that_cannot_be_stored_say_why()
    {
        using var app = await Harness.StartAsync();
        app.Repository.FailNext(new UserFacingException("The disk is full."));

        await app.List.AddExamplesCommand.ExecuteAsync(null);

        Assert.Equal((NoticeLevel.Problem, "The disk is full."), (app.Notice.Level, app.Notice.Text));
        Assert.True(app.List.IsEmpty);
    }

    /// <summary>A double-click. The second press would only find the examples there, and take away what the first one says.</summary>
    [Fact]
    public void Pressing_it_twice_adds_the_examples_once() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync();
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = app.List.AddExamplesCommand.ExecuteAsync(null);
        await app.List.AddExamplesCommand.ExecuteAsync(null);
        app.Repository.Gate.SetResult();
        await first;

        Assert.Equal(ExampleChats.All.Count, app.Stored.Count);
        Assert.Equal($"Added {ExampleChats.All.Count} examples.", app.Notice.Text);
    });

    // Cards

    [Fact]
    public async Task Cards_show_the_quick_chats_in_order()
    {
        using var app = await Harness.StartAsync(
            TestChats.Chat("Second", sortOrder: 1),
            TestChats.Chat("First", TestChats.F13, Channel.Team, sortOrder: 0));

        Assert.Equal(["First", "Second"], app.List.Cards.Select(c => c.Message));
        Assert.Equal("F13, Team chat, First, on", app.List.Cards[0].Name);
        Assert.True(app.List.Cards[0].HasKey);
        Assert.Equal("No key, All chat, Second, on", app.List.Cards[1].Name);
        Assert.False(app.List.Cards[1].HasKey);
        Assert.False(app.List.IsEmpty);
    }

    [Fact]
    public async Task Cards_stay_the_same_cards_through_a_change()
    {
        var first = TestChats.Chat("First", sortOrder: 0);
        using var app = await Harness.StartAsync(first, TestChats.Chat("Second", sortOrder: 1));
        var cards = app.List.Cards.ToArray();
        List<NotifyCollectionChangedAction> changes = [];
        app.List.Cards.CollectionChanged += (_, e) => changes.Add(e.Action);

        _ = await app.Service.SaveAsync(new QuickChatDraft(first.Id, "Renamed", Channel.Team, TestChats.F13), Harness.Token);
        app.Ui.Run();

        Assert.Equal(cards, app.List.Cards);
        Assert.Equal("Renamed", cards[0].Message);
        Assert.Equal("F13", cards[0].KeyText);
        Assert.Empty(changes);
    }

    [Fact]
    public async Task A_cards_name_says_whether_it_is_on()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var card = app.Card("GG");
        List<string?> changed = [];
        card.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        card.Enabled.IsOn = false;
        await card.Enabled.LastChange;

        Assert.Equal("F13, All chat, GG, off", card.Name);
        Assert.Contains(nameof(QuickChatCardViewModel.Name), changed);
    }

    [Fact]
    public async Task A_card_switch_is_stored_and_goes_back_if_it_cannot_be()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var card = app.Card("GG");

        card.Enabled.IsOn = false;
        await card.Enabled.LastChange;
        Assert.False(app.Stored[0].IsEnabled);

        app.Repository.FailNext(new UserFacingException("The disk is full."));
        card.Enabled.IsOn = true;
        await card.Enabled.LastChange;
        Assert.False(card.Enabled.IsOn);
        Assert.Equal("The disk is full.", app.Notice.Text);
    }

    [Fact]
    public async Task There_is_room_for_two_hundred()
    {
        using var app = await Harness.StartAsync([.. Enumerable.Range(0, QuickChatSet.MaxCount).Select(i => TestChats.Chat($"Chat {i}", sortOrder: i))]);

        await app.List.AddCommand.ExecuteAsync(null);
        Assert.Null(app.List.Editor);
        Assert.Equal("You can have up to 200 quick chats.", app.Notice.Text);

        await app.Card("Chat 7").DeleteCommand.ExecuteAsync(null);
        Assert.NotNull(await app.AddAsync());
    }

    // Adding and editing

    [Fact]
    public async Task Add_opens_an_empty_editor_that_records_once_shown()
    {
        using var app = await Harness.StartAsync();
        Assert.True(app.List.IsEmpty);

        var editor = await app.AddAsync();

        Assert.Equal("New quick chat", editor.Heading);
        Assert.False(editor.IsExisting);
        Assert.True(editor.Key.RecordWhenShown);
        Assert.False(editor.Key.IsRecording);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public async Task Editing_opens_the_quick_chat_and_marks_its_card()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13, Channel.Team), TestChats.Chat("Other"));

        var editor = await app.EditAsync("GG");

        Assert.Equal("Edit quick chat", editor.Heading);
        Assert.Equal("GG", editor.Message);
        Assert.Equal(Channel.Team, editor.Channel);
        Assert.Equal(TestChats.F13, editor.Key.Chord);
        Assert.False(editor.Key.RecordWhenShown);
        Assert.True(app.Card("GG").IsBeingEdited);
        Assert.False(app.Card("Other").IsBeingEdited);
    }

    [Fact]
    public async Task Clicking_the_card_being_edited_changes_nothing()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";

        Assert.Same(editor, await app.EditAsync("GG"));

        Assert.Equal(0, app.Dialogs.AskedCount);
        Assert.Equal("Well played", editor.Message);
    }

    [Fact]
    public async Task An_untouched_editor_gives_way_without_a_question()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"), TestChats.Chat("Other"));
        _ = await app.EditAsync("GG");

        var editor = await app.EditAsync("Other");

        Assert.Equal("Other", editor.Message);
        Assert.Equal(0, app.Dialogs.AskedCount);
    }

    [Theory]
    [InlineData(SaveChoice.Cancel, "Well played", "GG")]
    [InlineData(SaveChoice.Discard, "Other", "GG")]
    [InlineData(SaveChoice.Save, "Other", "Well played")]
    public async Task Unsaved_changes_are_asked_about(SaveChoice answer, string open, string stored)
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", sortOrder: 0), TestChats.Chat("Other", sortOrder: 1));
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";
        app.Dialogs.Answer = answer;

        await app.Card("Other").EditCommand.ExecuteAsync(null);

        Assert.Equal(1, app.Dialogs.AskedCount);
        Assert.Equal(open, app.List.Editor!.Message);
        Assert.Equal(stored, app.Stored[0].Message);
    }

    [Fact]
    public async Task A_save_that_is_refused_keeps_the_editor()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "  ";
        app.Dialogs.Answer = SaveChoice.Save;

        Assert.False(await app.List.TryCloseEditorAsync());

        Assert.Same(editor, app.List.Editor);
        Assert.Equal("Type a message.", editor.MessageProblem);
    }

    [Fact]
    public async Task A_warning_from_a_save_on_the_way_out_becomes_a_notice()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Key.Chord = TestChats.F13;
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        app.Dialogs.Answer = SaveChoice.Save;

        Assert.True(await app.List.TryCloseEditorAsync());

        Assert.Null(app.List.Editor);
        Assert.StartsWith("\"GG\": Saved. Another app is using F13", app.Notice.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Add_keeps_the_editor_when_the_player_goes_back_to_it()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";
        app.Dialogs.Answer = SaveChoice.Cancel;

        await app.List.AddCommand.ExecuteAsync(null);

        Assert.Same(editor, app.List.Editor);
        Assert.Equal("Well played", editor.Message);
    }

    [Fact]
    public void What_is_typed_while_the_answer_is_stored_is_asked_about_too() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "GG go";
        app.Dialogs.Answer = SaveChoice.Save;
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var close = app.List.TryCloseEditorAsync();
        Assert.Equal(1, app.Dialogs.AskedCount);
        editor.Message = "GG go everyone!";
        app.Repository.Gate.SetResult();

        Assert.True(await close);
        Assert.Equal(2, app.Dialogs.AskedCount);
        Assert.Equal("GG go everyone!", Assert.Single(app.Stored).Message);
    });

    [Fact]
    public void Adding_twice_asks_once_and_opens_one_editor() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        (await app.EditAsync("GG")).Message = "Changed";
        app.Dialogs.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.Answer = SaveChoice.Discard;
        List<QuickChatEditorViewModel?> editors = [];
        app.List.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(QuickChatListViewModel.Editor))
            {
                editors.Add(app.List.Editor);
            }
        };

        var first = app.List.AddCommand.ExecuteAsync(null);
        Assert.True(app.List.AddCommand.CanExecute(null));
        await app.List.AddCommand.ExecuteAsync(null);
        app.Dialogs.Gate.SetResult();
        await first;

        Assert.Equal(1, app.Dialogs.AskedCount);
        Assert.Equal([null, app.List.Editor], editors);
        Assert.Equal("New quick chat", app.List.Editor?.Heading);
    });

    [Fact]
    public void A_delete_that_finishes_behind_the_question_settles_it() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("One", sortOrder: 0), TestChats.Chat("Two", sortOrder: 1));
        var one = await app.EditAsync("One");
        one.Message = "Changed";
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.Answer = SaveChoice.Save;
        var delete = app.Card("One").DeleteCommand.ExecuteAsync(null);
        var edit = app.Card("Two").EditCommand.ExecuteAsync(null);

        app.Repository.Gate.SetResult();
        await delete;
        app.Dialogs.Gate.SetResult();
        await edit;

        Assert.Equal("Two", app.List.Editor?.Message);
        Assert.True(app.Undo.IsOpen);
        Assert.False(app.Notice.IsOpen);
    });

    [Fact]
    public void A_save_that_ends_late_leaves_the_next_editor_alone() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("One", sortOrder: 0), TestChats.Chat("Two", sortOrder: 1));
        var one = await app.EditAsync("One");
        one.Message = "Changed";
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var save = one.SaveCommand.ExecuteAsync(null);
        one.CancelCommand.Execute(null);
        var two = await app.EditAsync("Two");

        app.Repository.Gate.SetResult();
        await save;

        Assert.Same(two, app.List.Editor);
    });

    [Fact]
    public async Task Deleting_another_quick_chat_leaves_the_editor_alone()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("One", sortOrder: 0), TestChats.Chat("Two", sortOrder: 1));
        var one = await app.EditAsync("One");
        one.Message = "Changed";

        await app.Card("Two").DeleteCommand.ExecuteAsync(null);

        Assert.Same(one, app.List.Editor);
        Assert.Equal("Changed", one.Message);
    }

    /// <summary>WPF refuses a change of the bound list from any other thread.</summary>
    [Fact]
    public void Everything_the_window_shows_changes_on_the_UI_thread() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("One", sortOrder: 0), TestChats.Chat("Two", sortOrder: 1));
        var ui = Environment.CurrentManagedThreadId;
        List<int> threads = [];
        app.List.Cards.CollectionChanged += (_, _) => threads.Add(Environment.CurrentManagedThreadId);
        app.List.PropertyChanged += (_, _) => threads.Add(Environment.CurrentManagedThreadId);
        app.Notice.PropertyChanged += (_, _) => threads.Add(Environment.CurrentManagedThreadId);

        await app.Card("One").DeleteCommand.ExecuteAsync(null);
        app.Repository.FailNext(new UserFacingException("The disk is full."));
        await app.Card("Two").DeleteCommand.ExecuteAsync(null);
        var editor = await app.AddAsync();
        editor.Message = "Three";
        await editor.SaveCommand.ExecuteAsync(null);

        Assert.True(app.Notice.IsOpen);
        Assert.Equal(["Two", "Three"], app.List.Cards.Select(c => c.Message));
        Assert.All(threads, thread => Assert.Equal(ui, thread));
    });

    [Fact]
    public async Task The_question_is_asked_once_at_a_time()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";
        app.Dialogs.Answer = SaveChoice.Discard;
        app.Dialogs.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = app.List.TryCloseEditorAsync();
        Assert.False(await app.List.TryCloseEditorAsync());

        app.Dialogs.Gate.SetResult();
        Assert.True(await first);
        Assert.Equal(1, app.Dialogs.AskedCount);
        Assert.Null(app.List.Editor);
    }

    [Fact]
    public async Task Closing_the_editor_brings_the_keys_back_and_returns_the_focus()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Key.StartCommand.Execute(null);
        var focus = Focus(app);

        editor.CancelCommand.Execute(null);

        Assert.Null(app.List.Editor);
        Assert.Equal(["Suspend", "Resume"], app.Hotkeys.CaptureCalls);
        Assert.Equal([app.Card("GG")], focus);
        Assert.False(app.Card("GG").IsBeingEdited);
    }

    [Fact]
    public async Task Cancel_discards_without_asking()
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        editor.Message = "Never mind";
        var focus = Focus(app);

        editor.CancelCommand.Execute(null);

        Assert.Null(app.List.Editor);
        Assert.Empty(app.Stored);
        Assert.Equal(0, app.Dialogs.AskedCount);
        Assert.Equal([null], focus);
    }

    // Duplicating

    [Fact]
    public async Task A_copy_has_no_key_and_gets_the_focus()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var focus = Focus(app);

        await app.Card("GG").DuplicateCommand.ExecuteAsync(null);

        Assert.Equal(["F13", "No key"], app.List.Cards.Select(c => c.KeyText));
        Assert.Equal([app.List.Cards[1]], focus);
    }

    // Deleting

    [Fact]
    public async Task Delete_takes_the_card_away_and_offers_undo()
    {
        using var app = await Harness.StartAsync(
            TestChats.Chat("One", sortOrder: 0),
            TestChats.Chat("Two", sortOrder: 1),
            TestChats.Chat("Three", sortOrder: 2));
        var focus = Focus(app);

        await app.Card("Two").DeleteCommand.ExecuteAsync(null);

        Assert.Equal(["One", "Three"], app.List.Cards.Select(c => c.Message));
        Assert.True(app.Undo.IsOpen);
        Assert.Equal("Deleted \"Two\"", app.Undo.Text);
        Assert.Equal([app.Card("Three")], focus);
    }

    [Fact]
    public async Task Undo_puts_the_focus_on_what_came_back()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("One", sortOrder: 0), TestChats.Chat("Two", sortOrder: 1));
        await app.Card("Two").DeleteCommand.ExecuteAsync(null);
        var focus = Focus(app);

        await app.Undo.UndoCommand.ExecuteAsync(null);

        Assert.Equal([app.Card("Two")], focus);
    }

    [Fact]
    public async Task Deleting_the_last_card_moves_the_focus_up_and_then_to_add()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("One", sortOrder: 0), TestChats.Chat("Two", sortOrder: 1));
        var one = app.Card("One");
        var focus = Focus(app);

        await app.Card("Two").DeleteCommand.ExecuteAsync(null);
        await one.DeleteCommand.ExecuteAsync(null);

        Assert.Equal([one, null], focus);
        Assert.True(app.List.IsEmpty);
    }

    [Fact]
    public async Task Deleting_the_quick_chat_being_edited_closes_the_editor()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Changed";

        await editor.DeleteCommand.ExecuteAsync(null);

        Assert.Null(app.List.Editor);
        Assert.Equal(0, app.Dialogs.AskedCount);
        Assert.Equal("Deleted \"GG\"", app.Undo.Text);
    }

    [Fact]
    public async Task A_delete_that_fails_changes_nothing()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Changed";
        app.Repository.FailNext(new UserFacingException("The disk is full."));

        await editor.DeleteCommand.ExecuteAsync(null);

        Assert.Same(editor, app.List.Editor);
        Assert.Equal("Changed", editor.Message);
        _ = Assert.Single(app.List.Cards);
        Assert.False(app.Undo.IsOpen);
        Assert.Equal("The disk is full.", app.Notice.Text);

        await editor.DeleteCommand.ExecuteAsync(null);
        Assert.Empty(app.Stored);
    }

    [Fact]
    public async Task Deleting_one_that_is_already_gone_offers_no_undo()
    {
        var chat = TestChats.Chat("GG");
        using var app = await Harness.StartAsync(chat);
        var card = app.Card("GG");
        _ = await app.Service.DeleteAsync(chat.Id, Harness.Token);

        await card.DeleteCommand.ExecuteAsync(null);

        Assert.Empty(app.List.Cards);
        Assert.False(app.Undo.IsOpen);
        Assert.False(app.Notice.IsOpen);
    }

    [Fact]
    public void A_second_delete_of_the_same_quick_chat_does_nothing() => UiThread.Run(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = editor.DeleteCommand.ExecuteAsync(null);

        // A button that can't be pressed would lose the keyboard focus.
        Assert.True(editor.DeleteCommand.CanExecute(null));
        await editor.DeleteCommand.ExecuteAsync(null);
        await app.Card("GG").DeleteCommand.ExecuteAsync(null);
        app.Repository.Gate.SetResult();
        await first;

        Assert.Equal("Deleted \"GG\"", app.Undo.Text);
        Assert.Equal(1, app.Repository.Calls.Count(c => c == "DeleteAsync"));
    });

    private static List<QuickChatCardViewModel?> Focus(Harness app)
    {
        List<QuickChatCardViewModel?> focus = [];
        app.List.FocusRequested += (_, card) => focus.Add(card);
        return focus;
    }
}
