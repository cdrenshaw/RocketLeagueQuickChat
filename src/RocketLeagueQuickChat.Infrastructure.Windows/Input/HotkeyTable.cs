using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>
/// Which hotkeys are registered, and everything that decides it. The input thread only; it raises nothing itself, so
/// <see cref="InputMessageLoop"/> publishes its results once the table is consistent again.
/// </summary>
internal sealed class HotkeyTable(IHotkeyRegistrar registrar, IKeyboardState keyboard, ILogger logger)
{
    /// <summary>The highest id meant for applications. 0xC000 and up are for shared DLLs, though Windows doesn't check.</summary>
    internal const int MaxId = 0xBFFF;

    private const int AlreadyRegistered = 1409;
    private const int NotRegistered = 1419;

    private readonly Dictionary<int, HotkeyBinding> registered = [];
    private readonly List<HotkeyBinding> failed = [];
    private readonly HashSet<ushort> suspended = [];

    /// <summary>The keys whose press counted and that haven't been seen up since.</summary>
    private readonly HashSet<ushort> held = [];

    private IReadOnlyList<HotkeyBinding> bindings = [];
    private IReadOnlyList<HotkeyBinding> desired = [];
    private ArmingInputs inputs;
    private bool capturing;
    private bool closed;
    private bool registrationWaits;
    private int lastId;

    /// <summary>The status after the last <see cref="Reconcile"/>. The same instance while nothing changed by value.</summary>
    public HotkeyStatus Status { get; private set; } = HotkeyStatus.Initial;

    /// <summary>
    /// Whether none of the suspended keys is registered. After a <see cref="Reconcile"/> it's false only when Windows
    /// wouldn't let one go.
    /// </summary>
    public bool SuspendedAreFree => !registered.Values.Any(b => suspended.Contains(b.Chord.Key));

    /// <summary>
    /// Whether a key has to come up before it's registered or its next press counts, so <see cref="Reconcile"/> has to run
    /// again soon.
    /// </summary>
    public bool IsWaitingForRelease => registrationWaits || held.Count > 0;

    public void SetBindings(IReadOnlyList<HotkeyBinding> value) => bindings = value;

    public void SetArmingInputs(ArmingInputs value) => inputs = value;

    public void SetCapturing(bool value) => capturing = value;

    public void Suspend(IEnumerable<ushort> virtualKeys) => suspended.UnionWith(virtualKeys);

    public void ClearSuspended() => suspended.Clear();

    /// <summary>
    /// Makes the registered hotkeys match the wanted ones and updates <see cref="Status"/>. Returns the bindings Windows
    /// refused this time. Unregisters first, so a chord moving between quick chats is free when it's registered again.
    /// </summary>
    /// <param name="gameInFront">Whether the game is the window in front.</param>
    /// <param name="ownWindowInFront">
    /// Whether this app's own window is. No hotkey is wanted then, even when listening everywhere: nothing is ever typed into
    /// it, and a trigger that's a typing key has to reach the message box. The verdict doesn't change.
    /// </param>
    public IReadOnlyList<RegistrationFailure> Reconcile(bool gameInFront, bool ownWindowInFront = false)
    {
        if (closed)
        {
            return [];
        }

        var verdict = ArmingRule.Evaluate(inputs, bindings.Count > 0, capturing, gameInFront);
        desired = HotkeyPlan.Desired(bindings, ArmingRule.IsArmed(verdict) && !ownWindowInFront, suspended);
        var changes = HotkeyPlan.Diff(desired, registered.Values, failed);

        foreach (var binding in changes.Unregister)
        {
            Unregister(registered.First(r => r.Value == binding).Key);
        }

        _ = failed.RemoveAll(changes.ForgetFailed.Contains);

        _ = held.RemoveWhere(key => !keyboard.IsDown(key));

        List<RegistrationFailure> failures = [];
        registrationWaits = false;
        foreach (var binding in changes.Register)
        {
            // Windows takes the next repeat of a key that's already down for a press of its new hotkey, MOD_NOREPEAT or not.
            if (keyboard.IsDown(binding.Chord.Key))
            {
                registrationWaits = true;
                continue;
            }

            var id = NextId();
            var error = registrar.Register(id, binding.Chord);
            if (error == 0)
            {
                registered.Add(id, binding);
            }
            else
            {
                failed.Add(binding);
                failures.Add(new RegistrationFailure(binding, error));
            }
        }

        if (verdict != Status.Verdict || registered.Count != Status.Registered || !failed.SequenceEqual(Status.Failed))
        {
            Status = new HotkeyStatus(verdict, registered.Count, [.. failed]);
        }

        return failures;
    }

    /// <summary>
    /// The binding a WM_HOTKEY id stands for, if it's still registered and wanted. An id isn't reused for a long time (see
    /// <see cref="NextId"/>), so a press that was already queued when its chord was unregistered finds nothing here and is
    /// dropped.
    /// </summary>
    public bool TryGetBinding(int id, out HotkeyBinding binding) =>
        registered.TryGetValue(id, out binding) && desired.Contains(binding);

    /// <summary>
    /// Whether a WM_HOTKEY of this key is a press of its own, and not a repeat of a held key. MOD_NOREPEAT should keep those
    /// back, but some seem to get through once other keys have gone in, as they do when a message is typed (ADR 0005). The key
    /// stays registered all the same, or its repeats would go to the game.
    /// </summary>
    public bool IsNewPress(ushort virtualKey)
    {
        if (keyboard.IsDown(virtualKey))
        {
            return held.Add(virtualKey);
        }

        // Up again already, so the next one can't be a repeat.
        _ = held.Remove(virtualKey);
        return true;
    }

    /// <summary>
    /// Registers the chord and unregisters it at once, unless this app holds it already. A press between the two carries
    /// an id no binding has. A suspended key counts as ours: it's about to be typed, and must not be a hotkey even for that
    /// moment.
    /// </summary>
    public ProbeResult Probe(KeyChord chord)
    {
        if (closed || suspended.Contains(chord.Key) || registered.Values.Any(b => b.Chord == chord))
        {
            return ProbeResult.Free;
        }

        var id = NextId();
        var error = registrar.Register(id, chord);
        if (error != 0)
        {
            if (error != AlreadyRegistered)
            {
                InputLoopLog.ProbeRefused(logger, chord, error);
            }

            return ProbeResult.InUse;
        }

        _ = registrar.Unregister(id);
        return ProbeResult.Free;
    }

    /// <summary>Unregisters everything, for good: later calls register nothing.</summary>
    public void Close()
    {
        foreach (var id in registered.Keys.ToArray())
        {
            Unregister(id);
        }

        registered.Clear();
        closed = true;
        Status = HotkeyStatus.Initial;
    }

    /// <summary>
    /// An id Windows doesn't know is as good as unregistered. After any other error the chord is still a hotkey, so it stays
    /// in the table: its presses are dropped, and the next <see cref="Reconcile"/> tries again.
    /// </summary>
    private void Unregister(int id)
    {
        var error = registrar.Unregister(id);
        if (error != 0)
        {
            var chord = registered[id].Chord;
            InputLoopLog.UnregisterFailed(logger, chord, error);
        }

        if (error is 0 or NotRegistered)
        {
            _ = registered.Remove(id);
        }
    }

    /// <summary>
    /// 1 to <see cref="MaxId"/>, then around again, skipping any still registered. A press would have to wait in the queue
    /// through 49,151 registrations to meet its id again.
    /// </summary>
    private int NextId()
    {
        do
        {
            lastId = lastId == MaxId ? 1 : lastId + 1;
        }
        while (registered.ContainsKey(lastId));

        return lastId;
    }
}
