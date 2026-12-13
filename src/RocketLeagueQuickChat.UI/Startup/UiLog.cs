using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>Event ids 5101 to 5199. Never a message, a label, or the text of a <c>UserFacingException</c>, which may hold one.</summary>
internal static partial class UiLog
{
    [LoggerMessage(EventId = 5101, Level = LogLevel.Information, Message = "Started in {ElapsedMs} ms")]
    public static partial void Started(ILogger logger, long elapsedMs);

    [LoggerMessage(EventId = 5102, Level = LogLevel.Critical, Message = "RL Quick Chat couldn't start")]
    public static partial void StartFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5103, Level = LogLevel.Warning, Message = "Windows kept power throttling on (error {ErrorCode})")]
    public static partial void ThrottlingStaysOn(ILogger logger, int errorCode);

    [LoggerMessage(EventId = 5104, Level = LogLevel.Error, Message = "An unexpected error in the window")]
    public static partial void UnexpectedError(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5105, Level = LogLevel.Critical, Message = "An unexpected error ended the app")]
    public static partial void Crashed(ILogger logger, Exception? exception);

    [LoggerMessage(EventId = 5106, Level = LogLevel.Error, Message = "A background task failed unnoticed")]
    public static partial void TaskFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5107, Level = LogLevel.Warning, Message = "Windows didn't take the tray icon; it's asked again in a while")]
    public static partial void TrayIconRefused(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5108, Level = LogLevel.Information, Message = "Windows is shutting down")]
    public static partial void WindowsIsEnding(ILogger logger);

    [LoggerMessage(EventId = 5109, Level = LogLevel.Information, Message = "Stopped")]
    public static partial void Stopped(ILogger logger);

    [LoggerMessage(EventId = 5110, Level = LogLevel.Warning, Message = "Startup was still running after {TimeoutMs} ms, so the app ends without stopping it")]
    public static partial void StartupStillRunning(ILogger logger, double timeoutMs);

    [LoggerMessage(EventId = 5111, Level = LogLevel.Error, Message = "Stopping failed")]
    public static partial void StopFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5112, Level = LogLevel.Debug, Message = "The tray icon's text couldn't be changed")]
    public static partial void TrayTextNotChanged(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5113, Level = LogLevel.Information, Message = "Windows took the tray icon at try {Try}")]
    public static partial void TrayIconTaken(ILogger logger, int @try);

    [LoggerMessage(EventId = 5114, Level = LogLevel.Warning, Message = "Windows refused the tray icon {Tries} times; it's asked again when there is a new taskbar")]
    public static partial void TrayIconGivenUp(ILogger logger, int tries);

    [LoggerMessage(EventId = 5115, Level = LogLevel.Warning, Message = "Windows couldn't open what the player asked for (error {ErrorCode})")]
    public static partial void NotOpened(ILogger logger, int errorCode);

    [LoggerMessage(EventId = 5116, Level = LogLevel.Debug, Message = "Windows didn't take the tray icon's new image; it's asked again in a while")]
    public static partial void TrayImageNotChanged(ILogger logger);
}
