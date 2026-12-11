using System.Security;
using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Application.Autostart;

/// <summary>
/// Start with Windows. The player's choice in Task Manager is never touched: after turning it on, the state may read
/// <see cref="AutostartState.DisabledInTaskManager"/>, and the UI says so.
/// </summary>
public sealed class AutostartService(IAutostart autostart, ILogger<AutostartService> logger)
{
    public const string ChangeFailedMessage =
        "Windows didn't let RL Quick Chat change Start with Windows. Try again, or use Task Manager's Startup apps page.";

    /// <summary>The current state. If Windows won't let it be read, that's logged and the state reads Off.</summary>
    public AutostartState GetState()
    {
        try
        {
            return autostart.GetState();
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            AutostartLog.ReadFailed(logger, exception);
            return AutostartState.Off;
        }
    }

    /// <summary>
    /// Turns Start with Windows on or off and returns the state that results. If Windows refuses, a
    /// <see cref="UserFacingException"/> the player can act on; anything else is a bug and propagates.
    /// </summary>
    public AutostartState SetEnabled(bool enabled)
    {
        AutostartState state;
        try
        {
            if (enabled)
            {
                autostart.Enable();
            }
            else
            {
                autostart.Disable();
            }

            state = autostart.GetState();
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            AutostartLog.ChangeFailed(logger, exception, enabled);
            throw new UserFacingException(ChangeFailedMessage, exception);
        }

        AutostartLog.Changed(logger, enabled, state);
        return state;
    }

    /// <summary>At startup: points an existing entry at the installed app. Any failure is logged, never thrown.</summary>
    public void RefreshAtStartup()
    {
        try
        {
            autostart.RefreshIfPresent();
        }
        catch (Exception exception)
        {
            AutostartLog.RefreshFailed(logger, exception);
        }
    }

    /// <summary>The failures the port documents: Windows refused to read or write the entry.</summary>
    private static bool IsRefusal(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or SecurityException;
}
