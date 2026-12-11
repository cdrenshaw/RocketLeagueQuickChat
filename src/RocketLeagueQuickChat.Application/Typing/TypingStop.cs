namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>How a typing run ended.</summary>
public enum TypingStop
{
    /// <summary>Enter went in: the message was typed.</summary>
    Completed,

    /// <summary>Shift, Ctrl, Alt, Windows, or a trigger key the message types, stayed down for the whole release timeout.</summary>
    KeysHeld,

    /// <summary>The target window was no longer in front.</summary>
    FocusLost,

    /// <summary>Shift, Ctrl, Alt or Windows went down mid-message.</summary>
    ModifierPressed,

    /// <summary>The press was too old to type, or a batch started too late (a stall or a sleep).</summary>
    Stalled,

    /// <summary>Windows took none of a batch's key events.</summary>
    InputBlocked,

    /// <summary>Windows took only some of a batch's key events.</summary>
    PartialInsert,

    /// <summary>The run's token was cancelled.</summary>
    Cancelled,

    /// <summary>RL Quick Chat is closing. The engine's name for <see cref="Cancelled"/> during shutdown; the executor never returns it.</summary>
    Closing,

    /// <summary>The injector threw, or something else went wrong.</summary>
    Failed,
}
