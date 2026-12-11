using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Activity;

/// <summary>The activity log (1500s).</summary>
internal static partial class ActivityLog
{
    [LoggerMessage(EventId = 1501, Level = LogLevel.Error, Message = "An activity handler threw")]
    public static partial void HandlerFailed(ILogger logger, Exception exception);
}
