namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>What became of the chat box once a run ended.</summary>
public enum EscapeOutcome
{
    /// <summary>Chat never opened, or Enter went in and closed it.</summary>
    NotNeeded,

    /// <summary>The run stopped with chat open, and Esc closed it.</summary>
    Sent,

    /// <summary>The run stopped with chat open, and Esc couldn't be sent safely, so chat was left open.</summary>
    LeftOpen,

    /// <summary>An injector failure left the chat's state unknown, so no Esc was sent: it could open the game's menu.</summary>
    MayBeOpen,
}
