namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>How the injector puts one key event into SendInput (ADR 0005).</summary>
public enum KeySendMode
{
    /// <summary>
    /// wVk = 0, wScan = <see cref="PhysicalKey.ScanCode"/>, KEYEVENTF_SCANCODE (| KEYUP). Text characters and Shift. Never
    /// extended.
    /// </summary>
    ScanCode,

    /// <summary>
    /// wVk = <see cref="PhysicalKey.VirtualKey"/>, wScan = <see cref="PhysicalKey.ScanCode"/>, no KEYEVENTF_SCANCODE;
    /// KEYEVENTF_EXTENDEDKEY when <see cref="PhysicalKey.IsExtended"/> (| KEYUP). The chat key, End, Enter and Esc: the
    /// game drops the extended marker from injected scan codes, so End sent by scan code types 1.
    /// </summary>
    VirtualKey,
}
