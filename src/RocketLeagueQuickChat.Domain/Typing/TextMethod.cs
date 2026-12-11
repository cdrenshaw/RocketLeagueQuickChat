namespace RocketLeagueQuickChat.Domain.Typing;

/// <summary>How characters are sent to the game. The chat key and Enter are always key presses.</summary>
public enum TextMethod
{
    /// <summary>
    /// Each character as the key press that types it on the game's keyboard layout, with Shift where needed. Characters
    /// that need AltGr or a dead key can't be typed this way.
    /// </summary>
    KeyPresses,

    /// <summary>Each character as a Unicode character event: any character, but some games ignore these.</summary>
    Unicode,
}
