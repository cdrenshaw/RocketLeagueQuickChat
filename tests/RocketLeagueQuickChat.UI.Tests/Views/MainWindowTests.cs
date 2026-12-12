using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using RocketLeagueQuickChat.UI.Tests.Support;
using Wpf.Ui.Appearance;

namespace RocketLeagueQuickChat.UI.Tests.Views;

/// <summary>The real window and views, laid out but never on screen.</summary>
[Collection(WpfApp.Collection)]
public sealed partial class MainWindowTests
{
    private static readonly ApplicationTheme[] Themes = [ApplicationTheme.Light, ApplicationTheme.Dark, ApplicationTheme.HighContrast];

    public static TheoryData<string, ApplicationTheme> StatesAndThemes =>
        [.. WindowStates.Names.SelectMany(state => Themes.Select(theme => (state, theme)))];

    [Theory]
    [MemberData(nameof(StatesAndThemes))]
    public Task Every_binding_and_resource_is_found(string state, ApplicationTheme theme) => WpfApp.RunAsync(async () =>
    {
        WpfApp.Use(theme);
        using var app = await WindowStates.StartAsync(state);
        using var problems = new WpfProblems();

        _ = await Layout.ShowAsync(app);

        Assert.Equal("", string.Join(Environment.NewLine, problems.Found));
    });

    /// <summary>The test above would pass just as well if it heard nothing.</summary>
    [Fact]
    public Task A_binding_to_nothing_is_heard() => WpfApp.RunAsync(async () =>
    {
        using var problems = new WpfProblems();
        var text = new TextBlock { DataContext = "GG" };

        _ = text.SetBinding(TextBlock.TextProperty, new Binding("Misspelled"));
        await Layout.RunAsync(text);

        Assert.Contains("Misspelled", Assert.Single(problems.Found), StringComparison.Ordinal);
    });

    /// <summary>Those in triggers too, which a window that happens not to need them never looks up.</summary>
    [Fact]
    public Task Every_theme_has_every_color_and_style_the_views_name() => WpfApp.RunAsync(() =>
    {
        var views = Directory.GetFiles(Path.Combine(SolutionFolder(), "src", "RocketLeagueQuickChat.UI"), "*.xaml", SearchOption.AllDirectories);
        var keys = views.SelectMany(view => DynamicResourceKey().Matches(File.ReadAllText(view))).Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Contains("SystemFillColorCautionBrush", keys);

        foreach (var theme in Themes)
        {
            WpfApp.Use(theme);
            Assert.All(keys, key => Assert.NotNull(System.Windows.Application.Current.TryFindResource(key)));
        }

        return Task.CompletedTask;
    });

    [Theory]
    [MemberData(nameof(StatesAndThemes))]
    public Task Everything_that_can_be_used_has_a_name(string state, ApplicationTheme theme) => WpfApp.RunAsync(async () =>
    {
        WpfApp.Use(theme);
        using var app = await WindowStates.StartAsync(state);

        var content = await Layout.ShowAsync(app);

        var controls = Layout.Shown(content)
            .Where(c => c is ButtonBase { TemplatedParent: not ScrollBar } or TextBox or ListBoxItem)
            .ToList();
        Assert.Contains(controls, c => c is Wpf.Ui.Controls.TitleBarButton);
        Assert.All(controls, c => Assert.NotEqual("", UIElementAutomationPeer.CreatePeerForElement(c).GetName()));
    });

    /// <summary>The order things are written in is the order Tab goes through them.</summary>
    [Theory]
    [InlineData("editing", "Quick chats on|Add quick chat|More|F13, All chat, GG go!, on|No key, All chat, Nice shot!, on|Key: F13|Remove the key|All|Team|Party|Message|Save|Cancel|Delete|Activity")]
    [InlineData("after a delete", "Quick chats on|Add quick chat|More|No key, All chat, Nice shot!, on|Undo|Close, and don't undo|Activity")]
    public Task Tab_goes_from_top_to_bottom(string state, string order) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);

        var content = await Layout.ShowAsync(app);

        var stops = Layout.Shown(content)
            .OfType<Control>()
            .Where(c => c is { Focusable: true, IsTabStop: true, IsEnabled: true } && c is not Wpf.Ui.Controls.TitleBarButton)
            .Select(c => UIElementAutomationPeer.CreatePeerForElement(c)?.GetName());
        Assert.Equal(order.Split('|'), stops);
    });

    private static string SolutionFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "RocketLeagueQuickChat.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException($"No solution above {AppContext.BaseDirectory}.");
        }

        return folder.FullName;
    }

    [GeneratedRegex(@"\{DynamicResource (\w+)\}")]
    private static partial Regex DynamicResourceKey();
}
