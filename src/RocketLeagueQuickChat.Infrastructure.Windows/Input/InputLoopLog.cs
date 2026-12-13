using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>
/// The input thread's log (4000s). Never a window title, a program name or message text: chords, counts, verdicts and
/// error codes only.
/// </summary>
internal static partial class InputLoopLog
{
    [LoggerMessage(EventId = 4001, Level = LogLevel.Information, Message = "Input thread started")]
    public static partial void Started(ILogger logger);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Information, Message = "Input thread stopped")]
    public static partial void Stopped(ILogger logger);

    [LoggerMessage(EventId = 4003, Level = LogLevel.Warning, Message = "The input thread didn't stop within {TimeoutMs} ms")]
    public static partial void StopTimedOut(ILogger logger, double timeoutMs);

    [LoggerMessage(EventId = 4004, Level = LogLevel.Error, Message = "The input thread's message queue failed (result {Result}, error {ErrorCode}); quick chat keys are off until the app restarts")]
    public static partial void QueueFailed(ILogger logger, int result, int errorCode);

    [LoggerMessage(EventId = 4005, Level = LogLevel.Error, Message = "Handling message {MessageId} on the input thread failed")]
    public static partial void MessageFailed(ILogger logger, Exception exception, uint messageId);

    [LoggerMessage(EventId = 4006, Level = LogLevel.Error, Message = "A command on the input thread failed")]
    public static partial void CommandFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4007, Level = LogLevel.Error, Message = "An input event handler failed")]
    public static partial void HandlerFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4008, Level = LogLevel.Warning, Message = "Windows won't report window changes, so the window in front is checked once a second instead")]
    public static partial void WindowEventsUnavailable(ILogger logger);

    [LoggerMessage(EventId = 4009, Level = LogLevel.Warning, Message = "Windows refused the once-a-second timer (error {ErrorCode}); only its window events are followed")]
    public static partial void TimerUnavailable(ILogger logger, int errorCode);

    [LoggerMessage(EventId = 4010, Level = LogLevel.Warning, Message = "Couldn't wake the input thread (error {ErrorCode}); it picks the work up within a second")]
    public static partial void WakeFailed(ILogger logger, int errorCode);

    [LoggerMessage(EventId = 4011, Level = LogLevel.Warning, Message = "Windows refused to unregister {Chord} (error {ErrorCode})")]
    public static partial void UnregisterFailed(ILogger logger, KeyChord chord, int errorCode);

    [LoggerMessage(EventId = 4012, Level = LogLevel.Information, Message = "Quick chat keys: {Verdict}, {Registered} registered, {Refused} refused")]
    public static partial void VerdictChanged(ILogger logger, ArmingVerdict verdict, int registered, int refused);

    [LoggerMessage(EventId = 4013, Level = LogLevel.Debug, Message = "Dropped a press of a key that was already unregistered")]
    public static partial void StalePress(ILogger logger);

    [LoggerMessage(EventId = 4014, Level = LogLevel.Debug, Message = "Windows refused to try {Chord} for another reason than that it's taken (error {ErrorCode})")]
    public static partial void ProbeRefused(ILogger logger, KeyChord chord, int errorCode);

    [LoggerMessage(EventId = 4015, Level = LogLevel.Debug, Message = "A quick chat key is down; looking often until it comes up")]
    public static partial void WaitingForRelease(ILogger logger);

    [LoggerMessage(EventId = 4016, Level = LogLevel.Debug, Message = "Ignored a repeat of a key that's held down")]
    public static partial void RepeatIgnored(ILogger logger);
}
