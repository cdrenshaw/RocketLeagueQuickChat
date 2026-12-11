using RocketLeagueQuickChat.Application.Engine;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>Whether a quick chat is being typed, under the test's control: <see cref="Begin"/> and <see cref="End"/> raise <see cref="Changed"/>.</summary>
internal sealed class FakeTypingStatus : ITypingStatus
{
    private TypingRun? current;

    public event EventHandler<TypingRun?>? Changed;

    public TypingRun? Current => Volatile.Read(ref current);

    public bool IsTyping => Current is not null;

    public void Begin(TypingRun run)
    {
        Volatile.Write(ref current, run);
        Changed?.Invoke(this, run);
    }

    public void End()
    {
        Volatile.Write(ref current, null);
        Changed?.Invoke(this, null);
    }
}
