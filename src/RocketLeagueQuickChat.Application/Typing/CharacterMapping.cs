namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// How one character is typed on a keyboard layout with Caps Lock off. <see cref="CapsLockFlipsShift"/>: with Caps Lock
/// on, the opposite Shift state gives the same character (letters on US and UK layouts).
/// </summary>
public readonly record struct CharacterMapping(PhysicalKey Key, bool Shift, bool CapsLockFlipsShift);
