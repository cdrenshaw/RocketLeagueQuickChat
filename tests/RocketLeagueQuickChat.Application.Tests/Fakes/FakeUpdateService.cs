using RocketLeagueQuickChat.Application.Updates;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// The update service. Each check takes the next queued result (<see cref="Returns"/> a version or null,
/// <see cref="Throws"/> an exception), up to date once the queue is empty. <see cref="Hold"/>, when set, keeps every
/// check in flight until it completes.
/// </summary>
internal sealed class FakeUpdateService : IUpdateService
{
    private readonly Lock sync = new();
    private readonly Queue<(string? Version, Exception? Failure)> results = new();
    private int checkCount;
    private int appliedAndRestarted;
    private int appliedOnExit;

    public bool IsSupported { get; set; } = true;

    public string CurrentVersion { get; set; } = "1.0.0";

    public string? ReadyVersion { get; set; }

    public TaskCompletionSource? Hold { get; set; }

    public int CheckCount => Volatile.Read(ref checkCount);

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
}
