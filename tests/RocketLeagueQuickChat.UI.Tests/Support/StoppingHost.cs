using Microsoft.Extensions.Hosting;

namespace RocketLeagueQuickChat.UI.Tests.Support;

/// <summary>Starts to stop, and never gets to the end of it.</summary>
internal sealed class StoppingHost : IHost
{
    public TaskCompletionSource IsStopping { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IServiceProvider Services => throw new NotSupportedException();

    public void Dispose()
    {
    }

    public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        IsStopping.TrySetResult();
        return new TaskCompletionSource().Task;
    }
}
