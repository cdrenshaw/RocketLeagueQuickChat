using System.Collections.Concurrent;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

/// <summary>Keeps posted work until the test runs it, as a busy UI thread would.</summary>
internal sealed class QueuedDispatcher : IUiDispatcher
{
    private readonly ConcurrentQueue<Action> queue = new();

    public int Pending => queue.Count;

    public void Post(Action action) => queue.Enqueue(action);

    /// <summary>Runs everything posted, and what that posts in turn.</summary>
    public void Run()
    {
        while (queue.TryDequeue(out var action))
        {
            action();
        }
    }
}
