namespace RocketLeagueQuickChat.Infrastructure.Windows.Startup;

/// <summary>
/// One RL Quick Chat per Windows session. Holding it means a named mutex exists; nobody ever owns or waits for the mutex,
/// so it can be released on any thread and can't be abandoned. Windows removes it when the last handle closes, even after a
/// crash.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex mutex;

    private SingleInstanceGuard(Mutex mutex) => this.mutex = mutex;

    /// <summary>The guard, or null when another instance is running.</summary>
    public static SingleInstanceGuard? TryAcquire() => TryAcquire(InstanceNames.Mutex);

    public void Dispose() => mutex.Dispose();

    internal static SingleInstanceGuard? TryAcquire(string name)
    {
        Mutex mutex;
        bool isNew;
        try
        {
            mutex = new Mutex(initiallyOwned: false, name, out isNew);
        }
        catch (UnauthorizedAccessException)
        {
            // It exists, and it isn't ours to open: the running instance was started as administrator.
            return null;
        }

        if (isNew)
        {
            return new SingleInstanceGuard(mutex);
        }

        mutex.Dispose();
        return null;
    }
}
