namespace RocketLeagueQuickChat.Application.Configuration;

/// <summary>
/// The configuration in use. Readers take <see cref="Current"/> with no lock from any thread. Writers (the services and
/// the loader) hold the update gate from read to publish, so a change computed from a stale snapshot can't overwrite
/// another.
/// </summary>
public sealed class ActiveConfiguration : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private ConfigurationSnapshot current = ConfigurationSnapshot.Empty;
    private int disposed;

    /// <summary>
    /// Raised on the publishing thread after <see cref="Current"/> is set, while the gate is held, so events arrive in
    /// publish order. Handlers must not block or start another update. A handler's exception reaches the publishing
    /// service, after <see cref="Current"/> has changed: that is a bug to fix.
    /// </summary>
    public event EventHandler<ConfigurationSnapshot>? Changed;

    public ConfigurationSnapshot Current => Volatile.Read(ref current);

    /// <summary>Idempotent.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        gate.Dispose();
    }

    /// <summary>Waits for the update gate. Dispose the update to release it.</summary>
    internal async Task<ConfigurationUpdate> BeginUpdateAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new ConfigurationUpdate(this);
    }

    /// <summary>Only through <see cref="ConfigurationUpdate.Publish"/>, with the gate held.</summary>
    internal void Publish(ConfigurationSnapshot snapshot)
    {
        Volatile.Write(ref current, snapshot);
        Changed?.Invoke(this, snapshot);
    }

    /// <summary>Only through <see cref="ConfigurationUpdate.Dispose"/>, once per update.</summary>
    internal void EndUpdate() => gate.Release();
}
