using RocketLeagueQuickChat.Application;

namespace RocketLeagueQuickChat.Infrastructure.Tests;

public sealed class AppPathsTests
{
    [Fact]
    public void The_data_folder_is_RocketLeagueQuickChat_in_the_roaming_profile()
    {
        var paths = AppPaths.InApplicationData(@"C:\Profile\AppData\Roaming");

        Assert.Equal(@"C:\Profile\AppData\Roaming\RocketLeagueQuickChat", paths.DataFolder);
        Assert.Equal(@"C:\Profile\AppData\Roaming\RocketLeagueQuickChat\quickchat.db", paths.DatabasePath);
    }

    [Fact]
    public void The_current_users_data_is_in_the_roaming_profile()
    {
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        Assert.Equal(Path.Combine(roaming, "RocketLeagueQuickChat"), AppPaths.ForCurrentUser().DataFolder);
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative")]
    public void A_profile_with_no_AppData_folder_is_a_user_facing_error(string applicationData)
    {
        var exception = Assert.Throws<UserFacingException>(() => AppPaths.InApplicationData(applicationData));

        Assert.Equal(AppPaths.NoApplicationDataMessage, exception.Message);
    }

    [Fact]
    public void The_database_and_the_logs_sit_in_the_data_folder()
    {
        var paths = new AppPaths(@"C:\Profile\Data");

        Assert.Equal(@"C:\Profile\Data", paths.DataFolder);
        Assert.Equal(@"C:\Profile\Data\quickchat.db", paths.DatabasePath);
        Assert.Equal(@"C:\Profile\Data\logs", paths.LogsFolder);
    }

    [Fact]
    public void A_trailing_separator_is_trimmed()
    {
        var paths = new AppPaths(@"C:\Profile\Data\");

        Assert.Equal(@"C:\Profile\Data", paths.DataFolder);
        Assert.Equal(@"C:\Profile\Data\quickchat.db", paths.DatabasePath);
    }

    [Fact]
    public void A_relative_data_folder_is_refused()
    {
        var exception = Assert.Throws<ArgumentException>(() => new AppPaths(@"Profile\Data"));

        Assert.Equal("dataFolder", exception.ParamName);
    }
}
