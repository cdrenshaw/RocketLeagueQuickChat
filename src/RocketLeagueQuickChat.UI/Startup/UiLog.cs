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

    [LoggerMessage(EventId = 5107, Level = LogLevel.Warning, Message = "The tray icon couldn't be created yet; it appears once the taskbar does")]
    public static partial void NoTaskbarYet(ILogger logger, Exception exception);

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
}
