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
    public void The_name_and_the_title_change_one_at_a_time()
    {
        Assert.Equal(GameDetection.Create("Game.exe", "Rocket League").Value, GameDetection.Default.WithProcessName(" Game.exe ").Value);
        Assert.Equal(GameDetection.Create("RocketLeague.exe", "").Value, GameDetection.Default.WithTitlePrefix(" ").Value);
        Assert.Equal(GameDetection.ProcessNameField, Assert.Single(GameDetection.Default.WithProcessName("Game").Problems).Field);
        Assert.Equal(GameDetection.TitlePrefixField, Assert.Single(GameDetection.Default.WithTitlePrefix("a\tb").Problems).Field);
    }

    [Theory]
    [InlineData("Game.exe", "rocket league (64-bit)", "Rocket League")]
    [InlineData("Game.exe", "Untitled - Game", "")]
    [InlineData("Game.exe", "", "")]
    public void A_window_the_player_points_at_is_recognized_from_then_on(string process, string title, string prefix)
    {
        var fitted = GameDetection.Default.FittedTo(process, title).Value;

        Assert.Equal((process, prefix), (fitted.ProcessName, fitted.TitlePrefix));
        Assert.True(fitted.Matches(process, title));
    }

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
    public void A_program_name_longer_than_Windows_allows_is_rejected_for_its_length()
    {
        var problem = Assert.Single(GameDetection.Create(new string('a', GameDetection.MaxProcessNameLength) + ".exe", "").Problems);

        Assert.Equal(GameDetection.ProcessNameField, problem.Field);
        Assert.Equal("A program name can be up to 260 characters.", problem.Message);
    }

    [Fact]
    public void A_program_name_without_exe_is_told_so() =>
        Assert.Equal("A program name ends in .exe, such as RocketLeague.exe.", Assert.Single(GameDetection.Create("RocketLeague", "").Problems).Message);

    [Fact]
    public void A_title_prefix_that_is_too_long_is_told_its_limit()
    {
        var problem = Assert.Single(GameDetection.Create("Game.exe", new string('a', GameDetection.MaxTitlePrefixLength + 1)).Problems);

        Assert.Equal(GameDetection.TitlePrefixField, problem.Field);
        Assert.Equal("Use up to 256 characters of the window's title.", problem.Message);
    }

    [Theory]
    [InlineData("Rocket\nLeague")]
    [InlineData("Rocket\tLeague")]
    public void A_title_prefix_with_a_control_character_is_told_so(string prefix)
    {
        var problem = Assert.Single(GameDetection.Create("Game.exe", prefix).Problems);

        Assert.Equal(GameDetection.TitlePrefixField, problem.Field);
        Assert.Equal("A window title can't contain line breaks, tabs or other control characters.", problem.Message);
    }
}
