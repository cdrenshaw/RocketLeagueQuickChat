using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// The stored settings, in memory. <see cref="FailNext"/> makes the next call throw before it changes anything.
/// <see cref="CallsOffThreadPool"/> counts calls made on a thread that isn't a thread pool thread.
/// </summary>
internal sealed class FakeSettingsRepository : ISettingsRepository
{
    private readonly Lock sync = new();
    private readonly TaskCompletionSource saveWaiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AppSettings stored = AppSettings.Default;
    private Exception? failNext;
    private int saveCount;
    private int getCount;
    private int callsOffThreadPool;

    public AppSettings Stored
    {
        get
        {
            lock (sync)
            {
                return stored;
            }
        }

        set
        {
            lock (sync)
            {
                stored = value;
            }
        }
    }

    public int SaveCount => Volatile.Read(ref saveCount);

    public int GetCount => Volatile.Read(ref getCount);

    /// <summary>Calls made on a thread that isn't a thread pool thread: in the app, the UI thread.</summary>
    public int CallsOffThreadPool => Volatile.Read(ref callsOffThreadPool);

    /// <summary>While set, a save waits for it: a slow disk.</summary>
    public TaskCompletionSource? SaveGate { get; set; }

    /// <summary>Done once a save waits for <see cref="SaveGate"/>. Whatever is stored after that comes after that save.</summary>
    public Task SaveWaiting => saveWaiting.Task;

    public void FailNext(Exception exception)
    {
        lock (sync)
        {
            failNext = exception;
        }
    }

    public Task<AppSettings> GetAsync(CancellationToken cancellationToken)
    {
        NoteThread();
        Interlocked.Increment(ref getCount);
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfFailing();
        return Task.FromResult(Stored);
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        NoteThread();
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfFailing();
        if (SaveGate is { } gate)
        {
            _ = saveWaiting.TrySetResult();
            await gate.Task;
        }

        Stored = settings;
        Interlocked.Increment(ref saveCount);
    }

    private void NoteThread()
    {
        if (!Thread.CurrentThread.IsThreadPoolThread)
        {
            Interlocked.Increment(ref callsOffThreadPool);
        }
    }

    private void ThrowIfFailing()
    {
        Exception? failure;
        lock (sync)
        {
            failure = failNext;
            failNext = null;
        }

        if (failure is not null)
        {
            throw failure;
        }
    }
}
