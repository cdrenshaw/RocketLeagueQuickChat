using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>The typing adapters' log (4100s). Never what's typed: counts and error codes only.</summary>
internal static partial class TypingAdapterLog
{
    [LoggerMessage(EventId = 4101, Level = LogLevel.Warning, Message = "Windows took {Inserted} of {Count} key events (error {ErrorCode})")]
    public static partial void PartialInsert(ILogger logger, int inserted, int count, int errorCode);

    [LoggerMessage(EventId = 4102, Level = LogLevel.Information, Message = "No high-resolution timer (error {ErrorCode}), so short waits spin instead")]
    public static partial void NoHighResolutionTimer(ILogger logger, int errorCode);

    [LoggerMessage(EventId = 4103, Level = LogLevel.Information, Message = "Typing thread started")]
    public static partial void Started(ILogger logger);

    [LoggerMessage(EventId = 4104, Level = LogLevel.Information, Message = "Typing thread stopped")]
    public static partial void Stopped(ILogger logger);

    [LoggerMessage(EventId = 4105, Level = LogLevel.Warning, Message = "The typing thread didn't stop within {TimeoutMs} ms")]
    public static partial void StopTimedOut(ILogger logger, double timeoutMs);

    [LoggerMessage(EventId = 4106, Level = LogLevel.Error, Message = "Work on the typing thread failed")]
    public static partial void WorkFailed(ILogger logger, Exception exception);
}
