using System.Collections.Concurrent;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

/// <summary>
/// Runs a test the way the app runs: on one thread, with everything after an await queued behind what is already waiting.
/// Without it those parts run on the thread pool, two at a time if two calls overlap. Every queued part gets a context
/// object of its own, as in WPF, so none of them jumps the queue. A test that waits for something that never comes fails
/// instead of holding up the whole run.
/// </summary>
internal sealed class UiThread : SynchronizationContext
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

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
            while (queue.TryTake(out var next, Patience))
            {
                SetSynchronizationContext(new UiThread(queue));
                next.Callback(next.State);
            }

            if (!queue.IsCompleted)
            {
                throw new TimeoutException("The test still waits for something, and nothing is left to do.");
            }

            task.GetAwaiter().GetResult();
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }

    /// <summary>
    /// A test that fails may leave something under way. What that posts after the end has nowhere to run, and an exception here
    /// would end the whole run instead of that one test.
    /// </summary>
    public override void Post(SendOrPostCallback d, object? state)
    {
        try
        {
            queue.Add((d, state));
        }
        catch (InvalidOperationException)
        {
            // The test is over.
        }
    }

    public override void Send(SendOrPostCallback d, object? state) => throw new NotSupportedException("Nothing may wait for the UI thread.");
}
