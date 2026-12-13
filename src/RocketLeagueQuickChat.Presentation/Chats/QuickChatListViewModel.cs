using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Chats;

/// <summary>The quick chats, and the editor beside them while one is open.</summary>
public sealed partial class QuickChatListViewModel : ObservableObject, IDisposable
{
    private readonly QuickChatOverview overview;
    private readonly QuickChatService service;
    private readonly IHotkeySource hotkeys;
    private readonly UndoDeleteViewModel undo;
    private readonly NoticeViewModel notice;
    private readonly ServiceCalls calls;
    private readonly IDialogService dialogs;
    private readonly ILogger<KeyRecorderViewModel> recorderLogger;
    private readonly HashSet<Guid> beingDeleted = [];
    private Task<bool> closing = Task.FromResult(true);
    private bool isAddingExamples;

    public QuickChatListViewModel(
        QuickChatOverview overview,
        QuickChatService service,
        IHotkeySource hotkeys,
        UndoDeleteViewModel undo,
        NoticeViewModel notice,
        ServiceCalls calls,
        IDialogService dialogs,
        ILogger<KeyRecorderViewModel> recorderLogger)
    {
        ArgumentNullException.ThrowIfNull(overview);
        ArgumentNullException.ThrowIfNull(undo);

        this.overview = overview;
        this.service = service;
        this.hotkeys = hotkeys;
        this.undo = undo;
        this.notice = notice;
        this.calls = calls;
        this.dialogs = dialogs;
        this.recorderLogger = recorderLogger;
        overview.Changed += OnOverviewChanged;
        undo.Restored += OnRestored;
        Refresh();
    }

    /// <summary>The card the keyboard focus belongs on now, or null for the Add button.</summary>
    public event EventHandler<QuickChatCardViewModel?>? FocusRequested;

    /// <summary>The editor's chat has no key, and the player wants to set it.</summary>
    public event EventHandler<Channel>? ChannelKeyWanted;

    /// <summary>The player is about to be asked about unsaved changes.</summary>
    public event EventHandler? AskingToSave;

    public ObservableCollection<QuickChatCardViewModel> Cards { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    /// <summary>The quick chat being added or changed, or null.</summary>
    [ObservableProperty]
    public partial QuickChatEditorViewModel? Editor { get; private set; }

    /// <summary>"F1 types "Problem." in All chat. ..."</summary>
    public string ExamplesText { get; } = string.Join(
        " ", ExampleChats.All.Select(example => $"{example.Trigger.DisplayText} types \"{example.Message}\" in {example.Channel} chat."));

    /// <summary>No editor opens while an import is under way: it can delete what the editor would be open on.</summary>
    internal bool IsHeld { get; set; }

    /// <summary>The player is being asked about unsaved changes, or is about to be.</summary>
    internal bool IsAsking => !closing.IsCompleted;

    public void Dispose()
    {
        overview.Changed -= OnOverviewChanged;
        undo.Restored -= OnRestored;
        Editor?.Key.Cancel();
    }

    /// <summary>
    /// Closes the editor, asking about unsaved changes first. False when it has to stay open: the player went back to it, the
    /// save was refused, or the question is already on screen.
    /// </summary>
    public Task<bool> TryCloseEditorAsync() =>
        closing.IsCompleted ? closing = CloseEditorAfterAskingAsync() : Task.FromResult(false);

    /// <summary>
    /// Waits for the answer to a question that is already on screen. False when it keeps the editor open. True at once when
    /// there is none.
    /// </summary>
    internal Task<bool> FinishClosingEditorAsync() => closing.IsCompleted ? Task.FromResult(true) : closing;

    internal void CloseEditor(QuickChatEditorViewModel editor)
    {
        if (!ReferenceEquals(Editor, editor))
        {
            return;
        }

        editor.Key.Cancel();
        Editor = null;
        MarkEdited();
        FocusRequested?.Invoke(this, Cards.FirstOrDefault(c => c.Id == editor.Id));
    }

    /// <summary>Puts the keyboard on a quick chat's card.</summary>
    internal void Focus(Guid id) => FocusRequested?.Invoke(this, Cards.FirstOrDefault(c => c.Id == id));

    internal void AskForChannelKey(Channel channel) => ChannelKeyWanted?.Invoke(this, channel);

    internal async Task EditAsync(Guid id)
    {
        if (Editor?.Id != id && await TryCloseEditorAsync() && overview.Snapshot.Chats.Find(id) is { } chat)
        {
            Open(chat);
        }
    }

    internal async Task DuplicateAsync(Guid id)
    {
        QuickChat? copy = null;
        if (await calls.TryAsync(async () => copy = await service.DuplicateAsync(id, CancellationToken.None)))
        {
            overview.Refresh();
            FocusRequested?.Invoke(this, Cards.FirstOrDefault(c => c.Id == copy?.Id));
        }
    }

    /// <summary>
    /// Deletes without asking: the undo bar brings it back. The editor closes only once the quick chat is really gone, so a
    /// delete that fails loses nothing.
    /// </summary>
    internal async Task DeleteAsync(Guid id)
    {
        if (!beingDeleted.Add(id))
        {
            return;
        }

        try
        {
            if (Editor is { } saving && saving.Id == id)
            {
                await saving.FinishSavingAsync();
            }

            var place = Cards.TakeWhile(c => c.Id != id).Count();
            QuickChat? deleted = null;
            if (!await calls.TryAsync(async () => deleted = await service.DeleteAsync(id, CancellationToken.None)))
            {
                return;
            }

            overview.Refresh();
            if (Editor is { } editor && editor.Id == id)
            {
                CloseEditor(editor);
            }

            if (deleted is not null)
            {
                undo.Add(deleted);
            }

            FocusRequested?.Invoke(this, Cards.Count == 0 ? null : Cards[Math.Min(place, Cards.Count - 1)]);
        }
        finally
        {
            _ = beingDeleted.Remove(id);
        }
    }

    /// <summary>Called by a card's switch.</summary>
    internal async Task SetEnabledAsync(Guid id, bool isOn)
    {
        _ = await calls.TryAsync(() => service.SetEnabledAsync(id, isOn, CancellationToken.None));
        overview.Refresh();
    }

    /// <summary>It can always be used, because a button that goes gray loses the keyboard focus and can't say why.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task AddAsync()
    {
        if (Cards.Count >= QuickChatSet.MaxCount)
        {
            notice.ShowProblem(string.Create(CultureInfo.InvariantCulture, $"You can have up to {QuickChatSet.MaxCount} quick chats."));
        }
        else if (await TryCloseEditorAsync())
        {
            Open(null);
        }
    }

    /// <summary>A second press while the first is under way would find the examples there, and say only that.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task AddExamplesAsync()
    {
        if (isAddingExamples)
        {
            return;
        }

        isAddingExamples = true;
        IReadOnlyList<QuickChat> added = [];
        var isDone = await calls.TryAsync(async () => added = await service.AddExamplesAsync(CancellationToken.None));
        isAddingExamples = false;
        if (!isDone)
        {
            return;
        }

        overview.Refresh();
        if (added is not [var first, ..])
        {
            notice.ShowInfo("The examples are in your list already.");
            return;
        }

        var text = $"Added {CountText.Of(added.Count, "example")}.";
        var withoutKey = ExampleChats.All.Where(example => added.Any(c => c.Trigger is null && c.Message == example.Message)).ToList();
        if (withoutKey.Count == 0)
        {
            notice.ShowInfo(text);
        }
        else
        {
            notice.ShowLastingInfo(withoutKey.Aggregate(
                text, (said, example) => $"{said} \"{example.Message}\" needs a key, because {example.Trigger.DisplayText} is taken."));
        }

        Focus(first.Id);
    }

    private async Task<bool> CloseEditorAfterAskingAsync()
    {
        if (Editor is not { } editor)
        {
            return true;
        }

        editor.Key.Cancel();
        var alreadyRead = editor.SavedWarning;
        await editor.FinishSavingAsync();

        // Asked again if the player went on typing while their answer was being stored. During any of these waits a delete
        // can finish and close the editor, and then there is nothing left to save.
        while (ReferenceEquals(Editor, editor) && editor.IsDirty)
        {
            AskingToSave?.Invoke(this, EventArgs.Empty);
            var choice = await dialogs.AskToSaveAsync();
            if (choice == SaveChoice.Cancel)
            {
                return false;
            }

            if (choice == SaveChoice.Discard || !ReferenceEquals(Editor, editor))
            {
                break;
            }

            if (!await editor.StoreAsync() && ReferenceEquals(Editor, editor))
            {
                return false;
            }
        }

        if (editor.SavedWarning is { } warning
            && warning != alreadyRead
            && editor.Id is { } id
            && overview.Snapshot.Chats.Find(id) is { } saved)
        {
            // The editor won't be there to say it, and another quick chat may be open by then.
            notice.ShowProblem($"\"{saved.Label}\": {warning}");
        }

        CloseEditor(editor);
        return true;
    }

    private void Open(QuickChat? chat)
    {
        if (IsHeld)
        {
            notice.ShowInfo("An import is under way.");
            return;
        }

        var editor = new QuickChatEditorViewModel(
            this,
            chat,
            overview,
            service,
            calls,
            whyNot => new KeyRecorderViewModel(hotkeys, QuickChatEditorViewModel.KeyTexts, whyNot, recorderLogger));
        editor.Key.RecordWhenShown = chat is null;
        Editor = editor;
        MarkEdited();
    }

    /// <summary>The Undo button had the focus, and it's gone.</summary>
    private void OnRestored(object? sender, Guid id) => Focus(id);

    private void OnOverviewChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var chats = overview.Chats;
        for (var i = 0; i < chats.Count; i++)
        {
            var state = chats[i];
            var at = IndexOf(state.Chat.Id, i);
            if (at < 0)
            {
                Cards.Insert(i, new QuickChatCardViewModel(this, state));
                continue;
            }

            if (at != i)
            {
                Cards.Move(at, i);
            }

            Cards[i].Show(state);
        }

        while (Cards.Count > chats.Count)
        {
            Cards.RemoveAt(Cards.Count - 1);
        }

        IsEmpty = Cards.Count == 0;
        Editor?.Refresh();
        MarkEdited();
    }

    private int IndexOf(Guid id, int from)
    {
        for (var i = from; i < Cards.Count; i++)
        {
            if (Cards[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private void MarkEdited()
    {
        foreach (var card in Cards)
        {
            card.IsBeingEdited = Editor is not null && card.Id == Editor.Id;
        }
    }
}
