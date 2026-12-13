namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>
/// Finds, downloads and installs updates. The adapter keeps the update it found, so no updater type crosses into
/// Application.
/// </summary>
public interface IUpdateService
{
    /// <summary>False when the app wasn't installed by the updater (development builds). Worked out once; never throws.</summary>
    bool IsSupported { get; }

    /// <summary>
    /// The version that is downloaded and waits to be installed, or null. Looks every time, because a failed download can
    /// take it away; never throws.
    /// </summary>
    string? ReadyVersion { get; }

    /// <summary>
    /// Checks for a release and downloads its whole package (ADR 0006). Returns the version now ready, or null when up to
    /// date. An update that waited but isn't on offer any more is deleted. <see cref="UpdateCoordinator"/> calls it on the
    /// thread pool, never on the UI thread; may throw any network or IO exception, and a <see cref="TimeoutException"/> when
    /// nothing arrives for minutes.
    /// </summary>
    Task<string?> CheckAndDownloadAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Starts the updater, which installs the ready update as soon as this app has ended, and then starts the app again.
    /// Returns at once, and the caller ends the app. <see cref="InvalidOperationException"/> if none is ready; may throw if the updater can't be started.
    /// </summary>
    /// <param name="restart">How the app is to start again.</param>
    void InstallAfterExit(UpdateRestart restart);
}
