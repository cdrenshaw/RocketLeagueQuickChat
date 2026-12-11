using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Settings;

/// <summary>The settings log (2100s). Setting names only, never values.</summary>
internal static partial class SettingsLog
{
    [LoggerMessage(EventId = 2101, Level = LogLevel.Information, Message = "Changed setting {Setting}")]
    public static partial void Changed(ILogger logger, string setting);
}
