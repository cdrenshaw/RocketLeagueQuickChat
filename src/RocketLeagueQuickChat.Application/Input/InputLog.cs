using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>The input log (1300s). Never message text: chat ids, chords, counts and error codes only.</summary>
internal static partial class InputLog
{
    [LoggerMessage(EventId = 1301, Level = LogLevel.Warning, Message = "Another app holds {Chord}; quick chat {ChatId} can't be triggered (error {ErrorCode})")]
    public static partial void KeyInUse(ILogger logger, KeyChord chord, Guid chatId, int errorCode);

    [LoggerMessage(EventId = 1302, Level = LogLevel.Debug, Message = "Pushed {Count} hotkey bindings")]
    public static partial void BindingsPushed(ILogger logger, int count);

    [LoggerMessage(EventId = 1303, Level = LogLevel.Debug, Message = "Pushed arming inputs: enabled {IsEnabled}, setup finished {DisclosureAccepted}, only in game {OnlyWhenGameFocused}")]
    public static partial void ArmingInputsPushed(ILogger logger, bool isEnabled, bool disclosureAccepted, bool onlyWhenGameFocused);

    [LoggerMessage(EventId = 1304, Level = LogLevel.Debug, Message = "Pushed game detection settings")]
    public static partial void GameDetectionPushed(ILogger logger);
}
