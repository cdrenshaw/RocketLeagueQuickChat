namespace RocketLeagueQuickChat.Application.Tests.TestSupport;

/// <summary>
/// Starts an async call on a thread of its own, which isn't a thread pool thread, the way the UI thread would, and returns
/// its task once the call has handed it back. Whatever the call does before it first yields runs on that thread, so a
/// port it reaches without moving to the thread pool first records a call off the thread pool.
/// </summary>
internal static class CallerThread
{
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

    public static Task Start(Func<Task> call)
    {
        ArgumentNullException.ThrowIfNull(call);

        Task? started = null;
        var thread = new Thread(() =>
        {
            try
            {
                started = call();
            }
            catch (Exception exception)
            {
                started = Task.FromException(exception);
            }
        })
        {
            IsBackground = true,
        };

        thread.Start();
        Assert.True(thread.Join(Bound), "The call didn't hand back its task in time.");
        return started ?? throw new InvalidOperationException("The call handed back no task.");
    }
}
