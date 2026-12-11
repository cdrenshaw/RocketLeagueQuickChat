namespace RocketLeagueQuickChat.Application.Engine;

/// <summary>Why a press typed nothing before any key was sent. Public so that test theories can name it.</summary>
public enum SkipReason
{
    /// <summary>The quick chat is off, was deleted, or its key changed since the press was registered.</summary>
    ChatUnavailable,

    /// <summary>A Party chat quick chat, with no Party chat key set.</summary>
    PartyKeyNotSet,

    /// <summary>Keys work only while the game is in front, and it isn't.</summary>
    GameNotInFront,

    /// <summary>RL Quick Chat's own window is in front.</summary>
    OwnWindowInFront,

    /// <summary>No window that can take typing is in front.</summary>
    NoWindowInFront,

    /// <summary>Another quick chat is still being typed.</summary>
    StillTyping,

    /// <summary>The typing thread didn't accept the run.</summary>
    NotReady,

    /// <summary>Hotkeys on keys the message presses couldn't be paused in time.</summary>
    CouldNotPauseKeys,
}
