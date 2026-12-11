namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// A key as Windows names it: its virtual-key code and its scan code. <see cref="ScanCode"/> is the low byte only; the
/// E0 prefix is <see cref="IsExtended"/>.
/// </summary>
public readonly record struct PhysicalKey(ushort VirtualKey, ushort ScanCode, bool IsExtended);
