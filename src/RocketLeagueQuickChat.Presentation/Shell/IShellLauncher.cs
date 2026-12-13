using RocketLeagueQuickChat.Application;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>Opens things with whatever Windows opens them with.</summary>
public interface IShellLauncher
{
    /// <summary>
    /// Opens a folder, a file or an address. A <see cref="UserFacingException"/> if Windows can't. Only ever what the app itself
    /// names, never something from a message or a file.
    /// </summary>
    Task OpenAsync(string target);
}
