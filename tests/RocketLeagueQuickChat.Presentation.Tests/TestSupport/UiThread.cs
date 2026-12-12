using System.Collections.Concurrent;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

/// <summary>
/// Runs a test the way the app runs: on one thread, with everything after an await queued behind what is already waiting.
/// Without it those parts run on the thread pool, two at a time if two calls overlap. Every queued part gets a context
/// object of its own, as in WPF, so none of them jumps the queue.
/// </summary>
internal sealed class UiThread : SynchronizationContext
{
    private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> queue;

    private UiThread(BlockingCollection<(SendOrPostCallback Callback, object? State)> queue) => this.queue = queue;

    public static void Run(Func<Task> test)
    {
        var previous = Current;
        using var queue = new BlockingCollection<(SendOrPostCallback Callback, object? State)>();
        SetSynchronizationContext(new UiThread(queue));
        try
        {
            var task = test();
            _ = task.ContinueWith(_ => queue.CompleteAdding(), TaskScheduler.Default);
            foreach (var (callback, state) in queue.GetConsumingEnumerable())
            {
                SetSynchronizationContext(new UiThread(queue));
                callback(state);
            }

            task.GetAwaiter().GetResult();
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }

    public override void Post(SendOrPostCallback d, object? state) => queue.Add((d, state));

    public override void Send(SendOrPostCallback d, object? state) => throw new NotSupportedException("Nothing may wait for the UI thread.");
}
