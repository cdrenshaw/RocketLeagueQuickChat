using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>
/// The typing thread: a queue and one thread that empties it. The host starts it before the engine and stops it after the
/// engine, whose last run it must finish.
/// </summary>
public sealed class TypingWorkerThread(ILogger<TypingWorkerThread> logger) : ITypingScheduler, IDisposable
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    // An object, not a Lock: the thread waits on it with Monitor.Wait.
    private readonly object gate = new();
    private readonly Queue<Action> queue = new();
    private bool isAccepting;
    private Thread? thread;

    /// <summary>Starts the thread and accepts work from now on. Once only.</summary>
    public void Start()
    {
        if (thread is not null)
        {
            throw new InvalidOperationException("The typing thread has already been started.");
        }

        // MTA, the default, so a wait on it never pumps messages.
        thread = new Thread(Run)
        {
            Name = "RLQC.Typing",
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
        };
        lock (gate)
        {
            isAccepting = true;
        }

        thread.Start();
    }

    public bool TryStart(Action work)
    {
        // A null in the queue would mean "finished" to the thread.
        ArgumentNullException.ThrowIfNull(work);
        lock (gate)
        {
            if (!isAccepting)
            {
                return false;
            }

            queue.Enqueue(work);
            Monitor.Pulse(gate);
            return true;
        }
    }

    /// <summary>
    /// Accepts no more work, runs what was accepted, and ends the thread, waiting up to five seconds for it. Idempotent;
    /// does nothing before <see cref="Start"/>.
    /// </summary>
    public void Stop()
    {
        if (thread is null)
        {
            return;
        }

        lock (gate)
        {
            isAccepting = false;
            Monitor.Pulse(gate);
        }

        if (thread != Thread.CurrentThread && !thread.Join(StopTimeout))
        {
            var timeoutMs = StopTimeout.TotalMilliseconds;
            TypingAdapterLog.StopTimedOut(logger, timeoutMs);
        }
    }

    /// <summary>The same as <see cref="Stop"/>.</summary>
    public void Dispose() => Stop();

    private void Run()
    {
        TypingAdapterLog.Started(logger);
        while (Next() is { } work)
        {
            try
            {
                work();
            }
            catch (Exception exception)
            {
                TypingAdapterLog.WorkFailed(logger, exception);
            }
        }

        TypingAdapterLog.Stopped(logger);
    }

    /// <summary>Waits for the next item. Null once nothing more is accepted and the queue is empty.</summary>
    private Action? Next()
    {
        lock (gate)
        {
            while (queue.Count == 0)
            {
                if (!isAccepting)
                {
                    return null;
                }

                _ = Monitor.Wait(gate);
            }

            return queue.Dequeue();
        }
    }
}
