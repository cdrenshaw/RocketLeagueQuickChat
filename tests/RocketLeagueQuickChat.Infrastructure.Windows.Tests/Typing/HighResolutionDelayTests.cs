using System.Diagnostics;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Typing;

/// <summary>What a wait returns, with the timer and with the fallback. Measuring how exact it is needs a steady PC, so that test is for the desktop.</summary>
[Collection(DesktopTests.Collection)]
public sealed class HighResolutionDelayTests
{
    private readonly ListLogger<HighResolutionDelay> logger = new();

    public static TheoryData<bool> Modes => [true, false];

    [Theory]
    [MemberData(nameof(Modes))]
    public void A_wait_lasts_at_least_as_long_as_asked(bool useTimer)
    {
        using var delay = new HighResolutionDelay(logger, useTimer);
        foreach (var milliseconds in (double[])[0.1, 1, 10, 25])
        {
            var duration = TimeSpan.FromMilliseconds(milliseconds);
            var start = Stopwatch.GetTimestamp();

            Assert.True(delay.Wait(duration, CancellationToken.None));

            // The timer runs on Windows' clock and the stopwatch on the CPU's, so allow a hair between them.
            Assert.True(Stopwatch.GetElapsedTime(start) >= duration - TimeSpan.FromMilliseconds(0.1));
        }
    }

    // Windows' ordinary waits end on its 15.6 ms clock tick. Once one has ended there, the next 20 ms wait ends 11 ms late,
    // and so does each one after it. A busy PC can hold up many waits, so one good one is enough.
    [Theory]
    [MemberData(nameof(Modes))]
    public void A_wait_doesnt_last_until_the_next_clock_tick(bool useTimer)
    {
        using var delay = new HighResolutionDelay(logger, useTimer);
        var duration = TimeSpan.FromMilliseconds(20);
        Assert.True(delay.Wait(duration, CancellationToken.None));

        Assert.Contains(Enumerable.Range(0, 50), _ =>
        {
            var start = Stopwatch.GetTimestamp();
            Assert.True(delay.Wait(duration, CancellationToken.None));
            return Stopwatch.GetElapsedTime(start) - duration < TimeSpan.FromMilliseconds(4);
        });
    }

    // The fallback would spin through every one of these, and nothing else would show that the timer is never used.
    [Fact]
    public void A_wait_on_the_timer_leaves_the_processor_alone()
    {
        using var delay = new HighResolutionDelay(logger);
        var before = Interop.CurrentThreadProcessorTime();

        for (var i = 0; i < 20; i++)
        {
            Assert.True(delay.Wait(TimeSpan.FromMilliseconds(15), CancellationToken.None));
        }

        var used = Interop.CurrentThreadProcessorTime() - before;
        Assert.True(used < TimeSpan.FromMilliseconds(150), $"300 ms of waiting used {used.TotalMilliseconds:F0} ms of processor time.");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void No_wait_returns_at_once_unless_already_cancelled(bool useTimer)
    {
        using var delay = new HighResolutionDelay(logger, useTimer);
        using var cancelled = new CancellationTokenSource();
        Assert.True(delay.Wait(TimeSpan.Zero, cancelled.Token));

        cancelled.Cancel();

        Assert.False(delay.Wait(TimeSpan.Zero, cancelled.Token));
        Assert.False(delay.Wait(TimeSpan.FromMinutes(1), cancelled.Token));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Cancelling_ends_a_wait_early_and_the_next_one_is_whole(bool useTimer)
    {
        using var delay = new HighResolutionDelay(logger, useTimer);
        using var cancelled = new CancellationTokenSource();
        var canceller = new Thread(() =>
        {
            Thread.Sleep(50);
            cancelled.Cancel();
        });
        canceller.Start();
        var start = Stopwatch.GetTimestamp();

        Assert.False(delay.Wait(TimeSpan.FromMinutes(1), cancelled.Token));

        Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(30));
        canceller.Join();
        start = Stopwatch.GetTimestamp();
        Assert.True(delay.Wait(TimeSpan.FromMilliseconds(30), CancellationToken.None));
        Assert.True(Stopwatch.GetElapsedTime(start) >= TimeSpan.FromMilliseconds(29.9));
    }

    [Fact]
    public void A_negative_wait_is_a_bug()
    {
        using var delay = new HighResolutionDelay(logger);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => delay.Wait(TimeSpan.FromTicks(-1), CancellationToken.None));
    }

    [Fact]
    public void Only_the_fallback_is_logged()
    {
        using var timer = new HighResolutionDelay(logger);
        Assert.Empty(logger.Entries);

        using var fallback = new HighResolutionDelay(logger, useTimer: false);
        Assert.Equal([4102], logger.EventIds);
    }

    [DesktopFact]
    public void Waits_are_exact_to_well_under_a_millisecond()
    {
        using var delay = new HighResolutionDelay(logger);
        foreach (var milliseconds in (int[])[1, 10, 25])
        {
            var duration = TimeSpan.FromMilliseconds(milliseconds);
            var errors = new double[200];
            for (var i = 0; i < errors.Length; i++)
            {
                var start = Stopwatch.GetTimestamp();
                Assert.True(delay.Wait(duration, CancellationToken.None));
                errors[i] = Math.Abs((Stopwatch.GetElapsedTime(start) - duration).TotalMilliseconds);
            }

            Array.Sort(errors);
            TestContext.Current.TestOutputHelper?.WriteLine($"{milliseconds} ms: mean error {errors.Average():F3} ms, median {errors[100]:F3}, 99th percentile {errors[198]:F3}, worst {errors[^1]:F3}");
            Assert.True(errors.Average() < 1, $"The mean error of a {milliseconds} ms wait was {errors.Average():F3} ms.");
        }
    }
}
