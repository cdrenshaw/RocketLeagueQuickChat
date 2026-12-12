using System.Collections.Concurrent;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Typing;

public sealed class TypingWorkerThreadTests
{
    private readonly ListLogger<TypingWorkerThread> logger = new();

    [Fact]
    public void Work_is_refused_before_the_start_and_after_the_stop()
    {
        using var worker = new TypingWorkerThread(logger);
        var ran = 0;

        Assert.False(worker.TryStart(() => ran++));
        worker.Start();
        Assert.True(worker.TryStart(() => ran++));
        worker.Stop();
        worker.Stop();
        Assert.False(worker.TryStart(() => ran++));

        Assert.Equal(1, ran);
        _ = Assert.Throws<InvalidOperationException>(worker.Start);
    }

    [Fact]
    public void Everything_runs_in_order_on_one_background_thread_made_for_it()
    {
        using var worker = new TypingWorkerThread(logger);
        worker.Start();
        var order = new ConcurrentQueue<int>();
        var threads = new ConcurrentDictionary<Thread, bool>();

        for (var i = 0; i < 100; i++)
        {
            var number = i;
            Assert.True(worker.TryStart(() =>
            {
                order.Enqueue(number);
                _ = threads.TryAdd(Thread.CurrentThread, Thread.CurrentThread is { IsBackground: true, Priority: ThreadPriority.AboveNormal, Name: "RLQC.Typing" });
            }));
        }

        worker.Stop();

        Assert.Equal(Enumerable.Range(0, 100), order);
        Assert.True(Assert.Single(threads).Value);
    }

    [Fact]
    public void What_was_accepted_before_the_stop_still_runs()
    {
        using var worker = new TypingWorkerThread(logger);
        worker.Start();
        using var release = new ManualResetEventSlim();
        var ran = 0;
        _ = worker.TryStart(() => release.Wait(TestContext.Current.CancellationToken));
        _ = worker.TryStart(() => ran++);
        _ = worker.TryStart(() => ran++);

        var stopping = new Thread(worker.Stop);
        stopping.Start();
        Assert.True(SpinWait.SpinUntil(() => !worker.TryStart(() => { }), TimeSpan.FromSeconds(5)));
        release.Set();
        stopping.Join();

        Assert.Equal(2, ran);
    }

    [Fact]
    public void No_work_at_all_is_a_bug_and_doesnt_end_the_thread()
    {
        using var worker = new TypingWorkerThread(logger);
        worker.Start();
        var ran = false;

        _ = Assert.Throws<ArgumentNullException>(() => worker.TryStart(null!));
        Assert.True(worker.TryStart(() => ran = true));
        worker.Stop();

        Assert.True(ran);
    }

    [Fact]
    public void Work_that_throws_is_logged_and_the_next_still_runs()
    {
        using var worker = new TypingWorkerThread(logger);
        worker.Start();
        var ran = false;

        _ = worker.TryStart(() => throw new InvalidOperationException("A bug."));
        _ = worker.TryStart(() => ran = true);
        worker.Stop();

        Assert.True(ran);
        Assert.Equal([4103, 4106, 4104], logger.EventIds);
    }

    [Fact]
    public void Stopping_wakes_a_worker_with_nothing_to_do()
    {
        using var worker = new TypingWorkerThread(logger);
        worker.Start();
        Thread? typing = null;
        Assert.True(worker.TryStart(() => Volatile.Write(ref typing, Thread.CurrentThread)));
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref typing)?.ThreadState.HasFlag(ThreadState.WaitSleepJoin) == true, TimeSpan.FromSeconds(5)));

        worker.Stop();

        Assert.Equal([4103, 4104], logger.EventIds);
    }

    [Fact]
    public void Stopping_before_the_start_does_nothing_and_disposing_stops()
    {
        var worker = new TypingWorkerThread(logger);
        worker.Stop();
        worker.Dispose();
        Assert.Empty(logger.Entries);

        worker.Start();
        worker.Dispose();

        Assert.False(worker.TryStart(() => { }));
        Assert.Equal([4103, 4104], logger.EventIds);
    }

    [Fact]
    public void Work_may_stop_the_worker()
    {
        using var worker = new TypingWorkerThread(logger);
        worker.Start();
        using var done = new ManualResetEventSlim();

        _ = worker.TryStart(() =>
        {
            worker.Stop();
            done.Set();
        });

        Assert.True(done.Wait(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
    }
}
