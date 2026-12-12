namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>
/// Runs an action once on the UI thread after a delay. Starting it again or stopping it also drops a tick that's already on
/// its way. Used on the UI thread only.
/// </summary>
internal sealed class UiTimer(TimeProvider time, IUiDispatcher dispatcher, Action action) : IDisposable
{
    private ITimer? timer;
    private int version;

    public void Start(TimeSpan delay)
    {
        Stop();
        var started = version;
        timer = time.CreateTimer(_ => dispatcher.Post(() => Tick(started)), null, delay, Timeout.InfiniteTimeSpan);
    }

    public void Stop()
    {
        version++;
        timer?.Dispose();
        timer = null;
    }

    public void Dispose() => Stop();

    private void Tick(int started)
    {
        if (started == version)
        {
            Stop();
            action();
        }
    }
}
