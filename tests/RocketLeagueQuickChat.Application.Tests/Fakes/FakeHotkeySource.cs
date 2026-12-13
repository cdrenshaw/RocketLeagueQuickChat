using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// Records what the app asks of the hotkeys and raises their events on demand. <see cref="SuspendColliding"/> answers
/// <see cref="SuspendResult"/>; probes answer from <see cref="ProbeResults"/>, <see cref="ProbeResult.Free"/> by
/// default. "SuspendColliding" and "ResumeSuspended" go to the call log. Given a clock, each
/// <see cref="ResumeSuspended"/> is stamped in <see cref="ResumeTimestamps"/>. <see cref="RegistrationFailedSubscribed"/>
/// and <see cref="BindingsSet"/> let a test act at those two moments. As with the real input thread, a cancelled token
/// cancels only the wait for a capture call, not the call itself. <see cref="CaptureCalls"/> has those calls in order, and
/// <see cref="CaptureFailure"/> makes them fail. <see cref="ProbeGate"/> holds every probe until it completes.
/// </summary>
internal sealed class FakeHotkeySource(CallLog? log = null, TimeProvider? time = null) : IHotkeySource
{
    private readonly Lock gate = new();
    private readonly List<IReadOnlyList<HotkeyBinding>> bindingPushes = [];
    private readonly List<IReadOnlySet<ushort>> suspendedSets = [];
    private readonly List<long> resumeTimestamps = [];
    private readonly List<string> captureCalls = [];
    private int probeCount;
    private ArmingInputs? armingInputs;
    private EventHandler<RegistrationFailure>? registrationFailed;
    private int resumeCount;
    private int suspendForCaptureCount;
    private int resumeAfterCaptureCount;

    public event EventHandler<HotkeyPress>? Pressed;

    public event EventHandler<RegistrationFailure>? RegistrationFailed
    {
        add
        {
            lock (gate)
            {
                registrationFailed += value;
            }

            RegistrationFailedSubscribed?.Invoke();
        }

        remove
        {
            lock (gate)
            {
                registrationFailed -= value;
            }
        }
    }

    public event EventHandler<HotkeyStatus>? StatusChanged;

    public HotkeyStatus Status { get; set; } = HotkeyStatus.Initial;

    /// <summary>The last bindings pushed, or none.</summary>
    public IReadOnlyList<HotkeyBinding> Bindings
    {
        get
        {
            lock (gate)
            {
                return bindingPushes.Count > 0 ? bindingPushes[^1] : [];
            }
        }
    }

    public IReadOnlyList<IReadOnlyList<HotkeyBinding>> BindingPushes
    {
        get
        {
            lock (gate)
            {
                return [.. bindingPushes];
            }
        }
    }

    public ArmingInputs? ArmingInputs
    {
        get
        {
            lock (gate)
            {
                return armingInputs;
            }
        }
    }

    /// <summary>What <see cref="SuspendColliding"/> answers.</summary>
    public bool SuspendResult { get; set; } = true;

    /// <summary>The key set of each <see cref="SuspendColliding"/> call, in order.</summary>
    public IReadOnlyList<IReadOnlySet<ushort>> SuspendedSets
    {
        get
        {
            lock (gate)
            {
                return [.. suspendedSets];
            }
        }
    }

    public int ResumeCount => Volatile.Read(ref resumeCount);

    /// <summary>The clock's timestamp at each <see cref="ResumeSuspended"/>, in order; empty without a clock.</summary>
    public IReadOnlyList<long> ResumeTimestamps
    {
        get
        {
            lock (gate)
            {
                return [.. resumeTimestamps];
            }
        }
    }

    /// <summary>
    /// Runs at the end of each <see cref="ResumeSuspended"/>, once the hotkeys are back: the first moment a real press
    /// could arrive.
    /// </summary>
    public Action? AfterResume { get; set; }

    public int SuspendForCaptureCount => Volatile.Read(ref suspendForCaptureCount);

    public int ResumeAfterCaptureCount => Volatile.Read(ref resumeAfterCaptureCount);

    /// <summary>"Suspend" and "Resume", in call order.</summary>
    public IReadOnlyList<string> CaptureCalls
    {
        get
        {
            lock (gate)
            {
                return [.. captureCalls];
            }
        }
    }

    /// <summary>When set, the capture calls fail with it, after they're recorded.</summary>
    public Exception? CaptureFailure { get; set; }

    public Dictionary<KeyChord, ProbeResult> ProbeResults { get; } = [];

    /// <summary>When set, a probe waits for it, then answers from <see cref="ProbeResults"/> as they are at that moment.</summary>
    public TaskCompletionSource? ProbeGate { get; set; }

    /// <summary>When set, probes fail with it.</summary>
    public Exception? ProbeFailure { get; set; }

    public int ProbeCount => Volatile.Read(ref probeCount);

    /// <summary>Runs on the subscribing thread, outside the lock, after each subscription to <see cref="RegistrationFailed"/>.</summary>
    public Action? RegistrationFailedSubscribed { get; set; }

    /// <summary>Runs on the calling thread, outside the lock, after each <see cref="SetBindings"/> is recorded.</summary>
    public Action<IReadOnlyList<HotkeyBinding>>? BindingsSet { get; set; }

    public void SetBindings(IReadOnlyList<HotkeyBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        log?.Add("SetBindings");
        lock (gate)
        {
            bindingPushes.Add([.. bindings]);
        }

        BindingsSet?.Invoke(bindings);
    }

    public void SetArmingInputs(ArmingInputs inputs)
    {
        log?.Add("SetArmingInputs");
        lock (gate)
        {
            armingInputs = inputs;
        }
    }

    public Task SuspendForCaptureAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref suspendForCaptureCount);
        return Captured("Suspend", cancellationToken);
    }

    public Task ResumeAfterCaptureAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref resumeAfterCaptureCount);
        return Captured("Resume", cancellationToken);
    }

    public async Task<ProbeResult> ProbeAsync(KeyChord chord, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref probeCount);
        if (ProbeGate is { } held)
        {
            await held.Task.WaitAsync(cancellationToken);
        }

        if (ProbeFailure is { } failure)
        {
            throw failure;
        }

        lock (gate)
        {
            return ProbeResults.GetValueOrDefault(chord, ProbeResult.Free);
        }
    }

    public bool SuspendColliding(IReadOnlySet<ushort> virtualKeys, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(virtualKeys);
        log?.Add("SuspendColliding");
        lock (gate)
        {
            suspendedSets.Add(virtualKeys.ToHashSet());
        }

        return SuspendResult;
    }

    public void ResumeSuspended()
    {
        log?.Add("ResumeSuspended");
        Interlocked.Increment(ref resumeCount);
        if (time is not null)
        {
            var timestamp = time.GetTimestamp();
            lock (gate)
            {
                resumeTimestamps.Add(timestamp);
            }
        }

        AfterResume?.Invoke();
    }

    /// <summary>Raises <see cref="Pressed"/> on the calling thread, as the input thread would.</summary>
    public void Press(HotkeyPress press) => Pressed?.Invoke(this, press);

    public void Fail(RegistrationFailure failure)
    {
        EventHandler<RegistrationFailure>? handlers;
        lock (gate)
        {
            handlers = registrationFailed;
        }

        handlers?.Invoke(this, failure);
    }

    public void RaiseStatus(HotkeyStatus status)
    {
        Status = status;
        StatusChanged?.Invoke(this, status);
    }

    private Task Captured(string call, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            captureCalls.Add(call);
        }

        return cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken)
            : CaptureFailure is { } failure ? Task.FromException(failure)
            : Task.CompletedTask;
    }
}
