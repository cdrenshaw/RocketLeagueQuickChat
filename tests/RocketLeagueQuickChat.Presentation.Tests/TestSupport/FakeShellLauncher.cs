using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

/// <summary>Opens nothing, and says what it was asked for.</summary>
internal sealed class FakeShellLauncher : IShellLauncher
{
    public List<string> Opened { get; } = [];

    public Exception? Failure { get; set; }

    public Task OpenAsync(string target)
    {
        if (Failure is { } failure)
        {
            return Task.FromException(failure);
        }

        Opened.Add(target);
        return Task.CompletedTask;
    }
}
