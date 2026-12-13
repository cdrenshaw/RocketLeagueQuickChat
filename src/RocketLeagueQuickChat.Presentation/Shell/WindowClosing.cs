namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>What becomes of the window when the player closes it.</summary>
public enum WindowClosing
{
    /// <summary>It stays: the player went back to what they were doing, or is being asked something.</summary>
    Stay,

    /// <summary>It goes, and the app works on from the tray.</summary>
    Hide,

    /// <summary>The app ends.</summary>
    Exit,
}
