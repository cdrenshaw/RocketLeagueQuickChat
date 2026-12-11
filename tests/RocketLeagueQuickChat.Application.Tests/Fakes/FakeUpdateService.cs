using RocketLeagueQuickChat.Application.Updates;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// The update service. Each check takes the next queued result (<see cref="Returns"/> a version or null,
/// <see cref="Throws"/> an exception), up to date once the queue is empty. <see cref="Hold"/>, when set, keeps every
/// check in flight until it completes. <see cref="PropertyReads"/> counts reads of the three properties, and
/// <see cref="ChecksOffThreadPool"/> the checks started on a thread that isn't a thread pool thread.
/// </summary>
internal sealed class FakeUpdateService : IUpdateService
{
    private readonly Lock sync = new();
    private readonly Queue<(string? Version, Exception? Failure)> results = new();
    private bool isSupported = true;
    private string currentVersion = "1.0.0";
    private string? readyVersion;
    private int propertyReads;
    private int checkCount;
    private int checksOffThreadPool;
    private int appliedAndRestarted;
    private int appliedOnExit;

    /// <summary>Set by the test before the code under test first reads it.</summary>
    public bool IsSupported
    {
        get
        {
            CountRead();
            return isSupported;
        }

        set => isSupported = value;
    }

    /// <summary>Set by the test before the code under test first reads it.</summary>
    public string CurrentVersion
    {
        get
        {
            CountRead();
            return currentVersion;
        }

        set => currentVersion = value;
    }

    /// <summary>Set by the test before the code under test first reads it.</summary>
    public string? ReadyVersion
    {
        get
        {
            CountRead();
            return readyVersion;
        }

        set => readyVersion = value;
    }

    public TaskCompletionSource? Hold { get; set; }

    /// <summary>
    /// Reads of <see cref="IsSupported"/>, <see cref="CurrentVersion"/> and <see cref="ReadyVersion"/> by the code under
    /// test.
    /// </summary>
    public int PropertyReads => Volatile.Read(ref propertyReads);

    public int CheckCount => Volatile.Read(ref checkCount);

    /// <summary>Checks started on a thread that isn't a thread pool thread: in the app, the UI thread.</summary>
    public int ChecksOffThreadPool => Volatile.Read(ref checksOffThreadPool);

    public bool AppliedAndRestarted => Volatile.Read(ref appliedAndRestarted) != 0;

    public bool AppliedOnExit => Volatile.Read(ref appliedOnExit) != 0;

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

    public void ApplyAndRestart() => Interlocked.Exchange(ref appliedAndRestarted, 1);

    public void ApplyOnExit() => Interlocked.Exchange(ref appliedOnExit, 1);

    private void CountRead() => Interlocked.Increment(ref propertyReads);
}
