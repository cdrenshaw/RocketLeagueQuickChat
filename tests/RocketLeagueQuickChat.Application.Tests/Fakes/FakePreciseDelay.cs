using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// Waits by moving the shared fake clock on, so no test sleeps. Records every requested duration ("Wait(ms)" in the call
/// log). A token already cancelled returns false at once; otherwise <see cref="DuringWait"/> runs, a token cancelled by
/// it returns false without moving the clock, and the clock moves on by the duration plus the next of
/// <see cref="Overshoots"/>. In <see cref="BlockUntilCancelled"/> mode, for tests on a real second thread, a wait on a
/// token that can be cancelled sets <see cref="InWait"/> and blocks until the token is cancelled; waits on
/// <see cref="CancellationToken.None"/> move the clock as usual.
/// </summary>
internal sealed class FakePreciseDelay(FakeTimeProvider time, CallLog? log = null) : IPreciseDelay, IDisposable
{
    /// <summary>A safety bound for <see cref="BlockUntilCancelled"/>, so a broken test fails instead of hanging.</summary>
    private static readonly TimeSpan BlockLimit = TimeSpan.FromSeconds(30);

    private readonly Lock gate = new();
    private readonly List<TimeSpan> requested = [];

    /// <summary>Added to each wait in turn, once each: a late wake-up.</summary>
    public Queue<TimeSpan> Overshoots { get; } = new();

    /// <summary>Runs inside each wait that isn't already cancelled, with the duration asked for.</summary>
    public Action<TimeSpan>? DuringWait { get; set; }

    public bool BlockUntilCancelled { get; set; }

    /// <summary>Set when a <see cref="BlockUntilCancelled"/> wait starts.</summary>
    public ManualResetEventSlim InWait { get; } = new();

    public IReadOnlyList<TimeSpan> Requested
    {
        get
        {
            lock (gate)
            {
                return [.. requested];
            }
        }
    }

    public bool Wait(TimeSpan duration, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);

        log?.Add(string.Create(CultureInfo.InvariantCulture, $"Wait({duration.TotalMilliseconds})"));
        lock (gate)
        {
            requested.Add(duration);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        if (BlockUntilCancelled && cancellationToken.CanBeCanceled)
        {
            InWait.Set();
            _ = cancellationToken.WaitHandle.WaitOne(BlockLimit);
            return false;
        }

        DuringWait?.Invoke(duration);
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        TimeSpan overshoot;
        lock (gate)
        {
            overshoot = Overshoots.Count > 0 ? Overshoots.Dequeue() : TimeSpan.Zero;
        }

        time.Advance(duration + overshoot);
        return true;
    }

    public void Dispose() => InWait.Dispose();
}
