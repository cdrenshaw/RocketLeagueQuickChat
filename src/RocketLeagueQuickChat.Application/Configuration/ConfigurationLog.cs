using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Configuration;

/// <summary>The configuration log (1400s). Never message text: counts only.</summary>
internal static partial class ConfigurationLog
{
    [LoggerMessage(EventId = 1401, Level = LogLevel.Information, Message = "Loaded {Chats} quick chats")]
    public static partial void Loaded(ILogger logger, int chats);

    [LoggerMessage(EventId = 1402, Level = LogLevel.Warning, Message = "Stored quick chats broke a rule: {KeysDropped} lost their key, {ChatsLeftOut} were left out")]
    public static partial void Repaired(ILogger logger, int keysDropped, int chatsLeftOut);

    [LoggerMessage(EventId = 1403, Level = LogLevel.Warning, Message = "{Unreadable} stored quick chats couldn't be loaded and {TriggersDropped} lost their key under the current rules")]
    public static partial void Unreadable(ILogger logger, int unreadable, int triggersDropped);
}
