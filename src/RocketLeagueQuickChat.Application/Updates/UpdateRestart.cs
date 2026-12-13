namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>How the app starts again once an update is installed. It always does.</summary>
public enum UpdateRestart
{
    /// <summary>With its window, because the player is waiting for it.</summary>
    WithWindow,

    /// <summary>In the tray, where the player wants it.</summary>
    InTray,
}
