using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>A quick chat's trigger, to register as a hotkey.</summary>
public readonly record struct HotkeyBinding(Guid ChatId, KeyChord Chord);
