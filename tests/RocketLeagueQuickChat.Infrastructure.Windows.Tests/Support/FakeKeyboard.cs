using System.Collections.Concurrent;
using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>The keys a test holds down. Safe from any thread.</summary>
internal sealed class FakeKeyboard : IKeyboardState
{
    private readonly ConcurrentDictionary<ushort, bool> down = new();
    private int polls;
    private volatile bool lastAnswer;

    /// <summary>How many times a key was looked at.</summary>
    public int Polls => Volatile.Read(ref polls);

    /// <summary>Whether the last key that was looked at was down.</summary>
    public bool LastAnswer => lastAnswer;

    public void Press(ushort virtualKey) => down[virtualKey] = true;

    public void Release(ushort virtualKey) => down[virtualKey] = false;

    public bool IsDown(ushort virtualKey)
    {
        _ = Interlocked.Increment(ref polls);
        return lastAnswer = down.GetValueOrDefault(virtualKey);
    }
}
