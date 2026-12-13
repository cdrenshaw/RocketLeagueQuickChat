using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Tests.Startup;

public class DataFolderTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Without_the_variable_the_data_is_in_the_players_profile(string? variable)
    {
        var data = DataFolder.Resolve(variable);

        Assert.False(data.IsOverridden);
        Assert.Equal(AppPaths.ForCurrentUser().DataFolder, data.Paths.DataFolder);
    }

    [Fact]
    public void The_variable_moves_it()
    {
        var folder = Path.Combine(Path.GetTempPath(), "rlqc-tests", "elsewhere");

        var data = DataFolder.Resolve(folder);

        Assert.True(data.IsOverridden);
        Assert.Equal(folder, data.Paths.DataFolder);
    }

    [Theory]
    [InlineData("data")]
    [InlineData(@".\data")]
    [InlineData(@"\data")]
    [InlineData("C:data")]
    public void Anything_but_a_full_path_is_refused(string variable)
    {
        var exception = Assert.Throws<UserFacingException>(() => DataFolder.Resolve(variable));

        Assert.Contains(DataFolder.Variable, exception.Message, StringComparison.Ordinal);
        Assert.Contains(variable, exception.Message, StringComparison.Ordinal);
    }
}
