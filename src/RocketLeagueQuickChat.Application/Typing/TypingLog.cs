using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>The typing log (1100s). Never message text: counts, indexes, durations and reason codes only.</summary>
internal static partial class TypingLog
{
    [LoggerMessage(EventId = 1101, Level = LogLevel.Warning, Message = "Shift, Ctrl, Alt, Windows or the trigger key stayed down for {TimeoutMs} ms; nothing was typed")]
    public static partial void KeysStillHeld(ILogger logger, int timeoutMs);

    [LoggerMessage(EventId = 1102, Level = LogLevel.Warning, Message = "Typing stopped ({Stop}) at batch {BatchIndex}, after {EventsSent} key events")]
    public static partial void Aborted(ILogger logger, TypingStop stop, int batchIndex, int eventsSent);

    [LoggerMessage(EventId = 1103, Level = LogLevel.Warning, Message = "Windows took {Inserted} of {Requested} key events in batch {BatchIndex}")]
    public static partial void PartialInsert(ILogger logger, int inserted, int requested, int batchIndex);

    [LoggerMessage(EventId = 1104, Level = LogLevel.Error, Message = "Sending batch {BatchIndex} failed")]
    public static partial void InjectorFailed(ILogger logger, Exception exception, int batchIndex);

    [LoggerMessage(EventId = 1105, Level = LogLevel.Error, Message = "Couldn't release {Keys} held keys")]
    public static partial void ReleaseFailed(ILogger logger, Exception? exception, int keys);

    [LoggerMessage(EventId = 1106, Level = LogLevel.Information, Message = "Sent Esc to close the chat box after typing stopped")]
    public static partial void EscapeSent(ILogger logger);

    [LoggerMessage(EventId = 1107, Level = LogLevel.Warning, Message = "Left the chat box open: {Reason}")]
    public static partial void ChatLeftOpen(ILogger logger, string reason);

    [LoggerMessage(EventId = 1108, Level = LogLevel.Warning, Message = "Batch {BatchIndex} was {LateMs} ms late; typing stopped")]
    public static partial void Stalled(ILogger logger, double lateMs, int batchIndex);

    [LoggerMessage(EventId = 1109, Level = LogLevel.Warning, Message = "The press was {AgeMs} ms old when typing could start; nothing was typed")]
    public static partial void PressTooOld(ILogger logger, double ageMs);
}
