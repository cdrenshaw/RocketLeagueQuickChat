using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Tests.Startup;

public class StartOptionsTests
{
    [Theory]
    [InlineData("--tray")]
    [InlineData("--TRAY")]
    public void It_starts_in_the_tray_when_asked_to(string argument) =>
        Assert.True(StartOptions.Parse(["--something-newer", argument]).StartInTray);

    [Theory]
    [InlineData()]
    [InlineData("tray")]
    [InlineData("--tray=no")]
    [InlineData("--something-newer")]
    public void It_shows_the_window_otherwise(params string[] arguments) =>
        Assert.False(StartOptions.Parse(arguments).StartInTray);
}
