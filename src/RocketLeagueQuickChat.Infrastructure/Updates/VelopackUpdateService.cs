using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Updates;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace RocketLeagueQuickChat.Infrastructure.Updates;

/// <summary>
/// Updates from the GitHub releases, through Velopack (ADR 0006). Velopack checks a download's size and hash before it counts
/// as ready.
/// </summary>
/// <param name="manager">Null in a copy that Velopack didn't install, which can't update itself.</param>
/// <param name="packagesFolder">Where Velopack keeps what it downloaded.</param>
internal sealed class VelopackUpdateService(UpdateManager? manager, string? packagesFolder, TimeProvider time) : IUpdateService
{
    /// <summary>
    /// How long nothing may arrive before a check counts as failed. Velopack itself waits forever for a connection that went
    /// silent. It only reports every few megabytes, so this has to be long enough for a slow connection to get that far.
    /// </summary>
    internal static readonly TimeSpan StallLimit = TimeSpan.FromMinutes(5);

    public bool IsSupported => manager is not null;

    public string? ReadyVersion => manager?.UpdatePendingRestart?.Version.ToString();

    /// <summary>
    /// For the running program. The host has to have called <c>VelopackApp.Run</c> before this; tests and the EF Core tools
    /// never do, and get a service without updates.
    /// </summary>
    /// <param name="repositoryUrl">The GitHub repository with the releases.</param>
    public static VelopackUpdateService ForThisProgram(string repositoryUrl, TimeProvider time)
    {
        if (!VelopackLocator.IsCurrentSet || VelopackLocator.Current.CurrentlyInstalledVersion is not { } installed)
        {
            return new VelopackUpdateService(null, null, time);
        }

        // Releases have no deltas. With this, one that has them by mistake is downloaded whole too.
        var manager = new UpdateManager(SourceFor(repositoryUrl, installed), new UpdateOptions { MaximumDeltasBeforeFallback = 0 });
        return new VelopackUpdateService(manager, VelopackLocator.Current.PackagesDir, time);
    }

    /// <summary>Whoever runs a pre-release gets the next one too. Everyone else only ever sees finished versions.</summary>
    internal static GithubSource SourceFor(string repositoryUrl, SemanticVersion installed) =>
        new(repositoryUrl, accessToken: null, prerelease: installed.IsPrerelease);

    public async Task<string?> CheckAndDownloadAsync(CancellationToken cancellationToken)
    {
        var updates = Manager;
        using var stall = new CancellationTokenSource(StallLimit, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stall.Token);
        try
        {
            // Velopack's check takes no token. One that's cancelled here ends by itself, unheard.
            var found = await updates.CheckForUpdatesAsync().WaitAsync(either.Token).ConfigureAwait(false);
            if (found is null)
            {
                DeleteWithdrawn(updates);
                return ReadyVersion;
            }

            stall.CancelAfter(StallLimit);
            await updates.DownloadUpdatesAsync(found, _ => stall.CancelAfter(StallLimit), either.Token).ConfigureAwait(false);
            return found.TargetFullRelease.Version.ToString();
        }
        catch (OperationCanceledException exception) when (stall.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Nothing arrived for too long.", exception);
        }
    }

    public void InstallAfterExit(UpdateRestart restart)
    {
        var updates = Manager;
        var ready = updates.UpdatePendingRestart ?? throw new InvalidOperationException("No update is ready to install.");

        // The updater shows its progress only to a player who waits for the window.
        updates.WaitExitThenApplyUpdates(
            ready,
            silent: restart == UpdateRestart.InTray,
            restart: true,
            restartArgs: restart == UpdateRestart.InTray ? [StartArguments.Tray] : null);
    }

    /// <summary>
    /// An update waits, but GitHub has nothing newer than this version: the release was taken back, and a release is only
    /// taken back when it does harm. If the package can't be deleted, the update goes on counting as ready.
    /// </summary>
    private void DeleteWithdrawn(UpdateManager updates)
    {
        if (packagesFolder is null || updates.UpdatePendingRestart is not { } withdrawn)
        {
            return;
        }

        try
        {
            File.Delete(Path.Combine(packagesFolder, withdrawn.FileName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another program has it open. The next check tries again.
        }
    }

    private UpdateManager Manager => manager ?? throw new InvalidOperationException("This copy can't update itself.");
}
