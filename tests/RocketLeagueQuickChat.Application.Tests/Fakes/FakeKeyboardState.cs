using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// Keys held down by the test: until released, or until a time on the shared fake clock. Counts every poll. Keys the
/// executor injects don't show here, as they wouldn't for the player's own keys either.
/// </summary>
internal sealed class FakeKeyboardState(TimeProvider time) : IKeyboardState
{
    private readonly Lock gate = new();
    private readonly Dictionary<ushort, DateTimeOffset> heldUntil = [];
    private int polls;

    public int Polls => Volatile.Read(ref polls);

    /// <summary>Holds <paramref name="virtualKey"/> down until <see cref="Release"/>.</summary>
    public void Press(ushort virtualKey)
    {
        lock (gate)
        {
            heldUntil[virtualKey] = DateTimeOffset.MaxValue;
        }
    }

    public void Release(ushort virtualKey)
    {
        lock (gate)
        {
            heldUntil.Remove(virtualKey);
        }
    }

    /// <summary>Holds <paramref name="virtualKey"/> down for <paramref name="fromNow"/> on the fake clock.</summary>
    public void HoldUntil(ushort virtualKey, TimeSpan fromNow)
    {
        lock (gate)
        {
            heldUntil[virtualKey] = time.GetUtcNow() + fromNow;
        }
    }

    public bool IsDown(ushort virtualKey)
    {
        Interlocked.Increment(ref polls);
        lock (gate)
        {
            return heldUntil.TryGetValue(virtualKey, out var until) && time.GetUtcNow() < until;
        }
    }
}
