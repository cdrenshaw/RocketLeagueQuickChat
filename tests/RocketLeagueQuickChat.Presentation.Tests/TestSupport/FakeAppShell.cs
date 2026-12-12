using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

internal sealed class FakeAppShell : IAppShell
{
    public int ShowCount { get; private set; }

    public int ExitCount { get; private set; }

    public void ShowWindow() => ShowCount++;

    public Task ExitAsync()
    {
        ExitCount++;
        return Task.CompletedTask;
    }
}
