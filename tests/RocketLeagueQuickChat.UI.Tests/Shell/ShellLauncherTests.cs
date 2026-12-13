using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;
using RocketLeagueQuickChat.UI.Shell;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

/// <summary>Only what doesn't open: a test never starts another program on the PC of whoever runs it.</summary>
public sealed class ShellLauncherTests
{
    [Fact]
    public async Task What_Windows_cant_open_is_said_and_logged_without_its_name()
    {
        using var folder = new TempFolder();
        var log = new ListLogger<ShellLauncher>();
        var missing = Path.Combine(folder.Path, "missing.txt");

        var refusal = await Assert.ThrowsAsync<UserFacingException>(() => new ShellLauncher(log).OpenAsync(missing));

        Assert.Equal($"Windows couldn't open {missing}.", refusal.Message);
        Assert.DoesNotContain("missing", Assert.Single(log.Entries).Message, StringComparison.Ordinal);
    }
}
