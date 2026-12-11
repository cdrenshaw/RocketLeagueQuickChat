using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Autostart;

/// <summary>The Start with Windows log (2300s).</summary>
internal static partial class AutostartLog
{
    [LoggerMessage(EventId = 2301, Level = LogLevel.Information, Message = "Start with Windows set to {Enabled}; now {State}")]
    public static partial void Changed(ILogger logger, bool enabled, AutostartState state);

    [LoggerMessage(EventId = 2302, Level = LogLevel.Warning, Message = "Couldn't set Start with Windows to {Enabled}")]
    public static partial void ChangeFailed(ILogger logger, Exception exception, bool enabled);

    [LoggerMessage(EventId = 2303, Level = LogLevel.Warning, Message = "Couldn't refresh the Start with Windows entry")]
    public static partial void RefreshFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 2304, Level = LogLevel.Warning, Message = "Couldn't read the Start with Windows entry")]
    public static partial void ReadFailed(ILogger logger, Exception exception);
}
