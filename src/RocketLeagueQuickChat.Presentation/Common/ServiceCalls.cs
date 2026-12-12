using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>Runs what the player asked for, and tells them when it didn't work. Nothing it runs can throw past it.</summary>
public sealed class ServiceCalls(NoticeViewModel notice, ILogger<ServiceCalls> logger)
{
    public const string UnexpectedMessage = "Something went wrong. The log has the details.";

    /// <summary>Whether it worked. If not, the notice says why.</summary>
    public async Task<bool> TryAsync(Func<Task> call)
    {
        ArgumentNullException.ThrowIfNull(call);

        try
        {
            await call();
            return true;
        }
        catch (Exception exception)
        {
            notice.ShowProblem(Describe(exception));
            return false;
        }
    }

    /// <summary>
    /// What to tell the player. A <see cref="UserFacingException"/> says it itself; anything else is logged, because it's a
    /// bug or a broken PC rather than something they did.
    /// </summary>
    public string Describe(Exception exception)
    {
        if (exception is UserFacingException)
        {
            return exception.Message;
        }

        PresentationLog.RequestFailed(logger, exception);
        return UnexpectedMessage;
    }
}
