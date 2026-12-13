using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>What the tray icon says without its tooltip. More than these can't be told apart at that size.</summary>
internal enum TrayLook
{
    /// <summary>All is well, whether the keys work right now or wait for the game.</summary>
    Usual,

    /// <summary>The player turned quick chats off.</summary>
    Gray,

    /// <summary>There is something to look at in the window.</summary>
    Dot,
}

internal static class TrayLooks
{
    public static TrayLook For(StatusLevel level) => level switch
    {
        StatusLevel.Paused => TrayLook.Gray,
        StatusLevel.Attention or StatusLevel.Caution or StatusLevel.Problem => TrayLook.Dot,
        _ => TrayLook.Usual,
    };
}
