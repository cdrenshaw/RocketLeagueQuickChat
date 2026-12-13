using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Exchange;

public sealed class ExchangeViewModelTests
{
    private static readonly ExchangeItem Save = new("What a save!", "team", "F15", true);
    private static readonly ExchangeItem Thanks = new("Thanks!", "all", "F14", true);

    // Import

    [Fact]
    public async Task Importing_adds_the_quick_chats_and_goes_to_them()
    {
        using var app = await StartAsync([TestChats.Chat("GG", TestChats.F13)], Save, Thanks);
        app.Shell.ShowSettingsCommand.Execute(null);
        List<string?> focused = [];
        app.List.FocusRequested += (_, card) => focused.Add(card?.Message);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal(["import file", "import: chats.json has 2 quick chats."], app.Dialogs.Asked);
        Assert.Equal(["GG", "What a save!", "Thanks!"], app.List.Cards.Select(c => c.Message));
        Assert.Equal(["GG", "What a save!", "Thanks!"], app.Stored.Select(c => c.Message));
        Assert.Equal("Added 2 quick chats.", app.Notice.Text);
        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);
        Assert.Equal("What a save!", Assert.Single(focused));
        Assert.False(app.Exchange.IsBusy);
    }

    [Fact]
    public async Task Choosing_no_file_changes_nothing()
    {
        using var app = await StartAsync([], Save);
        app.Dialogs.ImportFile = () => Task.FromResult<string?>(null);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal(0, app.Files.ReadCount);
        Assert.Empty(app.Stored);
        Assert.False(app.Notice.IsOpen);
    }

    [Fact]
    public async Task Backing_out_of_the_import_changes_nothing()
    {
        using var app = await StartAsync([], Save);
        app.Dialogs.Import = _ => Task.FromResult(false);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Empty(app.Stored);
        Assert.False(app.Notice.IsOpen);
    }

    [Fact]
    public async Task A_file_that_cannot_be_read_says_why()
    {
        using var app = await StartAsync([]);
        app.Files.ReadFailure = new UserFacingException(ExchangeFormat.NewerVersionMessage);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal((NoticeLevel.Problem, ExchangeFormat.NewerVersionMessage), (app.Notice.Level, app.Notice.Text));
        Assert.Equal(["import file"], app.Dialogs.Asked);
    }

    [Fact]
    public async Task A_file_without_quick_chats_asks_nothing()
    {
        using var app = await StartAsync([]);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal("There are no quick chats in this file.", app.Notice.Text);
        Assert.Equal(["import file"], app.Dialogs.Asked);
    }

    [Fact]
    public async Task A_file_with_nothing_usable_changes_nothing()
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save with { Channel = "global" });

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal("GG", Assert.Single(app.Stored).Message);
        Assert.False(app.Notice.IsOpen);
    }

    [Fact]
    public async Task Importing_what_is_there_already_says_so()
    {
        using var app = await StartAsync([TestChats.Chat("Thanks!", TestChats.F14)], Thanks);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Single(app.Stored);
        Assert.Equal("Nothing was added.", app.Notice.Text);
    }

    [Fact]
    public async Task A_failed_write_says_why_and_changes_nothing()
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        app.Repository.FailOn("SaveManyAsync", new UserFacingException("The disk is full."));

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal("The disk is full.", app.Notice.Text);
        Assert.Equal("GG", Assert.Single(app.List.Cards).Message);
        Assert.False(app.Exchange.IsBusy);
    }

    /// <summary>The player still has to do something about those, so it doesn't go away after a few seconds.</summary>
    [Theory]
    [InlineData("taken", "Added 1 quick chat. 1 needs a key.")]
    [InlineData("taken,none", "Added 2 quick chats. 2 need a key.")]
    [InlineData("new,bad", "Added 1 quick chat. 1 couldn't come in.")]
    [InlineData("taken,bad,new", "Added 2 quick chats. 1 needs a key. 1 couldn't come in.")]
    public async Task What_is_left_to_do_stays_on_screen(string file, string expected)
    {
        ExchangeItem[] items = [.. file.Split(',').Select(item => item switch
        {
            "taken" => Thanks with { Trigger = "F13" },
            "none" => new ExchangeItem("Sorry!", "all", null, true),
            "bad" => Save with { Message = "" },
            _ => Save,
        })];
        using var app = await StartAsync([TestChats.Chat("GG", TestChats.F13)], items);

        await app.Exchange.ImportCommand.ExecuteAsync(null);
        app.Time.Advance(TimeSpan.FromMinutes(5));
        app.Ui.Run();

        Assert.Equal(expected, app.Notice.Text);
        Assert.Equal(NoticeLevel.Info, app.Notice.Level);
        Assert.True(app.Notice.IsOpen);
    }

    /// <summary>Giving it a key is all there is to do: it isn't turned off as well.</summary>
    [Fact]
    public async Task A_quick_chat_that_lost_its_key_works_once_it_has_one()
    {
        using var app = await StartAsync([TestChats.Chat("GG", TestChats.F13)], Thanks with { Trigger = "F13" });
        await app.Exchange.ImportCommand.ExecuteAsync(null);
        Assert.Equal("No key, All chat, Thanks!, on", app.Card("Thanks!").Name);

        var editor = await app.EditAsync("Thanks!");
        editor.Key.StartCommand.Execute(null);
        editor.Key.Press(TestChats.F14.Key, KeyModifiers.None, isWindowsKeyDown: false);
        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal("F14, All chat, Thanks!, on", app.Card("Thanks!").Name);
        Assert.Equal(2, app.Overview.Readiness.Ready);
    }

    // Replace

    [Theory]
    [InlineData(1, 2, 0, "Replace your quick chat with 2 from this file? This can't be undone.")]
    [InlineData(12, 1, 0, "Replace your 12 quick chats with 1 from this file? This can't be undone.")]
    [InlineData(2, 1, 3, "Replace your 2 quick chats with 1 from this file? That also deletes 3 that couldn't be loaded. This can't be undone.")]
    public async Task Replacing_asks_once_more(int mine, int theirs, int notLoaded, string question)
    {
        var existing = Enumerable.Range(0, mine).Select(i => TestChats.Chat($"Mine {i}", sortOrder: i)).ToArray();
        using var app = await StartAsync(existing, [.. Enumerable.Range(0, theirs).Select(i => new ExchangeItem($"Theirs {i}", "all", null, true))]);
        app.Repository.Unreadable = notLoaded;
        await app.LoadAsync();
        app.Ui.Run();
        Choose(app, ImportMode.Replace);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal($"replace: {question}", app.Dialogs.Asked[^1]);
        Assert.Equal(existing.Select(c => c.Message), app.Stored.Select(c => c.Message));
        Assert.False(app.Notice.IsOpen);
    }

    [Fact]
    public async Task Replacing_deletes_the_old_ones_and_brings_in_the_new()
    {
        using var app = await StartAsync([TestChats.Chat("GG", TestChats.F13)], Save, Thanks);
        Choose(app, ImportMode.Replace);
        app.Dialogs.Replace = () => Task.FromResult(ReplaceChoice.Replace);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal(["What a save!", "Thanks!"], app.Stored.Select(c => c.Message));
        Assert.Equal(["What a save!", "Thanks!"], app.List.Cards.Select(c => c.Message));
        Assert.Equal("Replaced your quick chats with 2 from the file.", app.Notice.Text);
    }

    [Fact]
    public async Task Adding_asks_nothing_more()
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.DoesNotContain(app.Dialogs.Asked, question => question.StartsWith("replace", StringComparison.Ordinal));
        Assert.Equal(2, app.Stored.Count);
    }

    [Fact]
    public async Task Exporting_first_brings_the_question_back()
    {
        using var app = await StartAsync([TestChats.Chat("GG", TestChats.F13)], Save);
        Choose(app, ImportMode.Replace);
        app.Dialogs.ExportFile = () => Task.FromResult<string?>(@"C:\Files\mine.json");
        var choices = new Queue<ReplaceChoice>([ReplaceChoice.ExportFirst, ReplaceChoice.Replace]);
        app.Dialogs.Replace = () => Task.FromResult(choices.Dequeue());

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        const string Question = "Replace your quick chat with 1 from this file? This can't be undone.";
        Assert.Equal(
            [$"replace: {Question}", "export file: quick-chats-2026-01-02.json", $"replace: Exported 1 quick chat to mine.json.\n\n{Question}"],
            app.Dialogs.Asked.Skip(2));
        var (path, document) = Assert.Single(app.Files.Written);
        Assert.Equal(@"C:\Files\mine.json", path);
        Assert.Equal("GG", Assert.Single(document.QuickChats).Message);
        Assert.Equal("What a save!", Assert.Single(app.Stored).Message);
    }

    /// <summary>Nothing was kept, so the player has to know before they answer again.</summary>
    [Theory]
    [InlineData(null, "")]
    [InlineData(@"C:\Files\mine.json", "The disk is full.\n\n")]
    public async Task An_export_that_did_not_happen_replaces_nothing(string? path, string news)
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        Choose(app, ImportMode.Replace);
        app.Dialogs.ExportFile = () => Task.FromResult(path);
        app.Files.WriteFailure = new UserFacingException("The disk is full.");
        var choices = new Queue<ReplaceChoice>([ReplaceChoice.ExportFirst, ReplaceChoice.Cancel]);
        app.Dialogs.Replace = () => Task.FromResult(choices.Dequeue());

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal($"replace: {news}Replace your quick chat with 1 from this file? This can't be undone.", app.Dialogs.Asked[^1]);
        Assert.Equal("GG", Assert.Single(app.Stored).Message);
    }

    // The editor

    [Theory]
    [InlineData(SaveChoice.Cancel, "save", "GG")]
    [InlineData(SaveChoice.Discard, "save|import file", "GG")]
    [InlineData(SaveChoice.Save, "save|import file", "Well played")]
    public async Task Unsaved_changes_come_first(SaveChoice answer, string asked, string stored)
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        app.Dialogs.ImportFile = () => Task.FromResult<string?>(null);
        (await app.EditAsync("GG")).Message = "Well played";
        app.Dialogs.Answer = answer;

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal(asked.Split('|'), app.Dialogs.Asked);
        Assert.Equal(stored, Assert.Single(app.Stored).Message);
        Assert.Equal(answer == SaveChoice.Cancel, app.List.Editor is not null);
    }

    /// <summary>
    /// A replace deletes what the editor would be open on. A double-click on a file in Windows' dialog can end as a click on a
    /// card, and the shortcuts work between one question and the next.
    /// </summary>
    [Theory]
    [InlineData("read")]
    [InlineData("write")]
    public void No_editor_opens_during_an_import(string step) => UiThread.Run(async () =>
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        Choose(app, ImportMode.Replace);
        app.Dialogs.Replace = () => Task.FromResult(ReplaceChoice.Replace);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (step == "read")
        {
            app.Files.Gate = gate;
        }
        else
        {
            app.Repository.Gate = gate;
        }

        var import = app.Exchange.ImportCommand.ExecuteAsync(null);
        if (step == "write")
        {
            await UntilAsync(() => app.Repository.Calls.Contains("ReplaceAllAsync(1)"));
        }

        await app.Card("GG").EditCommand.ExecuteAsync(null);
        Assert.Null(app.List.Editor);
        Assert.Equal("An import is under way.", app.Notice.Text);

        app.Notice.DismissCommand.Execute(null);
        await app.List.AddCommand.ExecuteAsync(null);
        Assert.Null(app.List.Editor);
        Assert.True(app.Notice.IsOpen);

        gate.SetResult();
        await import;
        Assert.NotNull(await app.EditAsync("What a save!"));
    });

    // Export

    [Fact]
    public async Task Exporting_writes_the_file_and_says_where()
    {
        using var app = await StartAsync([TestChats.Chat("GG"), TestChats.Chat("Thanks!", sortOrder: 1)]);
        app.Dialogs.ExportFile = () => Task.FromResult<string?>(@"C:\Files\mine.json");

        await app.Exchange.ExportCommand.ExecuteAsync(null);

        Assert.Equal(["export file: quick-chats-2026-01-02.json"], app.Dialogs.Asked);
        Assert.Equal(2, Assert.Single(app.Files.Written).Document.QuickChats.Count);
        Assert.Equal((NoticeLevel.Info, "Exported 2 quick chats to mine.json."), (app.Notice.Level, app.Notice.Text));
    }

    [Fact]
    public async Task Exporting_mentions_what_is_not_saved_yet()
    {
        using var app = await StartAsync([TestChats.Chat("GG")]);
        app.Dialogs.ExportFile = () => Task.FromResult<string?>(@"C:\Files\mine.json");
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";

        await app.Exchange.ExportCommand.ExecuteAsync(null);

        Assert.Equal("Exported 1 quick chat to mine.json. The changes you haven't saved aren't in it.", app.Notice.Text);
        Assert.Same(editor, app.List.Editor);
    }

    [Fact]
    public async Task There_has_to_be_something_to_export()
    {
        using var app = await StartAsync([]);

        await app.Exchange.ExportCommand.ExecuteAsync(null);

        Assert.Empty(app.Dialogs.Asked);
        Assert.Equal("There are no quick chats to export yet.", app.Notice.Text);
    }

    [Fact]
    public async Task An_export_that_fails_says_why()
    {
        using var app = await StartAsync([TestChats.Chat("GG")]);
        app.Dialogs.ExportFile = () => Task.FromResult<string?>(@"C:\Files\mine.json");
        app.Files.WriteFailure = new UserFacingException("The disk is full.");

        await app.Exchange.ExportCommand.ExecuteAsync(null);

        Assert.Equal((NoticeLevel.Problem, "The disk is full."), (app.Notice.Level, app.Notice.Text));
    }

    // One at a time, and leaving in the middle

    [Fact]
    public void A_second_one_waits_for_its_turn() => UiThread.Run(async () =>
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        var gate = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.ImportFile = () => gate.Task;
        var first = app.Exchange.ImportCommand.ExecuteAsync(null);

        await app.Exchange.ImportCommand.ExecuteAsync(null);
        await app.Exchange.ExportCommand.ExecuteAsync(null);
        Assert.Equal(["import file"], app.Dialogs.Asked);
        Assert.False(app.Notice.IsOpen);

        gate.SetResult(null);
        await first;
        await app.Exchange.ExportCommand.ExecuteAsync(null);
        Assert.Equal(2, app.Dialogs.Asked.Count);
    });

    /// <summary>A slow drive. Nothing on screen says that the first one is still going on.</summary>
    [Fact]
    public void A_second_one_says_why_it_does_nothing() => UiThread.Run(async () =>
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        app.Files.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = app.Exchange.ImportCommand.ExecuteAsync(null);

        await app.Exchange.ExportCommand.ExecuteAsync(null);

        Assert.Equal("An import or export is under way.", app.Notice.Text);
        Assert.Equal(["import file"], app.Dialogs.Asked);
        app.Files.Gate.SetResult();
        await first;
        Assert.Equal("Added 1 quick chat.", app.Notice.Text);
    });

    /// <summary>Windows' dialog can fail to open. The player hears of it, and can try again.</summary>
    [Fact]
    public async Task After_something_unexpected_it_can_be_used_again()
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        app.Dialogs.ImportFile = () => throw new InvalidOperationException("Windows said no.");

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.Equal(ServiceCalls.UnexpectedMessage, app.Notice.Text);
        Assert.False(app.Exchange.IsBusy);
        Assert.False(app.Exchange.IsChoosingFile);
        Assert.NotNull(await app.EditAsync("GG"));
    }

    /// <summary>Nothing in the window can be used before Windows' dialog is gone, and it can't be closed from here.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void While_a_file_is_chosen_the_app_only_comes_to_the_front(bool isImport) => UiThread.Run(async () =>
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        var gate = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.ImportFile = app.Dialogs.ExportFile = () => gate.Task;
        var work = (isImport ? app.Exchange.ImportCommand : app.Exchange.ExportCommand).ExecuteAsync(null);

        await app.Shell.ExitCommand.ExecuteAsync(null);
        Assert.Equal(WindowClosing.Stay, await app.Shell.CloseAsync());
        Assert.Equal((2, 0), (app.App.ShowCount, app.App.ExitCount));

        gate.SetResult(null);
        await work;
        await app.Shell.ExitCommand.ExecuteAsync(null);
        Assert.Equal(1, app.App.ExitCount);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Exit_waits_for_what_is_being_written(bool isImport) => UiThread.Run(async () =>
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        app.Dialogs.ExportFile = () => Task.FromResult<string?>(@"C:\Files\mine.json");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task work;
        if (isImport)
        {
            app.Repository.Gate = gate;
            work = app.Exchange.ImportCommand.ExecuteAsync(null);
            await UntilAsync(() => app.Repository.Calls.Contains("SaveManyAsync(1)"));
        }
        else
        {
            app.Files.Gate = gate;
            work = app.Exchange.ExportCommand.ExecuteAsync(null);
            await UntilAsync(() => !app.Exchange.IsChoosingFile);
        }

        var exit = app.Shell.ExitCommand.ExecuteAsync(null);
        Assert.False(exit.IsCompleted);
        Assert.Equal(0, app.App.ExitCount);

        gate.SetResult();
        await exit;
        Assert.Equal(1, app.App.ExitCount);
        Assert.Equal((isImport ? 2 : 1, isImport ? 0 : 1), (app.Stored.Count, app.Files.Written.Count));
        await work;
    });

    /// <summary>The window can be used while a slow drive is busy, and nobody sees that the app is about to end.</summary>
    [Theory]
    [InlineData(SaveChoice.Save, 1, "Well played")]
    [InlineData(SaveChoice.Discard, 1, "GG")]
    [InlineData(SaveChoice.Cancel, 0, "GG")]
    public void What_is_typed_while_Exit_waits_is_asked_about(SaveChoice answer, int exits, string stored) => UiThread.Run(async () =>
    {
        using var app = await StartAsync([TestChats.Chat("GG")]);
        app.Dialogs.ExportFile = () => Task.FromResult<string?>(@"C:\Files\mine.json");
        app.Files.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var export = app.Exchange.ExportCommand.ExecuteAsync(null);
        await UntilAsync(() => !app.Exchange.IsChoosingFile);
        var exit = app.Shell.ExitCommand.ExecuteAsync(null);

        (await app.EditAsync("GG")).Message = "Well played";
        app.Dialogs.Answer = answer;
        app.Files.Gate.SetResult();
        await export;
        await exit;

        Assert.Equal("save", app.Dialogs.Asked[^1]);
        Assert.Equal(exits, app.App.ExitCount);
        Assert.Equal(stored, Assert.Single(app.Stored).Message);
    });

    /// <summary>A write that fails is no reason to stay. Exiting is what the player asked for.</summary>
    [Fact]
    public void Exit_goes_on_after_a_write_that_failed() => UiThread.Run(async () =>
    {
        using var app = await StartAsync([], Save);
        app.Repository.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Repository.FailOn("SaveManyAsync", new UserFacingException("The disk is full."));
        var work = app.Exchange.ImportCommand.ExecuteAsync(null);
        await UntilAsync(() => app.Repository.Calls.Contains("SaveManyAsync(1)"));

        var exit = app.Shell.ExitCommand.ExecuteAsync(null);
        app.Repository.Gate.SetResult();
        await exit;

        Assert.Equal(1, app.App.ExitCount);
        await work;
    });

    /// <summary>Nothing has been changed yet, so there is nothing to wait for.</summary>
    [Fact]
    public void Exit_during_a_question_about_the_import_just_exits() => UiThread.Run(async () =>
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.Import = _ => gate.Task;
        var import = app.Exchange.ImportCommand.ExecuteAsync(null);
        await UntilAsync(() => app.Dialogs.Asked.Count == 2);

        await app.Shell.ExitCommand.ExecuteAsync(null);

        Assert.Equal(1, app.App.ExitCount);
        Assert.Equal("GG", Assert.Single(app.Stored).Message);
        gate.SetResult(false);
        await import;
    });

    /// <summary>The first-close notice would take the place of the question, which would then count as answered.</summary>
    [Fact]
    public void Closing_the_window_during_an_import_only_hides_it() => UiThread.Run(async () =>
    {
        using var app = await StartAsync([TestChats.Chat("GG")], Save);
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Dialogs.Import = _ => gate.Task;
        var import = app.Exchange.ImportCommand.ExecuteAsync(null);
        await UntilAsync(() => app.Dialogs.Asked.Count == 2);

        Assert.Equal(WindowClosing.Hide, await app.Shell.CloseAsync());

        Assert.DoesNotContain("close notice", app.Dialogs.Asked);
        Assert.False(app.SettingsRepository.Stored.CloseNoticeShown);
        gate.SetResult(true);
        await import;
        Assert.Equal(2, app.Stored.Count);
    });

    /// <summary>The player has these quick chats, and picks a file with those. They import it unless the test says otherwise.</summary>
    private static async Task<Harness> StartAsync(QuickChat[] existing, params ExchangeItem[] items)
    {
        var app = await Harness.StartAsync(existing);
        app.Files.Document = new ExchangeDocument(1, null, items);
        app.Dialogs.ImportFile = () => Task.FromResult<string?>(@"C:\Files\chats.json");
        Choose(app, ImportMode.Add);
        return app;
    }

    private static void Choose(Harness app, ImportMode mode) => app.Dialogs.Import = import =>
    {
        import.Mode = mode;
        return Task.FromResult(true);
    };

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var patience = 500; patience > 0 && !condition(); patience--)
        {
            await Task.Delay(10, Harness.Token);
        }

        Assert.True(condition());
    }
}
