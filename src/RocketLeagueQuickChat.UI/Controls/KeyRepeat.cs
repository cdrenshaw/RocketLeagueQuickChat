using System.Windows.Input;
using System.Windows.Interop;

namespace RocketLeagueQuickChat.UI.Controls;

/// <summary>
/// Whether the key that goes down was down already. <see cref="KeyEventArgs.IsRepeat"/> only compares it with the last key WPF
/// saw go down, and forgets that one as soon as any key comes up. Held a moment too long after another key, Delete would
/// delete again. Windows says it in the message itself.
/// </summary>
internal static class KeyRepeat
{
    /// <summary>In the lParam of a key-down message: the key was down before it.</summary>
    private const long WasDown = 1L << 30;

    /// <summary>About the key-down event that is being handled. For a key that comes up it's always true.</summary>
    public static bool IsRepeat => (ComponentDispatcher.CurrentKeyboardMessage.lParam & WasDown) != 0;
}
