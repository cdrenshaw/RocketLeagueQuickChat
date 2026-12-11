namespace RocketLeagueQuickChat.Application.Configuration;

/// <summary>
/// The write gate of <see cref="ActiveConfiguration"/>, held from read to publish. Disposing it releases the gate once.
/// </summary>
internal sealed class ConfigurationUpdate(ActiveConfiguration configuration) : IDisposable
{
    private int disposed;

    public ConfigurationSnapshot Current => configuration.Current;

    /// <summary>Makes <paramref name="snapshot"/> current, then raises <see cref="ActiveConfiguration.Changed"/>.</summary>
    public void Publish(ConfigurationSnapshot snapshot)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(snapshot);

        configuration.Publish(snapshot);
    }

    /// <summary>Releases the gate. Idempotent.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        configuration.EndUpdate();
    }
}
