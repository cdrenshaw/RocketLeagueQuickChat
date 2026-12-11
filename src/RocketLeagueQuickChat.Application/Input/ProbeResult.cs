namespace RocketLeagueQuickChat.Application.Input;

/// <summary>Whether a key can be registered as a hotkey, or another app holds it.</summary>
public enum ProbeResult
{
    Free,
    InUse,
}
