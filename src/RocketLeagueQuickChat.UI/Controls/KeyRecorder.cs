using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RocketLeagueQuickChat.Presentation.Chats;

namespace RocketLeagueQuickChat.UI.Controls;

/// <summary>
/// The box that shows a quick chat's key and picks another by pressing it. Its data context is a
/// <see cref="KeyRecorderViewModel"/>. It records only while it has the keyboard, because every hotkey is paused meanwhile.
/// </summary>
internal sealed class KeyRecorder : Button
{
    private readonly KeyCapture capture;
    private Window? window;

    public KeyRecorder()
        : this(Keyboard.IsKeyDown)
    {
    }

    internal KeyRecorder(Func<Key, bool> isDown)
    {
        capture = new KeyCapture(isDown);

        // An input method would turn the key into something else first.
        InputMethod.SetIsInputMethodEnabled(this, false);
        capture.Released += (_, _) => KeyReleased?.Invoke(this, EventArgs.Empty);
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>The key that was picked has come up.</summary>
    public event EventHandler? KeyReleased;

    /// <summary>Takes the keyboard and records. Does nothing when this window isn't the one in use.</summary>
    public void Record()
    {
        if (DataContext is not KeyRecorderViewModel || !IsVisible || window is not { IsActive: true })
        {
            return;
        }

        if (Focus())
        {
            capture.Start();
        }
    }

    protected override void OnClick()
    {
        base.OnClick();
        Record();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        e.Handled |= capture.KeyDown(RealKey(e), Modifiers(e), e.IsRepeat);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        e.Handled |= capture.KeyUp(RealKey(e), Modifiers(e));
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        capture.Forget();
    }

    /// <summary>WPF has a flag for the Windows key, but never sets it.</summary>
    private static ModifierKeys Modifiers(KeyEventArgs e) =>
        e.KeyboardDevice.IsKeyDown(Key.LWin) || e.KeyboardDevice.IsKeyDown(Key.RWin)
            ? e.KeyboardDevice.Modifiers | ModifierKeys.Windows
            : e.KeyboardDevice.Modifiers;

    private static Key RealKey(KeyEventArgs e) => KeyCapture.RealKey(e.Key, e.SystemKey, e.ImeProcessedKey, e.DeadCharProcessedKey);

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        capture.Forget();
        capture.Recorder = e.NewValue as KeyRecorderViewModel;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        window = Window.GetWindow(this);
        if (window is not null)
        {
            window.Deactivated += OnWindowDeactivated;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        capture.Forget();
        if (window is not null)
        {
            window.Deactivated -= OnWindowDeactivated;
            window = null;
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e) => capture.Forget();
}
