using System.Text.Json;
using System.Text.RegularExpressions;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Tests.Startup;

/// <summary>The licenses of what the app is built with ask for their notices to come along.</summary>
public sealed partial class NoticesTests
{
    private static readonly string[] FileKinds = ["runtime", "native", "runtimeTargets"];

    /// <summary>One that only hands on other packages puts no file beside the program, so it isn't part of the app.</summary>
    [Fact]
    public void Every_package_that_comes_with_the_app_is_in_the_notices()
    {
        using var dependencies = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RLQC.deps.json")));
        var root = dependencies.RootElement;
        var packages = root.GetProperty("libraries").EnumerateObject()
            .Where(library => library.Value.GetProperty("type").GetString() == "package")
            .Select(library => library.Name)
            .ToHashSet();
        var shipped = root.GetProperty("targets").EnumerateObject().First().Value.EnumerateObject()
            .Where(library => packages.Contains(library.Name) && HasFiles(library.Value))
            .Select(library => library.Name.Split('/')[0])
            .Order(StringComparer.Ordinal)
            .ToList();
        var notices = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, ThisApp.NoticesFileName));

        Assert.Contains("WPF-UI", shipped);
        Assert.Equal(shipped, PackageLine().Matches(notices).Select(line => line.Groups[1].Value).Order(StringComparer.Ordinal));
    }

    /// <summary>Other works have their own notices in these, so they're shipped whole.</summary>
    [Fact]
    public void The_notices_of_dotnet_itself_are_beside_them()
    {
        var notices = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, ThisApp.NoticesFileName));

        Assert.Contains("DOTNET-THIRD-PARTY-NOTICES.txt", notices, StringComparison.Ordinal);
        Assert.Contains(".NET", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DOTNET-THIRD-PARTY-NOTICES.txt")), StringComparison.Ordinal);
    }

    private static bool HasFiles(JsonElement library) => FileKinds.Any(kind => library.TryGetProperty(kind, out _));

    /// <summary>A package stands alone on its line, two spaces in.</summary>
    [GeneratedRegex(@"^ {2}([A-Za-z][\w.\-]+)\r?$", RegexOptions.Multiline)]
    private static partial Regex PackageLine();
}
