using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// Windows' side of hotkeys: one holder per chord, as RegisterHotKey has it. <see cref="Log"/> is every call in order, such
/// as "+1 F13" and "-1". Thread-safe, so a test may look while the input thread works.
/// </summary>
internal sealed class FakeHotkeyRegistrar : IHotkeyRegistrar
{
    public const int AlreadyRegistered = 1409;
    public const int NotRegistered = 1419;

    private readonly Lock gate = new();
    private readonly Dictionary<int, KeyChord> held = [];
    private readonly HashSet<KeyChord> heldByOthers = [];
    private readonly List<string> log = [];
    private readonly List<int> threads = [];

    /// <summary>When set, Unregister fails with this error. The chord is still held, unless the error is 1419: "not registered".</summary>
    public int UnregisterError { get; set; }

    /// <summary>When set, runs inside every Register, on the input thread.</summary>
    public Action? OnRegister { get; set; }

    /// <summary>When set, runs inside every Unregister, on the input thread.</summary>
    public Action? OnUnregister { get; set; }

    public IReadOnlyList<string> Log => Read(() => (string[])[.. log]);

    public IReadOnlyDictionary<int, KeyChord> Held => Read(() => new Dictionary<int, KeyChord>(held));

    /// <summary>The managed ids of every thread that called.</summary>
    public IReadOnlySet<int> Threads => Read(() => threads.ToHashSet());

    /// <summary>When set, Register fails with this error.</summary>
    public int RegisterError { get; set; }

    public void HoldElsewhere(KeyChord chord) => Read(() => heldByOthers.Add(chord));

    public void ReleaseElsewhere(KeyChord chord) => Read(() => heldByOthers.Remove(chord));

    public int IdOf(KeyChord chord) => Held.Single(h => h.Value == chord).Key;

    public int Register(int id, KeyChord chord)
    {
        OnRegister?.Invoke();
        return Read(() =>
        {
            threads.Add(Environment.CurrentManagedThreadId);
            if (RegisterError != 0)
            {
                return RegisterError;
            }

            if (heldByOthers.Contains(chord) || held.ContainsValue(chord))
            {
                log.Add($"!{id} {chord}");
                return AlreadyRegistered;
            }

            held.Add(id, chord);
            log.Add($"+{id} {chord}");
            return 0;
        });
    }

    public int Unregister(int id)
    {
        OnUnregister?.Invoke();
        return Read(() =>
        {
            threads.Add(Environment.CurrentManagedThreadId);
            log.Add($"-{id}");
            if (UnregisterError is 0 or NotRegistered)
            {
                _ = held.Remove(id);
            }

            return UnregisterError;
        });
    }

    private T Read<T>(Func<T> read)
    {
        lock (gate)
        {
            return read();
        }
    }
}
