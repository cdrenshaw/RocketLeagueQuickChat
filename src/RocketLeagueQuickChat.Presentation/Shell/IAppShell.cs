namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>The app around the view models: its window and its life. The UI thread only.</summary>
public interface IAppShell
{
    /// <summary>
    /// Opens the window, or brings it to the front. Only ever after the player asked for it: it takes the keyboard from
    /// whatever is in front.
    /// </summary>
    void ShowWindow();

    /// <summary>Stops everything and ends the app. Calling it again changes nothing.</summary>
    Task ExitAsync();
}
