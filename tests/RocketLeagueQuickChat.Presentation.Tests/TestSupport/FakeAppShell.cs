using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

internal sealed class FakeAppShell : IAppShell
{
    public int ShowCount { get; private set; }

    public int ExitCount { get; private set; }

    /// <summary>For a test that can't await the exit itself.</summary>
    public TaskCompletionSource Exited { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>What else happens then. Nothing, unless the test has a window.</summary>
    public Action Showing { get; set; } = () => { };

    public void ShowWindow()
    {
        ShowCount++;
        Showing();
    }

    public Task ExitAsync()
    {
        ExitCount++;
        _ = Exited.TrySetResult();
        return Task.CompletedTask;
    }
}
