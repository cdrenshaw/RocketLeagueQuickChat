using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;
using RocketLeagueQuickChat.Application.Typing;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>
/// Waits on a high-resolution waitable timer together with the token's own handle. Windows' ordinary waits end on its
/// 15.6 ms clock tick, and raising that rate for the whole PC (timeBeginPeriod) isn't needed.
/// <para>
/// It owns one timer, so one thread at a time may wait: the typing thread. Dispose it once that thread has stopped.
/// </para>
/// </summary>
public sealed class HighResolutionDelay : IPreciseDelay, IDisposable
{
    /// <summary>An ordinary wait can end this much late, so the fallback spins through the last part.</summary>
    private static readonly TimeSpan ClockTick = TimeSpan.FromMilliseconds(16);

    private readonly TimerHandle? timer;

    public HighResolutionDelay(ILogger<HighResolutionDelay> logger)
        : this(logger, useTimer: true)
    {
    }

    internal HighResolutionDelay(ILogger<HighResolutionDelay> logger, bool useTimer)
    {
        timer = useTimer ? CreateTimer() : null;
        if (timer is null)
        {
            var errorCode = useTimer ? Marshal.GetLastPInvokeError() : 0;
            TypingAdapterLog.NoHighResolutionTimer(logger, errorCode);
        }
    }

    public bool Wait(TimeSpan duration, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        if (duration == TimeSpan.Zero)
        {
            return true;
        }

        if (timer is null || !Arm(timer, duration))
        {
            return WaitWithoutTimer(duration, cancellationToken);
        }

        // The token comes first: when both are signalled, WaitAny reports the lower index.
        return WaitHandle.WaitAny([cancellationToken.WaitHandle, timer]) != 0;
    }

    public void Dispose() => timer?.Dispose();

    /// <summary>
    /// A negative due time is relative, in the same 100 ns units as <see cref="TimeSpan"/>. The timer resets itself when it
    /// ends a wait, and setting it again forgets a time that a cancelled wait left behind.
    /// </summary>
    private static unsafe bool Arm(TimerHandle timer, TimeSpan duration)
    {
        var dueTime = -duration.Ticks;
        return PInvoke.SetWaitableTimer(new HANDLE(timer.SafeWaitHandle.DangerousGetHandle()), &dueTime, 0, null, null, false);
    }

    private static bool WaitWithoutTimer(TimeSpan duration, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        if (duration > ClockTick && cancellationToken.WaitHandle.WaitOne(duration - ClockTick))
        {
            return false;
        }

        while (Stopwatch.GetElapsedTime(start) < duration)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            Thread.SpinWait(20);
        }

        return !cancellationToken.IsCancellationRequested;
    }

    private static unsafe TimerHandle? CreateTimer()
    {
        var handle = PInvoke.CreateWaitableTimerEx(
            null,
            null,
            PInvoke.CREATE_WAITABLE_TIMER_HIGH_RESOLUTION,
            (uint)(SYNCHRONIZATION_ACCESS_RIGHTS.SYNCHRONIZATION_SYNCHRONIZE | SYNCHRONIZATION_ACCESS_RIGHTS.TIMER_MODIFY_STATE));
        return handle.IsNull ? null : new TimerHandle(handle);
    }

    /// <summary>The timer as something <see cref="WaitHandle.WaitAny(WaitHandle[])"/> can wait on; it closes the handle.</summary>
    private sealed class TimerHandle : WaitHandle
    {
        public TimerHandle(nint handle) => SafeWaitHandle = new SafeWaitHandle(handle, ownsHandle: true);
    }
}
