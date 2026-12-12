using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

public sealed class DisclosureTextTests
{
    private static readonly string Text = string.Join("\n", DisclosureText.Sections.SelectMany(s => s.Points));

    // The notice is honest about what can be seen and who stands behind the app. These words must not get lost.
    [Theory]
    [InlineData("synthetic")]
    [InlineData("Easy Anti-Cheat can see that")]
    [InlineData("not approval from Epic, Psyonix or Easy Anti-Cheat")]
    [InlineData("no official ruling on chat macros")]
    [InlineData("at your own risk")]
    [InlineData("doesn't open or read the game's process")]
    [InlineData("only network call is the update check")]
    public void The_first_run_notice_says_it_plainly(string words) => Assert.Contains(words, Text, StringComparison.Ordinal);
}
