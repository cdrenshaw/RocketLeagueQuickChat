using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>The update log (2400s).</summary>
internal static partial class UpdateLog
{
    [LoggerMessage(EventId = 2401, Level = LogLevel.Debug, Message = "Updates aren't available in this build")]
    public static partial void Unsupported(ILogger logger);

    [LoggerMessage(EventId = 2402, Level = LogLevel.Information, Message = "Checking for updates (manual: {Manual})")]
    public static partial void Checking(ILogger logger, bool manual);

    [LoggerMessage(EventId = 2403, Level = LogLevel.Information, Message = "Up to date")]
    public static partial void UpToDate(ILogger logger);

    [LoggerMessage(EventId = 2404, Level = LogLevel.Information, Message = "Version {Version} is ready to install")]
    public static partial void Ready(ILogger logger, string version);

    [LoggerMessage(EventId = 2405, Level = LogLevel.Warning, Message = "Checking for updates failed (manual: {Manual})")]
    public static partial void CheckFailed(ILogger logger, Exception exception, bool manual);

    [LoggerMessage(EventId = 2406, Level = LogLevel.Information, Message = "Installing {Version} once the app has ended (restart: {Restart})")]
    public static partial void Installing(ILogger logger, string version, UpdateRestart restart);

    [LoggerMessage(EventId = 2407, Level = LogLevel.Error, Message = "The updater couldn't be started")]
    public static partial void InstallFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 2408, Level = LogLevel.Debug, Message = "Didn't check for updates: the player turned it off")]
    public static partial void AutomaticCheckOff(ILogger logger);

    [LoggerMessage(EventId = 2409, Level = LogLevel.Error, Message = "An update state handler threw")]
    public static partial void StateHandlerFailed(ILogger logger, Exception exception);
}
