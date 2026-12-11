using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>The stored settings, in memory. <see cref="FailNext"/> makes the next call throw before it changes anything.</summary>
internal sealed class FakeSettingsRepository : ISettingsRepository
{
    private readonly Lock sync = new();
    private AppSettings stored = AppSettings.Default;
    private Exception? failNext;
    private int saveCount;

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

    public void FailNext(Exception exception)
    {
        lock (sync)
        {
            failNext = exception;
        }
    }

    public Task<AppSettings> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfFailing();
        return Task.FromResult(Stored);
    }

    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfFailing();
        Stored = settings;
        Interlocked.Increment(ref saveCount);
        return Task.CompletedTask;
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
