using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Application.Engine;

/// <summary>The engine log (1200s). Never message text: chat ids, counts, durations and reason codes only.</summary>
internal static partial class EngineLog
{
    [LoggerMessage(EventId = 1201, Level = LogLevel.Information, Message = "Typed quick chat {ChatId}: {Characters} characters, {Events} key events in {Batches} batches, {ElapsedMs} ms after the press")]
    public static partial void Typed(ILogger logger, Guid chatId, int characters, int events, int batches, double elapsedMs);

    [LoggerMessage(EventId = 1202, Level = LogLevel.Information, Message = "Skipped quick chat {ChatId}: {Reason}")]
    public static partial void Skipped(ILogger logger, Guid chatId, SkipReason reason);

    [LoggerMessage(EventId = 1203, Level = LogLevel.Warning, Message = "Quick chat {ChatId} has {Count} characters the {Layout} layout can't type")]
    public static partial void Untypeable(ILogger logger, Guid chatId, int count, string layout);

    [LoggerMessage(EventId = 1204, Level = LogLevel.Warning, Message = "Couldn't pause conflicting hotkeys within {TimeoutMs} ms for quick chat {ChatId}")]
    public static partial void CouldNotPauseKeys(ILogger logger, Guid chatId, double timeoutMs);

    [LoggerMessage(EventId = 1205, Level = LogLevel.Warning, Message = "Quick chat {ChatId} stopped ({Stop}) after {EventsSent} key events; Esc: {Escape}")]
    public static partial void Ended(ILogger logger, Guid chatId, TypingStop stop, int eventsSent, EscapeOutcome escape);

    [LoggerMessage(EventId = 1206, Level = LogLevel.Error, Message = "Typing quick chat {ChatId} failed")]
    public static partial void RunFailed(ILogger logger, Exception exception, Guid chatId);

    [LoggerMessage(EventId = 1207, Level = LogLevel.Warning, Message = "The typing thread didn't accept quick chat {ChatId}")]
    public static partial void SchedulerRefused(ILogger logger, Guid chatId);

    [LoggerMessage(EventId = 1208, Level = LogLevel.Debug, Message = "Typing path warmed up in {ElapsedMs} ms")]
    public static partial void WarmedUp(ILogger logger, double elapsedMs);

    [LoggerMessage(EventId = 1209, Level = LogLevel.Error, Message = "Warming up the typing path failed")]
    public static partial void WarmUpFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1210, Level = LogLevel.Debug, Message = "Ignored a press for {ChatId}: {Reason}")]
    public static partial void PressIgnored(ILogger logger, Guid chatId, string reason);

    [LoggerMessage(EventId = 1211, Level = LogLevel.Error, Message = "A typing status handler threw")]
    public static partial void StatusHandlerFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1212, Level = LogLevel.Warning, Message = "Typing didn't stop within {TimeoutMs} ms")]
    public static partial void NotStoppedInTime(ILogger logger, double timeoutMs);
}
