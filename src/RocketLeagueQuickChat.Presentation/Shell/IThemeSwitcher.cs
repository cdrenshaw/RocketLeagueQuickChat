using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>How the app looks. The UI thread only.</summary>
public interface IThemeSwitcher
{
    /// <summary>From now on, and at once for everything on screen.</summary>
    void Use(Theme choice);
}
