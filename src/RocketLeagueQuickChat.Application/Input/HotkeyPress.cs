using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// One hotkey press. <see cref="Timestamp"/> is <see cref="TimeProvider.GetTimestamp"/> of the container's
/// <see cref="TimeProvider"/>, taken when the hotkey message is dequeued. <see cref="CapsLockOn"/> is the Caps Lock
/// toggle, read on the input thread at that moment.
/// </summary>
public readonly record struct HotkeyPress(Guid ChatId, KeyChord Chord, bool CapsLockOn, long Timestamp);
