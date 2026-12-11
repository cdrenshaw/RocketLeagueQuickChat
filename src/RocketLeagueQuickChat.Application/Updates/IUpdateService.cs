namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>
/// Finds, downloads and applies updates. The adapter keeps the update it found, so no updater type crosses into
/// Application.
/// </summary>
public interface IUpdateService
{
    /// <summary>False when the app wasn't installed by the updater (development builds).</summary>
    bool IsSupported { get; }

    /// <summary>The entry assembly's informational version; never null.</summary>
    string CurrentVersion { get; }

    /// <summary>An update downloaded by an earlier run and waiting to be applied, or null.</summary>
    string? ReadyVersion { get; }

    /// <summary>
    /// Checks for a release and downloads it, as a delta when it can. Returns the version now ready, or null when up to
    /// date. Runs on the thread pool; may throw any network or IO exception.
    /// </summary>
    Task<string?> CheckAndDownloadAsync(CancellationToken cancellationToken);

    /// <summary>Applies the ready update and restarts; normally doesn't return. <see cref="InvalidOperationException"/> if none is ready.</summary>
    void ApplyAndRestart();

    /// <summary>Applies the ready update once the app has exited, without restarting. <see cref="InvalidOperationException"/> if none is ready.</summary>
    void ApplyOnExit();
}
