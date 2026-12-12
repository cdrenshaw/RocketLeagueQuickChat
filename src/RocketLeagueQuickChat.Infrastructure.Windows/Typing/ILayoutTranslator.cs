namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>
/// Windows' keyboard layout functions for one layout, behind a seam: a test can't load another layout without changing the
/// player's, so dead keys, AltGr and odd Caps Lock behaviour are tested with fakes.
/// </summary>
internal interface ILayoutTranslator
{
    /// <summary>MapVirtualKeyExW with MAPVK_VSC_TO_VK_EX: the key that a scan code sent on its own presses, or 0.</summary>
    ushort KeyAt(ushort scanCode);

    /// <summary>
    /// MapVirtualKeyExW with MAPVK_VK_TO_VSC_EX: the scan code, or 0. The high byte is the 0xE0 or 0xE1 prefix where Windows
    /// gives one, which it doesn't for End and the other navigation keys (see <see cref="Win32KeyLayout.MapVirtualKey"/>).
    /// </summary>
    uint ScanCodeFor(ushort virtualKey);

    /// <summary>The single character the key types, or null when it types none, several, or is a dead key.</summary>
    char? CharacterOf(ushort virtualKey, uint scanCode, bool shift, bool capsLock);
}
