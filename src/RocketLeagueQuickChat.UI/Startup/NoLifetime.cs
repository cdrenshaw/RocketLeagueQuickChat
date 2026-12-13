using Microsoft.Extensions.Hosting;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>
/// The window decides when the app starts and ends. The host's own lifetime would listen for Ctrl+C in a console this app
/// doesn't have.
/// </summary>
internal sealed class NoLifetime : IHostLifetime
{
    public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
