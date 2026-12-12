using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>Event ids 5001 to 5099. Never a message, a label, or the text of a <c>UserFacingException</c>, which may hold one.</summary>
internal static partial class PresentationLog
{
    [LoggerMessage(EventId = 5001, Level = LogLevel.Warning, Message = "Pausing the keys while one is chosen, or bringing them back, failed")]
    public static partial void CaptureFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5002, Level = LogLevel.Warning, Message = "Checking which keys other apps hold failed")]
    public static partial void KeyCheckFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5003, Level = LogLevel.Error, Message = "Something the player asked for failed unexpectedly")]
    public static partial void RequestFailed(ILogger logger, Exception exception);
}
