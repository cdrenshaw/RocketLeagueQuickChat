using System.IO;
using System.Reflection;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>Reads what this copy of the app says about itself.</summary>
internal static class ThisApp
{
    internal const string LicenseFileName = "LICENSE.txt";
    internal const string NoticesFileName = "THIRD-PARTY-NOTICES.txt";

    // Not the entry assembly: in a test that's the test's own.
    private static readonly Assembly Program = typeof(Program).Assembly;

    /// <summary>The SDK puts the commit after a plus sign, in 40 characters.</summary>
    public static string Version { get; } =
        Program.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    public static AppInfo Describe(DataFolder data)
    {
        var repository = Program.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "RepositoryUrl").Value!;
        return new AppInfo(
            Version,
            data.Paths.DataFolder,
            data.Paths.LogsFolder,
            Path.Combine(AppContext.BaseDirectory, LicenseFileName),
            Path.Combine(AppContext.BaseDirectory, NoticesFileName),
            repository,
            data.IsOverridden);
    }
}
