using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Chats;

/// <summary>One quick chat being added or changed. The list opens a new one each time, and closes it.</summary>
public sealed partial class QuickChatEditorViewModel : ObservableObject
{
    internal static readonly KeyRecorderTexts KeyTexts = new(
        "Key",
        "Press a key or button… (Esc cancels)",
        "Press a key or controller button. Escape cancels.",
        "Press Enter, then the key or controller button to use.");

    private readonly QuickChatListViewModel list;
    private readonly QuickChatOverview overview;
    private readonly QuickChatService service;
    private readonly ServiceCalls calls;
    private QuickChatDraft stored;
    private Task<bool> saving = Task.FromResult(true);
    private bool isMessageDue;
    private bool wasKeyInUse;

    internal QuickChatEditorViewModel(
        QuickChatListViewModel list,
        QuickChat? chat,
        QuickChatOverview overview,
        QuickChatService service,
        ServiceCalls calls,
        Func<Func<KeyChord, string?>, KeyRecorderViewModel> createRecorder)
    {
        this.list = list;
        this.overview = overview;
        this.service = service;
        this.calls = calls;
        stored = new QuickChatDraft(chat?.Id, chat?.Message ?? "", chat?.Channel ?? Channel.All, chat?.Trigger);

        Key = createRecorder(WhyNot);
        Key.Chord = stored.Trigger;
        Key.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(KeyRecorderViewModel.Chord))
            {
                OnKeyChanged();
            }
        };
        Message = stored.Message;
        Channel = stored.Channel;
        Refresh();
    }

    /// <summary>A save was refused, and this field is the first with a problem.</summary>
    public event EventHandler<EditorField>? FocusRequested;

    /// <summary>The quick chat being edited, or null until a new one is saved.</summary>
    public Guid? Id => stored.Id;

    public bool IsExisting => Id is not null;

    public string Heading => IsExisting ? "Edit quick chat" : "New quick chat";

    public KeyRecorderViewModel Key { get; }

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [ObservableProperty]
    public partial Channel Channel { get; set; }

    /// <summary>"12 / 250", counting what would be saved.</summary>
    [ObservableProperty]
    public partial string Counter { get; private set; } = "";

    [ObservableProperty]
    public partial string? MessageProblem { get; private set; }

    [ObservableProperty]
    public partial string? KeyProblem { get; private set; }

    /// <summary>A problem that belongs to neither field.</summary>
    [ObservableProperty]
    public partial string? GeneralProblem { get; private set; }

    /// <summary>The key works, but the player may regret it.</summary>
    [ObservableProperty]
    public partial string? KeyWarning { get; private set; }

    /// <summary>The characters this keyboard layout can't type. The quick chat can be saved anyway.</summary>
    [ObservableProperty]
    public partial string? TypingProblem { get; private set; }

    /// <summary>"Takes about 0.1 s".</summary>
    [ObservableProperty]
    public partial string? EstimateText { get; private set; }

    /// <summary>Which key opens the chosen chat.</summary>
    [ObservableProperty]
    public partial string ChannelHint { get; private set; } = "";

    /// <summary>The chosen chat has no key, so <see cref="ChannelHint"/> is a warning.</summary>
    [ObservableProperty]
    public partial bool IsChannelKeyMissing { get; private set; }

    /// <summary>It was saved, and there is something the player should know about it.</summary>
    [ObservableProperty]
    public partial string? SavedWarning { get; private set; }

    /// <summary>Something here would be lost if the editor closed.</summary>
    public bool IsDirty => Key.Chord != stored.Trigger
        || Channel != stored.Channel
        || !string.Equals(QuickChat.TidyMessage(Message), QuickChat.TidyMessage(stored.Message), StringComparison.Ordinal);

    /// <summary>
    /// Reads again what can change while the editor is open: the keyboard layout, the chat keys, and whether another app
    /// still holds the stored key.
    /// </summary>
    internal void Refresh()
    {
        ShowMessage();
        ShowChannel();
        ShowKeyWarning();

        // The chat keys change on the other page while this stays open, so a key that was fine may clash now, or the other way
        // round. Not during a save: a new quick chat is stored before this knows its id, and would clash with itself.
        if (saving.IsCompleted)
        {
            KeyProblem = Key.Chord is { } chord ? ConflictOf(chord) : null;
        }

        // Only when a check has seen the key in use and then free. Right after a save no check has looked at it yet.
        var isKeyInUse = stored is { Id: { } id, Trigger: { } key } && overview.IsKeyInUse(id, key);
        if (wasKeyInUse && !isKeyInUse)
        {
            SavedWarning = null;
        }

        wasKeyInUse = isKeyInUse;
    }

    /// <summary>Done when no save is under way.</summary>
    internal Task FinishSavingAsync() => saving;

    /// <summary>
    /// Stores what's in the editor, after any save still under way. False when it couldn't be, and then the editor says why.
    /// The editor stays open either way.
    /// </summary>
    internal async Task<bool> StoreAsync()
    {
        _ = await saving;
        Key.Cancel();
        isMessageDue = true;
        GeneralProblem = null;
        KeyProblem = null;
        SavedWarning = null;
        ShowMessage();
        if (MessageProblem is not null)
        {
            FocusRequested?.Invoke(this, EditorField.Message);
            return false;
        }

        saving = StoreAsync(stored with { Message = Message, Channel = Channel, Trigger = Key.Chord });
        return await saving;
    }

    partial void OnMessageChanged(string value)
    {
        isMessageDue |= value.Length > 0;
        GeneralProblem = null;
        SavedWarning = null;
        ShowMessage();
    }

    partial void OnChannelChanged(Channel value)
    {
        GeneralProblem = null;
        SavedWarning = null;
        ShowChannel();
    }

    private void OnKeyChanged()
    {
        KeyProblem = null;
        GeneralProblem = null;
        SavedWarning = null;
        ShowKeyWarning();
    }

    /// <summary>
    /// Saves, then closes, unless there's something left to read or the player has gone on editing meanwhile. It ignores a
    /// second press while it's busy, instead of being disabled: a button that goes gray loses the keyboard focus.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SaveAsync()
    {
        if (saving.IsCompleted && await StoreAsync() && SavedWarning is null && !IsDirty)
        {
            list.CloseEditor(this);
        }
    }

    /// <summary>Closes without saving and without asking.</summary>
    [RelayCommand]
    private void Cancel() => list.CloseEditor(this);

    /// <summary>"Set the key": leads to the settings page, and back once the key is picked. Nothing here is lost.</summary>
    [RelayCommand]
    private void SetChannelKey() => list.AskForChannelKey(Channel);

    /// <summary>The list ignores a second press.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DeleteAsync() => Id is { } id ? list.DeleteAsync(id) : Task.CompletedTask;

    private async Task<bool> StoreAsync(QuickChatDraft draft)
    {
        try
        {
            var saved = await service.SaveAsync(draft, CancellationToken.None);
            stored = draft with { Id = saved.Chat.Id };
            OnPropertyChanged(nameof(Id));
            OnPropertyChanged(nameof(IsExisting));
            OnPropertyChanged(nameof(Heading));

            // A warning about the key itself is under the key already.
            var known = draft.Trigger?.WarningsAsTrigger(QuickChat.TriggerField) ?? [];
            var news = saved.Warnings.Except(known).Select(w => w.Message).ToList();
            wasKeyInUse = false;
            SavedWarning = news.Count > 0 ? $"Saved. {string.Join(" ", news)}" : null;
            overview.Refresh();
            return true;
        }
        catch (UserFacingException exception) when (exception.Problems.Count > 0)
        {
            ShowProblems(exception.Problems);
        }
        catch (Exception exception)
        {
            GeneralProblem = calls.Describe(exception);
        }

        return false;
    }

    private void ShowProblems(IReadOnlyList<Problem> problems)
    {
        MessageProblem = TextFor(QuickChat.MessageField);
        KeyProblem = TextFor(QuickChat.TriggerField);
        GeneralProblem = Join(problems.Where(p => p.Field is not (QuickChat.MessageField or QuickChat.TriggerField)));
        if (KeyProblem is not null)
        {
            FocusRequested?.Invoke(this, EditorField.Key);
        }
        else if (MessageProblem is not null)
        {
            FocusRequested?.Invoke(this, EditorField.Message);
        }

        string? TextFor(string field) => Join(problems.Where(p => p.Field == field));
    }

    private void ShowMessage()
    {
        var tidy = QuickChat.TidyMessage(Message);
        Counter = string.Create(CultureInfo.InvariantCulture, $"{tidy.Length} / {QuickChat.MaxMessageLength}");
        MessageProblem = tidy.Length > 0 || isMessageDue ? Join(QuickChat.CheckMessage(Message)) : null;

        var preview = TypingScriptBuilder.Preview(Message, overview.Layout, overview.Snapshot.Settings.Typing);
        TypingProblem = preview.ProblemText;
        EstimateText = MessageProblem is null ? preview.EstimateText : null;
    }

    private void ShowChannel()
    {
        var key = overview.Snapshot.Settings.ChannelKeys.KeyFor(Channel);
        IsChannelKeyMissing = key is null;
        ChannelHint = key is { } known
            ? $"Opens with {VirtualKeys.DisplayName(known)} in Rocket League."
            : $"{Channel} chat has no key yet, so this quick chat won't type.";
    }

    private string? WhyNot(KeyChord chord) =>
        chord.CheckAsTrigger(QuickChat.TriggerField) is [var problem, ..] ? problem.Message : ConflictOf(chord);

    /// <summary>Who else uses this key.</summary>
    private string? ConflictOf(KeyChord chord) =>
        overview.Snapshot.Chats.TriggerConflict(chord, stored.Id, overview.Snapshot.Settings.ChannelKeys)?.Message;

    private void ShowKeyWarning() =>
        KeyWarning = Key.Chord is { } chord ? Join(chord.WarningsAsTrigger(QuickChat.TriggerField)) : null;

    private static string? Join(IEnumerable<Problem> problems)
    {
        var text = string.Join(" ", problems.Select(p => p.Message));
        return text.Length > 0 ? text : null;
    }
}
