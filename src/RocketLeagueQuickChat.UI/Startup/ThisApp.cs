using System.IO;
using System.Reflection;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>Reads what this copy of the app says about itself.</summary>
internal static class ThisApp
{
    internal const string LicenseFileName = "LICENSE.txt";
    internal const string NoticesFileName = "THIRD-PARTY-NOTICES.txt";

    public static AppInfo Describe(DataFolder data)
    {
        // Not the entry assembly: in a test that's the test's own.
        var program = typeof(Program).Assembly;
        var version = program.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var repository = program.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "RepositoryUrl").Value!;
        return new AppInfo(
            WithoutCommit(version),
            data.Paths.DataFolder,
            data.Paths.LogsFolder,
            Path.Combine(AppContext.BaseDirectory, LicenseFileName),
            Path.Combine(AppContext.BaseDirectory, NoticesFileName),
            repository,
            data.IsOverridden);
    }

    /// <summary>The SDK puts the commit after a plus sign, in 40 characters.</summary>
    private static string WithoutCommit(string version) => version.Split('+')[0];
}
