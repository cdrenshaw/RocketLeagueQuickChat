namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// How one character is typed on a keyboard layout with Caps Lock off. <see cref="CapsLockFlipsShift"/>: with Caps Lock
/// on, the opposite Shift state gives the same character and the same Shift state no longer does (letters on US and UK
/// layouts; never Space, which types a space either way).
/// </summary>
public readonly record struct CharacterMapping(PhysicalKey Key, bool Shift, bool CapsLockFlipsShift);
