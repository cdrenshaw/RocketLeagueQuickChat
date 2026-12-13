using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Settings;

/// <summary>The key that opens one chat in the game.</summary>
public sealed partial class ChatKeyViewModel : ObservableObject
{
    public const string ModifierMessage = "Press one key on its own, without Ctrl, Alt or Shift.";

    private readonly QuickChatOverview overview;
    private readonly SettingsService settings;
    private readonly ServiceCalls calls;
    private readonly ChoiceViewModel<ushort?> key;
    private ConfigurationSnapshot? shown;
    private string? storeProblem;
    private bool isAsked;
    private bool isForEditor;

    internal ChatKeyViewModel(
        Channel channel,
        QuickChatOverview overview,
        SettingsService settings,
        IHotkeySource hotkeys,
        ServiceCalls calls,
        ILogger recorderLogger)
    {
        this.overview = overview;
        this.settings = settings;
        this.calls = calls;
        Channel = channel;
        Name = $"{channel} chat key";
        Recorder = new KeyRecorderViewModel(
            hotkeys,
            new KeyRecorderTexts(
                Name,
                "Press the game's key… (Esc cancels)",
                $"Press the key that opens {channel} chat in the game. Escape cancels.",
                $"Press Enter, then the key that opens {channel} chat in the game."),
            WhyNot,
            recorderLogger);
        key = new ChoiceViewModel<ushort?>(null, StoreAsync);
        key.PropertyChanged += OnKeyShown;
        Recorder.PropertyChanged += OnRecorderChanged;
        Recorder.Picked += OnPicked;
    }

    /// <summary>The editor sent the player here: bring this key into view and record.</summary>
    public event EventHandler? Wanted;

    /// <summary>The key the editor asked for is picked and has come up, so it can't type into the message any more.</summary>
    internal event EventHandler? PickedForEditor;

    public Channel Channel { get; }

    /// <summary>"Party chat key".</summary>
    public string Name { get; }

    public KeyRecorderViewModel Recorder { get; }

    /// <summary>Why the last key didn't do. The recorder speaks first, because that's what the player is doing.</summary>
    public string? Problem => Recorder.Refusal ?? storeProblem;

    /// <summary>What doesn't work without this key.</summary>
    [ObservableProperty]
    public partial string? Caution { get; private set; }

    /// <summary>Done once every change so far has been stored or has failed.</summary>
    internal Task LastChange => key.LastChange;

    /// <summary>
    /// The view tells this, because only it knows when a key comes up. With a problem the player stays here, where it says why,
    /// and whether there is one is only known once the key has been stored.
    /// </summary>
    public async Task OnKeyReleasedAsync()
    {
        if (!isForEditor)
        {
            return;
        }

        isForEditor = false;
        await LastChange;
        if (Problem is null && !Recorder.IsRecording)
        {
            PickedForEditor?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void Ask()
    {
        isAsked = true;
        Wanted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The player has left the page. The next key they pick here is their own idea.</summary>
    internal void StopAsking()
    {
        isAsked = false;
        isForEditor = false;
    }

    internal void Show(ConfigurationSnapshot snapshot)
    {
        // Something has changed since, so what was wrong then may be fine now: the chat that had this key has another one, say.
        if (!ReferenceEquals(snapshot, shown))
        {
            shown = snapshot;
            SetStoreProblem(null);
        }

        var stored = snapshot.Settings.ChannelKeys.KeyFor(Channel);
        key.Show(stored);
        Caution = stored is null ? $"{Channel} messages aren't typed until you set it." : null;
    }

    /// <summary>The game's own default. For Party chat that's no key, because the game has none.</summary>
    [RelayCommand]
    private void Reset()
    {
        Recorder.Cancel();
        SetStoreProblem(null);
        key.Value = ChannelKeyBindings.Default.KeyFor(Channel);
    }

    private void OnPicked(object? sender, EventArgs e)
    {
        SetStoreProblem(null);
        key.Value = Recorder.Chord?.Key;
    }

    private void OnKeyShown(object? sender, PropertyChangedEventArgs e) =>
        Recorder.Chord = key.Value is { } shownKey ? new KeyChord(shownKey) : null;

    private void OnRecorderChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(KeyRecorderViewModel.Refusal))
        {
            OnPropertyChanged(nameof(Problem));
        }
        else if (e.PropertyName == nameof(KeyRecorderViewModel.IsRecording) && Recorder.IsRecording)
        {
            // Only this one recording was asked for. If it ends without a key, the next one is the player's own.
            isForEditor = isAsked;
            isAsked = false;
        }
    }

    private string? WhyNot(KeyChord chord)
    {
        if (chord.Modifiers != KeyModifiers.None)
        {
            return ModifierMessage;
        }

        var keys = overview.Snapshot.WithChannelKey(Channel, chord.Key);
        return keys.IsValid ? null : keys.Problems[0].Message;
    }

    private async Task StoreAsync(ushort? choice)
    {
        try
        {
            _ = await settings.SetChannelKeyAsync(Channel, choice, CancellationToken.None);
        }
        catch (Exception exception)
        {
            SetStoreProblem(calls.Describe(exception));
        }

        overview.Refresh();
    }

    private void SetStoreProblem(string? problem)
    {
        storeProblem = problem;
        OnPropertyChanged(nameof(Problem));
    }
}
