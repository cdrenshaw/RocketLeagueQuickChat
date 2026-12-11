using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>The import and export log (2200s). Never message text or file paths: counts only.</summary>
internal static partial class ExchangeLog
{
    [LoggerMessage(EventId = 2201, Level = LogLevel.Information, Message = "Exported {Count} quick chats")]
    public static partial void Exported(ILogger logger, int count);

    [LoggerMessage(EventId = 2202, Level = LogLevel.Information, Message = "Imported in {Mode} mode: {Imported} in, {WithoutKey} without a key, {Duplicates} duplicates, {Rejected} rejected")]
    public static partial void Imported(ILogger logger, ImportMode mode, int imported, int withoutKey, int duplicates, int rejected);

    [LoggerMessage(EventId = 2203, Level = LogLevel.Information, Message = "Read an export with {Items} quick chats (schema {SchemaVersion})")]
    public static partial void ImportRead(ILogger logger, int items, int schemaVersion);
}
