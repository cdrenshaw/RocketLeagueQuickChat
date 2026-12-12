using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Startup;

/// <summary>The startup adapters' log (4200s).</summary>
internal static partial class StartupLog
{
    [LoggerMessage(EventId = 4201, Level = LogLevel.Information, Message = "RL Quick Chat was started again; showing its window")]
    public static partial void Activated(ILogger logger);

    [LoggerMessage(EventId = 4202, Level = LogLevel.Warning, Message = "Can't listen for another start of the app, so starting it again won't show its window")]
    public static partial void CantListen(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4203, Level = LogLevel.Debug, Message = "Another start of the app connected but sent nothing")]
    public static partial void ClientFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4204, Level = LogLevel.Error, Message = "Showing the window for another start of the app failed")]
    public static partial void ActivatedHandlerFailed(ILogger logger, Exception exception);
}
