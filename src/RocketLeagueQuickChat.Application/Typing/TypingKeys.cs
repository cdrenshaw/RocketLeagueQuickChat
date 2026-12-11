namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>Key codes typing needs that Domain's <c>VirtualKeys</c> doesn't name. End, Enter, Escape, CapsLock and LeftShift come from there.</summary>
internal static class TypingKeys
{
    public const ushort EnterScanCode = 0x1C;

    public const ushort EscapeScanCode = 0x01;

    public const ushort CapsLockScanCode = 0x3A;
}
