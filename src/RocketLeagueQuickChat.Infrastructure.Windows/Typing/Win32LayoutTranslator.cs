using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <remarks>
/// The layout is the player's, borrowed from Windows. It's never loaded, activated or unloaded here.
/// </remarks>
internal sealed class Win32LayoutTranslator(HKL layout) : ILayoutTranslator
{
    /// <summary>
    /// Translate without changing the keyboard's state, so a dead key the player has typed elsewhere isn't lost. Windows 10
    /// 1607 and later.
    /// </summary>
    private const uint KeepKeyboardState = 0x4;

    private const byte Down = 0x80;
    private const byte Toggled = 0x01;

    public ushort KeyAt(ushort scanCode) =>
        (ushort)PInvoke.MapVirtualKeyEx(scanCode, MAP_VIRTUAL_KEY_TYPE.MAPVK_VSC_TO_VK_EX, layout);

    public uint ScanCodeFor(ushort virtualKey) =>
        PInvoke.MapVirtualKeyEx(virtualKey, MAP_VIRTUAL_KEY_TYPE.MAPVK_VK_TO_VSC_EX, layout);

    public unsafe char? CharacterOf(ushort virtualKey, uint scanCode, bool shift, bool capsLock)
    {
        Span<byte> state = stackalloc byte[256];
        state.Clear();
        if (shift)
        {
            state[(int)VIRTUAL_KEY.VK_SHIFT] = Down;
            state[(int)VIRTUAL_KEY.VK_LSHIFT] = Down;
        }

        if (capsLock)
        {
            state[(int)VIRTUAL_KEY.VK_CAPITAL] = Toggled;
        }

        Span<char> typed = stackalloc char[8];
        fixed (byte* keys = state)
        fixed (char* buffer = typed)
        {
            // 1 is one character. A negative result is a dead key, 0 is nothing, and more is several characters.
            return PInvoke.ToUnicodeEx(virtualKey, scanCode, keys, buffer, typed.Length, KeepKeyboardState, layout) == 1 ? typed[0] : null;
        }
    }
}
