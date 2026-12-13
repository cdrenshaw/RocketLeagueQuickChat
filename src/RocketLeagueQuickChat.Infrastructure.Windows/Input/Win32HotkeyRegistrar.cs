using System.Runtime.InteropServices;
using RocketLeagueQuickChat.Domain.Keys;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>
/// Hotkeys of the calling thread: registered with no window, so Windows posts WM_HOTKEY to that thread's queue. The input
/// thread only, for both members.
/// </summary>
internal sealed class Win32HotkeyRegistrar : IHotkeyRegistrar
{
    public int Register(int id, KeyChord chord) =>
        ErrorUnless(PInvoke.RegisterHotKey(default, id, ModifiersOf(chord.Modifiers), chord.Key));

    public int Unregister(int id) => ErrorUnless(PInvoke.UnregisterHotKey(default, id));

    /// <summary>
    /// Windows' modifier bits aren't ours (Alt is 1 there and Control is 2), so each is mapped by name. MOD_NOREPEAT
    /// always, though some repeats of a held trigger seem to get through, and it doesn't cover a key that's already down.
    /// <see cref="HotkeyTable"/> takes care of both.
    /// </summary>
    internal static HOT_KEY_MODIFIERS ModifiersOf(KeyModifiers modifiers)
    {
        var result = HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if (modifiers.HasFlag(KeyModifiers.Control))
        {
            result |= HOT_KEY_MODIFIERS.MOD_CONTROL;
        }

        if (modifiers.HasFlag(KeyModifiers.Alt))
        {
            result |= HOT_KEY_MODIFIERS.MOD_ALT;
        }

        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            result |= HOT_KEY_MODIFIERS.MOD_SHIFT;
        }

        return result;
    }

    /// <summary>A failure must never read as success, even if Windows left no error code.</summary>
    private static int ErrorUnless(bool succeeded) =>
        succeeded ? 0 : Math.Max(1, Marshal.GetLastPInvokeError());
}
