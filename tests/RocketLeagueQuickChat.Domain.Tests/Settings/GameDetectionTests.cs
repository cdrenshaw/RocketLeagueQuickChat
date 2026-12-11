using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Domain.Tests.Settings;

public class GameDetectionTests
{
    [Fact]
    public void By_default_the_game_is_RocketLeague_exe_with_a_title_starting_Rocket_League()
    {
        Assert.Equal("RocketLeague.exe", GameDetection.Default.ProcessName);
        Assert.Equal("Rocket League", GameDetection.Default.TitlePrefix);
    }

    [Theory]
    [InlineData("RocketLeague.exe", "Rocket League (64-bit, DX11, Cooked)")]
    [InlineData("rocketleague.EXE", "ROCKET LEAGUE")]
    public void The_game_matches_ignoring_letter_case(string process, string title) =>
        Assert.True(GameDetection.Default.Matches(process, title));

    [Theory]
    [InlineData("notepad.exe", "Rocket League")]
    [InlineData("RocketLeague.exe", "Launcher")]
    [InlineData("RocketLeague.exe", "")]
    public void Another_program_or_window_does_not_match(string process, string title) =>
        Assert.False(GameDetection.Default.Matches(process, title));

    [Fact]
    public void An_empty_title_prefix_matches_any_title() =>
        Assert.True(GameDetection.Create("RocketLeague.exe", "").Value.Matches("RocketLeague.exe", "anything"));

    [Fact]
    public void Names_are_trimmed()
    {
        var detection = GameDetection.Create("  Game.exe ", " Game ").Value;

        Assert.Equal(("Game.exe", "Game"), (detection.ProcessName, detection.TitlePrefix));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"C:\Games\RocketLeague.exe")]
    [InlineData("Games/RocketLeague.exe")]
    [InlineData("RocketLeague")]
    [InlineData("RocketLeague.exe\u0000")]
    public void A_program_name_must_be_a_file_name_ending_in_exe(string processName) =>
        Assert.Equal(GameDetection.ProcessNameField, Assert.Single(GameDetection.Create(processName, "Rocket League").Problems).Field);

    [Fact]
    public void A_program_name_longer_than_Windows_allows_is_rejected() =>
        Assert.False(GameDetection.Create(new string('a', GameDetection.MaxProcessNameLength) + ".exe", "").IsValid);

    [Fact]
    public void A_title_prefix_is_bounded_and_has_no_control_characters()
    {
        Assert.Equal(GameDetection.TitlePrefixField, Assert.Single(GameDetection.Create("Game.exe", new string('a', GameDetection.MaxTitlePrefixLength + 1)).Problems).Field);
        Assert.Equal(GameDetection.TitlePrefixField, Assert.Single(GameDetection.Create("Game.exe", "Rocket\nLeague").Problems).Field);
    }
}
