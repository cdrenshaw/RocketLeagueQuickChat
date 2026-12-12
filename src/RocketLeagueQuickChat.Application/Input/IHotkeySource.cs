using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// The hotkeys, registered and unregistered on the input thread. Its events fire on the input thread; handlers must
/// return quickly and never block.
/// </summary>
public interface IHotkeySource
{
    /// <summary>
    /// The latest status. Readable from any thread; <see cref="HotkeyStatus.Initial"/> before the loop starts and after it
    /// stops.
    /// </summary>
    HotkeyStatus Status { get; }

    /// <summary>Copies the bindings and queues them for the input thread. Any thread; never blocks or throws.</summary>
    void SetBindings(IReadOnlyList<HotkeyBinding> bindings);

    /// <summary>Queues the arming inputs for the input thread. Any thread; never blocks or throws.</summary>
    void SetArmingInputs(ArmingInputs inputs);

    /// <summary>
    /// Pauses every hotkey while the player chooses a key. Completes when the input thread has applied it, or at once when
    /// the loop isn't running; the token cancels only the wait.
    /// </summary>
    Task SuspendForCaptureAsync(CancellationToken cancellationToken);

    /// <summary>Undoes <see cref="SuspendForCaptureAsync"/>, completing as it does.</summary>
    Task ResumeAfterCaptureAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Whether another app holds <paramref name="chord"/>: registers it and unregisters it at once on the input thread. A
    /// chord this app has registered counts as free, and so does any chord when the loop isn't running.
    /// </summary>
    Task<ProbeResult> ProbeAsync(KeyChord chord, CancellationToken cancellationToken);

    /// <summary>
    /// Unregisters every registered chord whose key is in <paramref name="virtualKeys"/>, whatever its modifiers, waiting
    /// up to <paramref name="timeout"/> for the input thread's answer. True when confirmed, or when nothing collided or
    /// the loop isn't running. The decision is always made on the input thread, after every earlier command. On false,
    /// whatever did get suspended stays suspended until <see cref="ResumeSuspended"/>. The typing thread only; never
    /// throws.
    /// </summary>
    bool SuspendColliding(IReadOnlySet<ushort> virtualKeys, TimeSpan timeout);

    /// <summary>
    /// Queues "clear the suspended set and reconcile", so only chords still wanted come back, each once its key is up.
    /// Commands apply in call order, so this undoes a timed-out <see cref="SuspendColliding"/> too. The typing thread;
    /// non-blocking; never throws.
    /// </summary>
    void ResumeSuspended();

    event EventHandler<HotkeyPress>? Pressed;

    event EventHandler<RegistrationFailure>? RegistrationFailed;

    /// <summary>
    /// Raised when the status changes by value, and when the loop ends without being asked to. Not raised for a requested
    /// stop.
    /// </summary>
    event EventHandler<HotkeyStatus>? StatusChanged;
}
