using RocketLeagueQuickChat.Application.Updates;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// The update service. Each check takes the next queued result (<see cref="Returns"/> a version or null,
/// <see cref="Throws"/> an exception), up to date once the queue is empty. <see cref="Hold"/>, when set, keeps every
/// check in flight until it completes. <see cref="ChecksOffThreadPool"/> counts the checks started on a thread that isn't
/// a thread pool thread.
/// </summary>
internal sealed class FakeUpdateService : IUpdateService
{
    private readonly Lock sync = new();
    private readonly Queue<(string? Version, Exception? Failure)> results = new();
    private int checkCount;
    private int checksOffThreadPool;

    /// <summary>Set by the test before the code under test first reads it.</summary>
    public bool IsSupported { get; set; } = true;

    public string? ReadyVersion { get; set; }

    public TaskCompletionSource? Hold { get; set; }

    /// <summary>Thrown when the updater is to be started.</summary>
    public Exception? InstallFailure { get; set; }

    /// <summary>What was asked for each time the updater was started.</summary>
    public List<UpdateRestart> Installs { get; } = [];

    public int CheckCount => Volatile.Read(ref checkCount);

    /// <summary>Checks started on a thread that isn't a thread pool thread: in the app, the UI thread.</summary>
    public int ChecksOffThreadPool => Volatile.Read(ref checksOffThreadPool);

    /// <summary>Queues a check that finds <paramref name="version"/>, or nothing newer when null.</summary>
    public void Returns(string? version)
    {
        lock (sync)
        {
            results.Enqueue((version, null));
        }
    }

    public void Throws(Exception exception)
    {
        lock (sync)
        {
            results.Enqueue((null, exception));
        }
    }

    public async Task<string?> CheckAndDownloadAsync(CancellationToken cancellationToken)
    {
        if (!Thread.CurrentThread.IsThreadPoolThread)
        {
            Interlocked.Increment(ref checksOffThreadPool);
        }

        Interlocked.Increment(ref checkCount);
        if (Hold is { } hold)
        {
            await hold.Task.WaitAsync(cancellationToken);
        }

        (string? Version, Exception? Failure) result;
        lock (sync)
        {
            result = results.Count > 0 ? results.Dequeue() : (null, null);
        }

        return result.Failure is { } failure ? throw failure : result.Version;
    }

    public void InstallAfterExit(UpdateRestart restart)
    {
        if (InstallFailure is { } failure)
        {
            throw failure;
        }

        Installs.Add(restart);
    }
}
