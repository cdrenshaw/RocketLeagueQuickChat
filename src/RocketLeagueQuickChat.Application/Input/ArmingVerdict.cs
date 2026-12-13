namespace RocketLeagueQuickChat.Application.Input;

/// <summary>Whether quick chat keys are listening right now, and if not, why not.</summary>
public enum ArmingVerdict
{
    /// <summary>The input thread isn't running: not started yet, stopped, or ended by itself. No key can work.</summary>
    NotRunning,

    /// <summary>Listening while the game is in front.</summary>
    Armed,

    /// <summary>Listening in every app: the player turned off "only when the game is in front".</summary>
    ListeningEverywhere,

    /// <summary>The first-run notice hasn't been accepted.</summary>
    SetupNotFinished,

    /// <summary>No quick chat that's turned on has a key.</summary>
    NoKeys,

    /// <summary>The player turned quick chats off.</summary>
    SwitchedOff,

    /// <summary>The player is choosing a key, so the keys are paused.</summary>
    CapturingKey,

    /// <summary>The game isn't the window in front.</summary>
    GameNotInFront,
}
