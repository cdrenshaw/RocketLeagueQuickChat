using System.IO;
using System.Text.Json;
using System.Xml.Linq;

namespace RocketLeagueQuickChat.Architecture.Tests;

/// <summary>
/// Each .NET tool in .config/dotnet-tools.json must match the library it works with. vpk packs what the Velopack library
/// unpacks and updates. dotnet-ef generates migrations for the EF Core version the app runs.
/// </summary>
public class ToolVersionTests
{
    internal static readonly DirectoryInfo Root = FindRoot();

    [Theory]
    [InlineData("vpk", "Velopack")]
    [InlineData("dotnet-ef", "Microsoft.EntityFrameworkCore.Design")]
    public void Each_tool_matches_its_library(string tool, string package) =>
        Assert.Equal(PackageVersion(package), ToolVersion(tool));

    private static string ToolVersion(string tool)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root.FullName, ".config", "dotnet-tools.json")));
        return manifest.RootElement.GetProperty("tools").GetProperty(tool).GetProperty("version").GetString()!;
    }

    private static string PackageVersion(string package) =>
        XDocument.Load(Path.Combine(Root.FullName, "Directory.Packages.props"))
            .Descendants("PackageVersion")
            .Single(e => (string?)e.Attribute("Include") == package)
            .Attribute("Version")!.Value;

    private static DirectoryInfo FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "RocketLeagueQuickChat.slnx")))
            {
                return directory;
            }
        }

        throw new InvalidOperationException($"No RocketLeagueQuickChat.slnx above {AppContext.BaseDirectory}.");
    }
}
