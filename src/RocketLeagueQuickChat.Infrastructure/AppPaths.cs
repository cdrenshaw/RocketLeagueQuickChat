using RocketLeagueQuickChat.Application;

namespace RocketLeagueQuickChat.Infrastructure;

/// <summary>Where the app keeps its data: the database and the logs, in the roaming profile (ADR 0004).</summary>
public sealed class AppPaths
{
    public const string FolderName = "RocketLeagueQuickChat";
    public const string DatabaseFileName = "quickchat.db";
    public const string LogsFolderName = "logs";

    internal const string NoApplicationDataMessage =
        "RL Quick Chat couldn't find the AppData folder of your Windows profile, where it keeps your quick chats, so it can't start.";

    /// <summary>Paths in <paramref name="dataFolder"/>, which must be a full path.</summary>
    public AppPaths(string dataFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataFolder);
        if (!Path.IsPathFullyQualified(dataFolder))
        {
            throw new ArgumentException("The data folder must be a full path.", nameof(dataFolder));
        }

        DataFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataFolder));
        DatabasePath = Path.Combine(DataFolder, DatabaseFileName);
        LogsFolder = Path.Combine(DataFolder, LogsFolderName);
    }

    public string DataFolder { get; }

    public string DatabasePath { get; }

    public string LogsFolder { get; }

    /// <summary>%APPDATA%\RocketLeagueQuickChat. A profile with no usable AppData folder is a <see cref="UserFacingException"/>.</summary>
    public static AppPaths ForCurrentUser() => InApplicationData(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    internal static AppPaths InApplicationData(string applicationData) =>
        Path.IsPathFullyQualified(applicationData)
            ? new(Path.Combine(applicationData, FolderName))
            : throw new UserFacingException(NoApplicationDataMessage);
}
