using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// The typing thread, under the test's control: run work inline, queue it for <see cref="RunNext"/> and
/// <see cref="RunAll"/> (which may be called from another thread), or refuse it. <see cref="BeforeAccept"/> runs inside
/// <see cref="TryStart"/> before the work is run or queued.
/// </summary>
internal sealed class FakeTypingScheduler : ITypingScheduler
{
    private readonly Lock gate = new();
    private readonly Queue<Action> pending = new();
    private int startCount;

    public enum RunMode
    {
        /// <summary>Runs the work inline, inside <see cref="TryStart"/>.</summary>
        Immediate,

        /// <summary>Keeps the work until <see cref="RunNext"/> or <see cref="RunAll"/>.</summary>
        Queue,

        /// <summary>Refuses the work, as a typing thread that isn't running does.</summary>
        Refuse,
    }

    public RunMode Mode { get; set; } = RunMode.Immediate;

    public Action? BeforeAccept { get; set; }

    /// <summary>How many times <see cref="TryStart"/> was called, accepted or not.</summary>
    public int StartCount => Volatile.Read(ref startCount);

    public int Pending
    {
        get
        {
            lock (gate)
            {
                return pending.Count;
            }
        }
    }

    public bool TryStart(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Interlocked.Increment(ref startCount);
        BeforeAccept?.Invoke();
        switch (Mode)
        {
            case RunMode.Refuse:
                return false;
            case RunMode.Queue:
                lock (gate)
                {
                    pending.Enqueue(work);
                }

                return true;
            case RunMode.Immediate:
            default:
                work();
                return true;
        }
    }

    /// <summary>Runs the oldest queued work on the calling thread. False when nothing is queued.</summary>
    public bool RunNext()
    {
        Action? work;
        lock (gate)
        {
            if (!pending.TryDequeue(out work))
            {
                return false;
            }
        }

        work();
        return true;
    }

    public void RunAll()
    {
        while (RunNext())
        {
        }
    }

    public void ResetCount() => Volatile.Write(ref startCount, 0);
}
