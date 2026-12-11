namespace RocketLeagueQuickChat.Domain.Keys;

/// <summary>
/// Modifiers a trigger may use. The Windows key is deliberately absent: Windows reserves most Win+key combinations.
/// </summary>
[Flags]
public enum KeyModifiers
{
    None = 0,
    Control = 1,
    Alt = 2,
    Shift = 4,
}
