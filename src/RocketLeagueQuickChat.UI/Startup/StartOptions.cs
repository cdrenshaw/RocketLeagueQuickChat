namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>How the app was started.</summary>
/// <param name="StartInTray">Show only the tray icon. Start with Windows uses this.</param>
internal sealed record StartOptions(bool StartInTray)
{
    public const string TrayArgument = "--tray";

    /// <summary>In any letter case. Arguments this version doesn't know are ignored.</summary>
    public static StartOptions Parse(IEnumerable<string> arguments) =>
        new(arguments.Contains(TrayArgument, StringComparer.OrdinalIgnoreCase));
}
