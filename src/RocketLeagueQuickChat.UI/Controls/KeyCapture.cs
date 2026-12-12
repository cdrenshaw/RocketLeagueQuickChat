using System.Windows.Input;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Chats;

namespace RocketLeagueQuickChat.UI.Controls;

/// <summary>
/// Turns key events into what the recorder understands. A key that is held repeats, so each key counts once and is then
/// swallowed until it comes up: the one that starts a recording, the one that ends it, and one that was down before. Otherwise
/// it would be picked, or go on to type into the message box. WPF's repeat flag can't tell: it forgets the held key as soon as
/// any other key comes up.
/// </summary>
/// <param name="isDown">Whether a key is down at this moment.</param>
internal sealed class KeyCapture(Func<Key, bool> isDown)
{
    private static readonly Key[] Keys = [.. Enum.GetValues<Key>().Distinct().Where(key => key != Key.None && !IsModifier(key))];

    private readonly HashSet<Key> ignored = [];
    private Key picked;

    /// <summary>The recording this capture feeds.</summary>
    public KeyRecorderViewModel? Recorder { get; set; }

    /// <summary>The key that was picked has come up, so the keyboard is the player's again.</summary>
    public event EventHandler? Released;

    /// <summary>The real key. WPF puts it elsewhere for Alt combinations, dead keys and input methods.</summary>
    public static Key RealKey(Key key, Key systemKey, Key imeProcessedKey, Key deadCharProcessedKey) => key switch
    {
        Key.System => systemKey,
        Key.ImeProcessed => imeProcessedKey,
        Key.DeadCharProcessed => deadCharProcessedKey,
        _ => key,
    };

    /// <summary>
    /// Starts a recording. Whatever is down already was pressed for something else: the N of the Ctrl+N that opened the editor,
    /// say.
    /// </summary>
    public void Start()
    {
        if (Recorder is not { IsRecording: false } recorder)
        {
            return;
        }

        picked = Key.None;
        ignored.Clear();
        ignored.UnionWith(Keys.Where(isDown));
        recorder.StartCommand.Execute(null);
    }

    /// <summary>A key went down, or repeats. True when nobody else may have it.</summary>
    public bool KeyDown(Key key, ModifierKeys modifiers, bool isRepeat)
    {
        if (ignored.Contains(key) || (picked != Key.None && key == picked))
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

            // A repeat was held when the focus came here, so it was pressed for something else.
            if (!isRepeat)
            {
                Start();
                _ = ignored.Add(key);
            }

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

            // Refused, or Escape, which ends a recording without a key.
            if (recorder.IsRecording || key == Key.Escape)
            {
                _ = ignored.Add(key);
            }
            else
            {
                picked = key;
            }
        }

        return true;
    }

    /// <summary>A key came up. True when nobody else may know.</summary>
    public bool KeyUp(Key key, ModifierKeys modifiers)
    {
        if (ignored.Remove(key))
        {
            return true;
        }

        if (picked != Key.None && key == picked)
        {
            picked = Key.None;
            Released?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (Recorder is not { IsRecording: true } recorder)
        {
            return false;
        }

        recorder.ShowHeld(From(modifiers));
        return true;
    }

    /// <summary>The keyboard went elsewhere, so no key's release will arrive here any more.</summary>
    public void Forget()
    {
        picked = Key.None;
        ignored.Clear();
        Recorder?.Cancel();
    }

    private static bool IsModifier(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private static KeyModifiers From(ModifierKeys modifiers) =>
        (modifiers.HasFlag(ModifierKeys.Control) ? KeyModifiers.Control : KeyModifiers.None)
        | (modifiers.HasFlag(ModifierKeys.Alt) ? KeyModifiers.Alt : KeyModifiers.None)
        | (modifiers.HasFlag(ModifierKeys.Shift) ? KeyModifiers.Shift : KeyModifiers.None);
}
