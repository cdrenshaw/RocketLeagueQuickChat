using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>
/// Persistence log events, 3000 to 3299. Entries carry ids, counts, part names, SQLite codes and exceptions from SQLite or
/// the file system, never a quick chat's message.
/// </summary>
internal static partial class PersistenceLog
{
    [LoggerMessage(EventId = 3001, Level = LogLevel.Information, Message = "Database ready: {Applied} migrations applied, settings row seeded: {SettingsSeeded}")]
    public static partial void Ready(ILogger logger, int applied, bool settingsSeeded);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Warning, Message = "Cleared {Rows} migration lock rows left by an earlier run")]
    public static partial void StaleLockCleared(ILogger logger, int rows);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Error, Message = "The database couldn't be prepared")]
    public static partial void InitializeFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3004, Level = LogLevel.Error, Message = "The database has {Count} migrations this version doesn't know, the newest {Newest}")]
    public static partial void NewerDatabase(ILogger logger, int count, string newest);

    [LoggerMessage(EventId = 3005, Level = LogLevel.Warning, Message = "The database couldn't be used (SQLite error {ErrorCode})")]
    public static partial void StorageFailed(ILogger logger, int errorCode, Exception exception);

    [LoggerMessage(EventId = 3101, Level = LogLevel.Warning, Message = "Skipped stored quick chat {ChatId}: it can't be loaded under the current rules")]
    public static partial void ChatSkipped(ILogger logger, string chatId);

    [LoggerMessage(EventId = 3102, Level = LogLevel.Warning, Message = "Loaded stored quick chat {ChatId} without its trigger: the trigger breaks a current rule")]
    public static partial void TriggerDropped(ILogger logger, string chatId);

    [LoggerMessage(EventId = 3103, Level = LogLevel.Information, Message = "Cleared the trigger of {Rows} stored quick chats")]
    public static partial void TriggersCleared(ILogger logger, int rows);

    [LoggerMessage(EventId = 3201, Level = LogLevel.Warning, Message = "Stored setting {Part} broke a current rule and was reset to its default")]
    public static partial void SettingReset(ILogger logger, string part);

    [LoggerMessage(EventId = 3202, Level = LogLevel.Warning, Message = "The settings row was missing and was written again from the defaults")]
    public static partial void SettingsRowMissing(ILogger logger);
}
