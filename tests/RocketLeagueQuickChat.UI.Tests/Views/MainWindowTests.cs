using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Tests.Support;
using RocketLeagueQuickChat.UI.Views;
using Wpf.Ui.Appearance;

namespace RocketLeagueQuickChat.UI.Tests.Views;

/// <summary>The real window and views, laid out but never on screen.</summary>
[Collection(WpfApp.Collection)]
public sealed partial class MainWindowTests
{
    private static readonly ApplicationTheme[] Themes = [ApplicationTheme.Light, ApplicationTheme.Dark, ApplicationTheme.HighContrast];

    public static TheoryData<string, ApplicationTheme> StatesAndThemes =>
        [.. WindowStates.Names.SelectMany(state => Themes.Select(theme => (state, theme)))];

    public static TheoryData<string> States => [.. WindowStates.Names];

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

    /// <summary>They aren't part of the window until they open.</summary>
    [Fact]
    public Task Every_binding_in_the_menus_and_the_Activity_panel_is_found() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("list");
        var shown = Layout.Shown(await Layout.ShowAsync(app)).OfType<FrameworkElement>().ToList();
        var menus = shown.Where(e => e.ContextMenu is not null && e is ListBoxItem or Wpf.Ui.Controls.Button).ToList();
        var panel = shown.OfType<ActivityFooter>().Single().PanelContent;
        using var problems = new WpfProblems();

        foreach (var owner in menus)
        {
            owner.ContextMenu.DataContext = owner.DataContext;
            await Layout.RunAsync(owner.ContextMenu);
            Assert.All(
                owner.ContextMenu.Items.OfType<MenuItem>().Where(item => !item.IsCheckable),
                item => Assert.NotNull(item.Command));
        }

        await Layout.RunAsync(panel);

        Assert.Equal("", string.Join(Environment.NewLine, problems.Found));
        Assert.Contains(menus, e => e is ListBoxItem);
        Assert.Contains(menus, e => e is Wpf.Ui.Controls.Button);
        Assert.Contains("Nothing appears in chat?", Layout.Texts(panel));
    });

    /// <summary>The bar lies over what it scrolls, so that has to leave room for it.</summary>
    [Fact]
    public Task The_scroll_bar_of_the_Activity_panel_covers_no_text() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("list");
        var footer = Layout.Shown(await Layout.ShowAsync(app)).OfType<ActivityFooter>().Single();
        var panel = footer.PanelContent;

        // So low that it scrolls, however little there is to say.
        panel.MaxHeight = 200;
        await Layout.RunAsync(panel);

        var bar = Layout.Shown(panel).OfType<ScrollBar>().Single(b => b.Orientation == Orientation.Vertical);
        var edge = bar.TranslatePoint(default, panel).X;

        Assert.All(
            Layout.Shown((DependencyObject)footer.Scroller.Content).OfType<TextBlock>(),
            text => Assert.InRange(text.TranslatePoint(new Point(text.ActualWidth, 0), panel).X, 0, edge));
    });

    /// <summary>WPF gives a list item without a name whatever its ToString says, and a screen reader reads that.</summary>
    [Theory]
    [MemberData(nameof(States))]
    public Task Nothing_is_called_by_the_name_of_its_type(string state) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);
        var content = await Layout.ShowAsync(app);
        var panel = Layout.Shown(content).OfType<ActivityFooter>().Single().PanelContent;
        await Layout.RunAsync(panel);

        List<string> names = [.. Layout.SpokenNames(content), .. Layout.SpokenNames(panel)];

        Assert.Contains("Add quick chat", names);
        Assert.Contains("Nothing appears in chat?", names);
        Assert.DoesNotContain(names, name => TypeName().IsMatch(name));
    });

    /// <summary>A state whose message never shows would prove nothing above.</summary>
    [Theory]
    [InlineData("list", "Another app is using F14.")]
    [InlineData("adding", "Nothing happening? Another app may be using that key.")]
    [InlineData("not saved", "The disk is full.|F14 is already used by \"Nice shot!\".")]
    [InlineData("nothing typed", "The disk is full.")]
    [InlineData("after a delete", "Deleted \"GG go!\"")]
    public Task Each_state_shows_what_it_is_for(string state, string texts) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);

        var shown = Layout.Texts(await Layout.ShowAsync(app));

        Assert.All(texts.Split('|'), text => Assert.Contains(text, shown));
        if (state == "nothing typed")
        {
            Assert.Contains(app.List.Editor!.MessageProblem!, shown);
        }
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
    [InlineData("editing", "Quick chats|Add quick chat|More|F13, All chat, GG go!, on|No key, All chat, Nice shot!, on|Key: F13|Remove the key|All chat|Team chat|Party chat|Message|Save|Cancel|Delete|Activity")]
    [InlineData("after a delete", "Quick chats|Add quick chat|More|No key, All chat, Nice shot!, on|Undo|Close, and don't undo|Activity")]
    public Task Tab_goes_from_top_to_bottom(string state, string order) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);

        var content = await Layout.ShowAsync(app);

        var stops = Layout.Shown(content)
            .OfType<Control>()
            .Where(c => c is { Focusable: true, IsTabStop: true, IsEnabled: true } && c is not Wpf.Ui.Controls.TitleBarButton)
            .ToList();
        Assert.Equal(order.Split('|'), stops.Select(c => UIElementAutomationPeer.CreatePeerForElement(c)?.GetName()));

        // A number on one of them would put it before all the others, and the list is one stop, however many cards it has.
        Assert.All(stops, c => Assert.Equal(int.MaxValue, c.TabIndex));
        Assert.Equal(KeyboardNavigationMode.Once, KeyboardNavigation.GetTabNavigation(Layout.Shown(content).OfType<ListBox>().Single()));
    });

    [Fact]
    public Task The_master_switch_turns_every_key_off() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("editing");
        var master = Layout.Shown(await Layout.ShowAsync(app)).OfType<ToggleButton>().Single(b => Equals(b.Content, "Quick chats"));
        Assert.True(master.IsChecked);

        master.IsChecked = false;

        Assert.False(app.Status.Enabled.IsOn);
    });

    [Fact]
    public Task Esc_closes_the_editor_but_a_question_on_screen_comes_first() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("editing");
        var window = (MainWindow)Window.GetWindow(await Layout.ShowAsync(app));

        window.Dialogs.Content = "Save changes?";
        Assert.False(TestKeyboard.Down(window, Key.Escape));
        Assert.NotNull(app.List.Editor);

        // Still held after it answered the question.
        window.Dialogs.Content = null;
        Assert.False(TestKeyboard.Down(window, Key.Escape, isRepeat: true));
        Assert.NotNull(app.List.Editor);

        Assert.True(TestKeyboard.Down(window, Key.Escape));
        Assert.Null(app.List.Editor);
    });

    /// <summary>The second one could answer the question that the first one brought up.</summary>
    [Fact]
    public Task Enter_counts_once_however_long_it_is_held() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var window = Window.GetWindow(await Layout.ShowAsync(app));

        Assert.False(TestKeyboard.Down(window, Key.Enter));
        Assert.True(TestKeyboard.Down(window, Key.Enter, isRepeat: true));
        Assert.False(TestKeyboard.Down(window, Key.Right, isRepeat: true));
    });

    /// <summary>A popup's keys go on to the window it belongs to.</summary>
    [Fact]
    public Task The_windows_shortcuts_wait_while_the_Activity_panel_is_open() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        var footer = Layout.Shown(await Layout.ShowAsync(app)).OfType<ActivityFooter>().Single();
        await Layout.RunAsync(footer.PanelContent);

        Assert.True(TestKeyboard.Down(footer.Scroller, Key.N, held: Key.LeftCtrl));

        Assert.Null(app.List.Editor);
        Assert.False(TestKeyboard.Down(footer.Scroller, Key.N));
    });

    [Fact]
    public Task What_was_deleted_is_said() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("after a delete");

        var text = Layout.Shown(await Layout.ShowAsync(app)).OfType<TextBlock>().Single(t => t.Text == app.Undo.Text);

        Assert.Equal(app.Undo.Text, Announce.GetText(text));
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(text));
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

    /// <summary>"RocketLeagueQuickChat.Presentation.…" of a class, and "DisclosureSection { Heading = …" of a record.</summary>
    [GeneratedRegex(@"RocketLeagueQuickChat\.|System\.| \{ \w+ = ")]
    private static partial Regex TypeName();
}
