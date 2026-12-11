namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>
/// Finds, downloads and applies updates. The adapter keeps the update it found, so no updater type crosses into
/// Application.
/// </summary>
/// <remarks>
/// <see cref="IsSupported"/>, <see cref="CurrentVersion"/> and <see cref="ReadyVersion"/> are plain values, worked out
/// once when the adapter is built and never changed: reading one costs nothing, never blocks, never touches the disk and
/// never throws, on any thread. <see cref="UpdateCoordinator"/> reads each of them at most once.
/// </remarks>
public interface IUpdateService
{
    /// <summary>
    /// False when the app wasn't installed by the updater (development builds). Captured when the adapter is built.
    /// </summary>
    bool IsSupported { get; }

    /// <summary>The entry assembly's informational version; never null. Captured when the adapter is built.</summary>
    string CurrentVersion { get; }

    /// <summary>
    /// An update downloaded by an earlier run and waiting to be applied, or null. Captured when the adapter is built, not
    /// looked up on each read.
    /// </summary>
    string? ReadyVersion { get; }

    /// <summary>
    /// Checks for a release and downloads it, as a delta when it can. Returns the version now ready, or null when up to
    /// date. <see cref="UpdateCoordinator"/> calls it on the thread pool, never on the UI thread; may throw any network or
    /// IO exception.
    /// </summary>
    Task<string?> CheckAndDownloadAsync(CancellationToken cancellationToken);

    /// <summary>Applies the ready update and restarts; normally doesn't return. <see cref="InvalidOperationException"/> if none is ready.</summary>
    void ApplyAndRestart();

    /// <summary>Applies the ready update once the app has exited, without restarting. <see cref="InvalidOperationException"/> if none is ready.</summary>
    void ApplyOnExit();
}
