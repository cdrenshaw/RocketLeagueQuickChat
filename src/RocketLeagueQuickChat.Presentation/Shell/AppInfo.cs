namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>What the host knows about this copy of the app.</summary>
/// <param name="Version">The release, or a development version.</param>
/// <param name="DataFolder">Where the quick chats and settings are.</param>
/// <param name="LogsFolder">Where the log files are.</param>
/// <param name="LicenseFile">This app's license, beside the program.</param>
/// <param name="NoticesFile">The licenses of everything it's built with, beside the program.</param>
/// <param name="RepositoryUrl">The source code.</param>
/// <param name="IsTrialRun">It runs on a data folder of its own, so it leaves Windows' list of startup apps alone.</param>
public sealed record AppInfo(
    string Version,
    string DataFolder,
    string LogsFolder,
    string LicenseFile,
    string NoticesFile,
    string RepositoryUrl,
    bool IsTrialRun);
