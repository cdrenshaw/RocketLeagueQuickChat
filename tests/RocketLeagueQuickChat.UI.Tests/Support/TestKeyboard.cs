using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace RocketLeagueQuickChat.UI.Tests.Support;

/// <summary>
/// Sends key events through WPF's own routing. Which keys are held comes from the test, not from the keyboard of whoever runs
/// it. On the UI thread.
/// </summary>
internal sealed class TestKeyboard : KeyboardDevice
{
    private static readonly Lazy<TestKeyboard> Shared = new(() => new TestKeyboard());
    private static readonly PropertyInfo Message = typeof(ComponentDispatcher).GetProperty("UnsecureCurrentKeyboardMessage", BindingFlags.Static | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("WPF keeps the message of a key event elsewhere now.");

    private IReadOnlyCollection<Key> held = [];

    private TestKeyboard()
        : base(InputManager.Current)
    {
    }

    /// <summary>
    /// The key goes down, or repeats, while <paramref name="held"/> are down. True when someone took it. WPF's own repeat flag
    /// is never set, as when another key has just come up.
    /// </summary>
    public static bool Down(UIElement element, Key key, bool isRepeat = false, params Key[] held) =>
        Send(element, key, Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent, isRepeat, held);

    /// <summary>The key comes up.</summary>
    public static bool Up(UIElement element, Key key) =>
        Send(element, key, Keyboard.PreviewKeyUpEvent, Keyboard.KeyUpEvent, isRepeat: false, []);

    protected override KeyStates GetKeyStatesFromSystem(Key key) => held.Contains(key) ? KeyStates.Down : KeyStates.None;

    private static bool Send(UIElement element, Key key, RoutedEvent preview, RoutedEvent main, bool isRepeat, Key[] held)
    {
        var keyboard = Shared.Value;
        keyboard.held = held;
        Message.SetValue(null, new MSG { lParam = isRepeat ? 1 << 30 : 0 });
        try
        {
            var source = new NoScreen { RootVisual = element };
            var handled = false;
            foreach (var routedEvent in new[] { preview, main })
            {
                var e = new KeyEventArgs(keyboard, source, 0, key) { RoutedEvent = routedEvent, Handled = handled };
                element.RaiseEvent(e);
                handled = e.Handled;
            }

            return handled;
        }
        finally
        {
            keyboard.held = [];
            Message.SetValue(null, default(MSG));
        }
    }

    /// <summary>A key event has to come from somewhere.</summary>
    private sealed class NoScreen : PresentationSource
    {
        public override Visual RootVisual { get; set; } = null!;

        public override bool IsDisposed => false;

        protected override CompositionTarget GetCompositionTargetCore() => null!;
    }
}
