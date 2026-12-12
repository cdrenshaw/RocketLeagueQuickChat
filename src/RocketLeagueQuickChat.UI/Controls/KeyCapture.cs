using System.Windows.Input;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Chats;

namespace RocketLeagueQuickChat.UI.Controls;

/// <summary>
/// Turns key events into what the recorder understands. The key that starts or ends a recording is still down at that
/// moment, so it's swallowed until it comes up: otherwise it would go on to type into the message box, or start another
/// recording. It doesn't trust the events' repeat flag, which is also set for a key held since before the window was in
/// front.
/// </summary>
internal sealed class KeyCapture
{
    private Key swallowed;

    /// <summary>The recording this capture feeds.</summary>
    public KeyRecorderViewModel? Recorder { get; set; }

    /// <summary>The key that ended the recording has come up, so the keyboard is the player's again.</summary>
    public event EventHandler? Released;

    /// <summary>The real key. WPF puts it elsewhere for Alt combinations, dead keys and input methods.</summary>
    public static Key RealKey(Key key, Key systemKey, Key imeProcessedKey, Key deadCharProcessedKey) => key switch
    {
        Key.System => systemKey,
        Key.ImeProcessed => imeProcessedKey,
        Key.DeadCharProcessed => deadCharProcessedKey,
        _ => key,
    };

    /// <summary>A key went down, or repeats. True when nobody else may have it.</summary>
    public bool KeyDown(Key key, ModifierKeys modifiers)
    {
        if (swallowed != Key.None && key == swallowed)
        {
            return true;
        }

        if (Recorder is not { } recorder)
        {
            return false;
        }

        if (!recorder.IsRecording)
        {
            if (key is not (Key.Enter or Key.Space) || modifiers != ModifierKeys.None)
            {
                return false;
            }

            swallowed = key;
            recorder.StartCommand.Execute(null);
            return true;
        }

        // Tab leaves the field, as it does everywhere.
        if (key == Key.Tab && (modifiers & ~ModifierKeys.Shift) == ModifierKeys.None)
        {
            recorder.Cancel();
            return false;
        }

        if (IsModifier(key))
        {
            recorder.ShowHeld(From(modifiers));
            return true;
        }

        var virtualKey = KeyInterop.VirtualKeyFromKey(key);
        if (virtualKey is > 0 and <= ushort.MaxValue)
        {
            recorder.Press((ushort)virtualKey, From(modifiers), modifiers.HasFlag(ModifierKeys.Windows));
            if (!recorder.IsRecording)
            {
                swallowed = key;
            }
        }

        return true;
    }

    /// <summary>A key came up. True when nobody else may know.</summary>
    public bool KeyUp(Key key, ModifierKeys modifiers)
    {
        if (swallowed != Key.None && key == swallowed)
        {
            swallowed = Key.None;
            if (Recorder is { IsRecording: false })
            {
                Released?.Invoke(this, EventArgs.Empty);
            }

            return true;
        }

        if (Recorder is not { IsRecording: true } recorder)
        {
            return false;
        }

        recorder.ShowHeld(From(modifiers));
        return true;
    }

    /// <summary>The keyboard went elsewhere, so the key's release will never arrive here.</summary>
    public void Forget()
    {
        swallowed = Key.None;
        Recorder?.Cancel();
    }

    private static bool IsModifier(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private static KeyModifiers From(ModifierKeys modifiers) =>
        (modifiers.HasFlag(ModifierKeys.Control) ? KeyModifiers.Control : KeyModifiers.None)
        | (modifiers.HasFlag(ModifierKeys.Alt) ? KeyModifiers.Alt : KeyModifiers.None)
        | (modifiers.HasFlag(ModifierKeys.Shift) ? KeyModifiers.Shift : KeyModifiers.None);
}
