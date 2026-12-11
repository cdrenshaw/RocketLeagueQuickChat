using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>The quick chat log (2000s). Never message text: chat ids, chords and counts only.</summary>
internal static partial class QuickChatLog
{
    [LoggerMessage(EventId = 2001, Level = LogLevel.Information, Message = "Saved quick chat {ChatId} (new: {IsNew})")]
    public static partial void Saved(ILogger logger, Guid chatId, bool isNew);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information, Message = "Deleted quick chat {ChatId}")]
    public static partial void Deleted(ILogger logger, Guid chatId);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Information, Message = "Restored quick chat {ChatId} (key dropped: {KeyDropped})")]
    public static partial void Restored(ILogger logger, Guid chatId, bool keyDropped);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Information, Message = "Set quick chat {ChatId} enabled to {IsEnabled}")]
    public static partial void EnabledChanged(ILogger logger, Guid chatId, bool isEnabled);

    [LoggerMessage(EventId = 2005, Level = LogLevel.Information, Message = "Duplicated quick chat {SourceId} as {ChatId}")]
    public static partial void Duplicated(ILogger logger, Guid sourceId, Guid chatId);

    [LoggerMessage(EventId = 2006, Level = LogLevel.Information, Message = "Added {Count} example quick chats")]
    public static partial void ExamplesAdded(ILogger logger, int count);

    [LoggerMessage(EventId = 2007, Level = LogLevel.Information, Message = "Another app holds {Chord}, which quick chat {ChatId} was saved with")]
    public static partial void KeyInUseAtSave(ILogger logger, KeyChord chord, Guid chatId);

    [LoggerMessage(EventId = 2008, Level = LogLevel.Information, Message = "Probed {Probed} keys; another app holds {InUse}")]
    public static partial void KeysProbed(ILogger logger, int probed, int inUse);
}
