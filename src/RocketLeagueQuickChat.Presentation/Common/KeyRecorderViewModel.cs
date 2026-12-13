using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>
/// Picks a key by pressing it. Every hotkey is paused meanwhile, so a key that already belongs to a quick chat can be pressed
/// without typing that message. Which keys will do is up to its owner.
/// </summary>
public sealed partial class KeyRecorderViewModel : ObservableObject
{
    public const string WindowsKeyMessage = "Press a key without the Windows key.";

    private readonly IHotkeySource hotkeys;
    private readonly Func<KeyChord, string?> whyNot;
    private readonly ILogger logger;

    /// <param name="hotkeys">Paused while recording.</param>
    /// <param name="texts">What it says.</param>
    /// <param name="whyNot">Why a key can't be used, or null if it can.</param>
    /// <param name="logger">For failures the player can do nothing about.</param>
    internal KeyRecorderViewModel(IHotkeySource hotkeys, KeyRecorderTexts texts, Func<KeyChord, string?> whyNot, ILogger logger)
    {
        this.hotkeys = hotkeys;
        this.whyNot = whyNot;
        Texts = texts;
        this.logger = logger;
    }

    /// <summary>
    /// The player picked a key or removed it. Not raised when <see cref="Chord"/> is only set to show something, so an owner
    /// that stores what is picked doesn't store that again.
    /// </summary>
    public event EventHandler? Picked;

    public KeyRecorderTexts Texts { get; }

    /// <summary>The key shown, or null for none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text))]
    [NotifyPropertyChangedFor(nameof(SpokenText))]
    [NotifyPropertyChangedFor(nameof(HasChord))]
    [NotifyCanExecuteChangedFor(nameof(ClearCommand))]
    public partial KeyChord? Chord { get; internal set; }

    public bool HasChord => Chord is not null;

    /// <summary>"Ctrl+F1", or "No key".</summary>
    public string Text => Chord?.DisplayText ?? "No key";

    /// <summary>"Party chat key: No key". A screen reader says it instead of the text alone.</summary>
    public string SpokenText => $"{Texts.Name}: {Text}";

    [ObservableProperty]
    public partial bool IsRecording { get; private set; }

    /// <summary>The modifiers held so far, "Ctrl+Shift+…", or empty.</summary>
    [ObservableProperty]
    public partial string Held { get; private set; } = "";

    /// <summary>Why the key just pressed can't be used. Recording goes on, so the next press can be a better one.</summary>
    [ObservableProperty]
    public partial string? Refusal { get; private set; }

    /// <summary>The editor opened for a new quick chat: the view starts recording once it's on screen and has the keyboard.</summary>
    public bool RecordWhenShown { get; internal set; }

    /// <summary>Recording stopped without a key: Esc, another window, or the focus went elsewhere.</summary>
    public void Cancel() => End();

    /// <summary>Shows which modifiers are down while no other key is.</summary>
    public void ShowHeld(KeyModifiers modifiers)
    {
        if (IsRecording)
        {
            Held = Describe(modifiers);
        }
    }

    /// <summary>A key other than a modifier went down while recording. Keeps it, or says why not and goes on.</summary>
    public void Press(ushort key, KeyModifiers modifiers, bool isWindowsKeyDown)
    {
        if (!IsRecording)
        {
            return;
        }

        if (key == VirtualKeys.Escape)
        {
            End();
            return;
        }

        // Emptied first, so that a screen reader also says it when the same key is refused again.
        Refusal = null;
        var chord = new KeyChord(key, modifiers);
        Refusal = isWindowsKeyDown ? WindowsKeyMessage : whyNot(chord);
        if (Refusal is null)
        {
            End();
            Chord = chord;
            Picked?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    private void Start()
    {
        RecordWhenShown = false;
        if (IsRecording)
        {
            return;
        }

        // Paused before anyone hears of it: a view that can't take the keyboard cancels right away.
        _ = LogFailureAsync(() => hotkeys.SuspendForCaptureAsync(CancellationToken.None));
        Refusal = null;
        Held = "";
        IsRecording = true;
    }

    [RelayCommand(CanExecute = nameof(HasChord))]
    private void Clear()
    {
        End();
        Chord = null;
        Picked?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Once for each start. Pausing and resuming are queued for the input thread in the order they're called, so neither has
    /// to be waited for: a resume can't overtake its pause.
    /// </summary>
    private void End()
    {
        RecordWhenShown = false;
        if (!IsRecording)
        {
            return;
        }

        _ = LogFailureAsync(() => hotkeys.ResumeAfterCaptureAsync(CancellationToken.None));
        Refusal = null;
        Held = "";
        IsRecording = false;
    }

    private async Task LogFailureAsync(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (Exception exception)
        {
            PresentationLog.CaptureFailed(logger, exception);
        }
    }

    private static string Describe(KeyModifiers modifiers)
    {
        List<string> names = [];
        if (modifiers.HasFlag(KeyModifiers.Control))
        {
            names.Add("Ctrl");
        }

        if (modifiers.HasFlag(KeyModifiers.Alt))
        {
            names.Add("Alt");
        }

        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            names.Add("Shift");
        }

        return names.Count == 0 ? "" : string.Join("+", names) + "+…";
    }
}
