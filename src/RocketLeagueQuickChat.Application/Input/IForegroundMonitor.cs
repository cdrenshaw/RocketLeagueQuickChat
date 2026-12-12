using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// Which window is in front, and whether it's the game. It reads only what any program can: the window, its thread and
/// process ids, its program's file name, its title and its class name. It never opens a handle to another process. No
/// member throws.
/// </summary>
public interface IForegroundMonitor
{
    /// <summary>The window in front, as last reported. Any thread; <see cref="ForegroundWindow.None"/> until known.</summary>
    ForegroundWindow Current { get; }

    /// <summary>
    /// The last window in front that was neither RL Quick Chat's nor <see cref="ForegroundWindow.None"/>: the Settings
    /// readout and "Use this window". Any thread.
    /// </summary>
    ForegroundWindow LastOtherWindow { get; }

    /// <summary>
    /// A live check, not the cached <see cref="Current"/>: <paramref name="target"/> is the window in front right now and
    /// can receive typing. False for a target with no handle, or RL Quick Chat's own. Any thread.
    /// </summary>
    bool IsInFront(ForegroundWindow target);

    /// <summary>
    /// Raised on the input thread after <see cref="Current"/> or <see cref="LastOtherWindow"/> changes; the argument is
    /// <see cref="Current"/>. When another window had the front for a moment and the same one has it back, it's raised with
    /// <see cref="ForegroundWindow.None"/> first, so a run that was typing doesn't go on.
    /// </summary>
    event EventHandler<ForegroundWindow>? Changed;

    /// <summary>Queues new game detection settings; the current and last other windows are classified again.</summary>
    void SetGameDetection(GameDetection detection);
}
