using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>The update log (2400s).</summary>
internal static partial class UpdateLog
{
    [LoggerMessage(EventId = 2401, Level = LogLevel.Debug, Message = "Updates aren't available in this build")]
    public static partial void Unsupported(ILogger logger);

    [LoggerMessage(EventId = 2402, Level = LogLevel.Information, Message = "Checking for updates (manual: {Manual})")]
    public static partial void Checking(ILogger logger, bool manual);

    [LoggerMessage(EventId = 2403, Level = LogLevel.Information, Message = "Up to date at {Version}")]
    public static partial void UpToDate(ILogger logger, string version);

    [LoggerMessage(EventId = 2404, Level = LogLevel.Information, Message = "Version {Version} is ready to install")]
    public static partial void Ready(ILogger logger, string version);

    [LoggerMessage(EventId = 2405, Level = LogLevel.Warning, Message = "Checking for updates failed (manual: {Manual})")]
    public static partial void CheckFailed(ILogger logger, Exception exception, bool manual);

    [LoggerMessage(EventId = 2406, Level = LogLevel.Information, Message = "Restarting to install {Version}")]
    public static partial void RestartingToUpdate(ILogger logger, string version);

    [LoggerMessage(EventId = 2407, Level = LogLevel.Information, Message = "Installing {Version} after exit")]
    public static partial void ApplyingOnExit(ILogger logger, string version);

    [LoggerMessage(EventId = 2408, Level = LogLevel.Error, Message = "Installing the update failed")]
    public static partial void ApplyFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 2409, Level = LogLevel.Debug, Message = "Skipped the automatic update check: {Reason}")]
    public static partial void AutomaticCheckSkipped(ILogger logger, string reason);

    [LoggerMessage(EventId = 2410, Level = LogLevel.Error, Message = "An update state handler threw")]
    public static partial void StateHandlerFailed(ILogger logger, Exception exception);
}
