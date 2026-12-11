namespace RocketLeagueQuickChat.Application.Autostart;

/// <summary>
/// The current user's Run entry. Synchronous; called on the UI or startup thread. Members may throw
/// <see cref="IOException"/>, <see cref="UnauthorizedAccessException"/> or
/// <see cref="System.Security.SecurityException"/>, which the service wraps.
/// </summary>
public interface IAutostart
{
    /// <summary>From the Run value and Task Manager's startup approval flag.</summary>
    AutostartState GetState();

    /// <summary>Writes the Run value, starting the app in the tray.</summary>
    void Enable();

    /// <summary>Deletes the Run value if present.</summary>
    void Disable();

    /// <summary>Rewrites the Run value's path when the value exists, so it follows the installed app.</summary>
    void RefreshIfPresent();
}
