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

    /// <summary>Without the shell, Windows takes everything for a program.</summary>
    [Fact]
    public void A_folder_a_file_and_an_address_are_opened_the_way_a_double_click_does()
    {
        using var folder = new TempFolder();
        _ = Directory.CreateDirectory(folder.Path);
        var file = Path.Combine(folder.Path, "notes.txt");

        var asked = new[] { folder.Path, file, "https://example.com/" }.Select(ShellLauncher.StartInfoFor).ToList();

        Assert.All(asked, info => Assert.True(info.UseShellExecute));

        // Not the app's own folder, which an update has to replace while what was opened stays open.
        Assert.All(asked, info => Assert.Equal(Environment.SystemDirectory, info.WorkingDirectory));
        Assert.Equal([folder.Path + Path.DirectorySeparatorChar, file, "https://example.com/"], asked.Select(info => info.FileName));
    }
}
