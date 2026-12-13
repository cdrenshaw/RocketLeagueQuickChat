using RocketLeagueQuickChat.Application;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>How the app was started.</summary>
/// <param name="StartInTray">Show only the tray icon. Start with Windows uses this.</param>
/// <param name="IsAfterUpdate">The updater started the app, whether or not it managed to install the update.</param>
internal sealed record StartOptions(bool StartInTray, bool IsAfterUpdate)
{
    /// <summary>In any letter case. Arguments this version doesn't know are ignored.</summary>
    public static StartOptions Parse(IEnumerable<string> arguments, bool isAfterUpdate) =>
        new(arguments.Contains(StartArguments.Tray, StringComparer.OrdinalIgnoreCase), isAfterUpdate);
}
