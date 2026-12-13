using RocketLeagueQuickChat.Application.Autostart;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// The Run entry. <see cref="Enable"/> and <see cref="Disable"/> set <see cref="State"/>; with
/// <see cref="StaysDisabledInTaskManager"/>, turning it on reads as disabled in Task Manager. Every member throws
/// <see cref="Failure"/> when it's set.
/// </summary>
internal sealed class FakeAutostart : IAutostart
{
    private int refreshCount;

    public AutostartState State { get; set; } = AutostartState.Off;

    public bool StaysDisabledInTaskManager { get; set; }

    public Exception? Failure { get; set; }

    public int LastWriteThreadId { get; private set; }

    public int RefreshCount => Volatile.Read(ref refreshCount);

    public AutostartState GetState()
    {
        ThrowIfFailing();
        return State;
    }

    public void Enable()
    {
        LastWriteThreadId = Environment.CurrentManagedThreadId;
        ThrowIfFailing();
        State = StaysDisabledInTaskManager ? AutostartState.DisabledInTaskManager : AutostartState.On;
    }

    public void Disable()
    {
        LastWriteThreadId = Environment.CurrentManagedThreadId;
        ThrowIfFailing();
        State = AutostartState.Off;
    }

    public void RefreshIfPresent()
    {
        ThrowIfFailing();
        Interlocked.Increment(ref refreshCount);
    }

    private void ThrowIfFailing()
    {
        if (Failure is { } failure)
        {
            throw failure;
        }
    }
}
