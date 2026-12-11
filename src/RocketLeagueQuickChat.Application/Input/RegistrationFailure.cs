namespace RocketLeagueQuickChat.Application.Input;

/// <summary>A hotkey Windows wouldn't register. <see cref="ErrorCode"/> is the Win32 error; 1409 means another app holds the key.</summary>
public readonly record struct RegistrationFailure(HotkeyBinding Binding, int ErrorCode);
