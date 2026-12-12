using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// One hotkey press. <see cref="Timestamp"/> is <see cref="TimeProvider.GetTimestamp"/> of the container's
/// <see cref="TimeProvider"/> when Windows queued the press, to about 16 ms: a press that had to wait is as old as its
/// wait. <see cref="CapsLockOn"/> is the Caps Lock toggle, read on the input thread when it takes the press.
/// </summary>
public readonly record struct HotkeyPress(Guid ChatId, KeyChord Chord, bool CapsLockOn, long Timestamp);
