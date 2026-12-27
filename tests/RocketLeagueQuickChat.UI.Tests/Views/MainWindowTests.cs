using System.ComponentModel;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Shell;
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
    public Task Each_item_in_the_menu_does_what_it_says() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("empty");
        var buttons = Layout.Shown(await Layout.ShowAsync(app)).OfType<Wpf.Ui.Controls.Button>().ToList();
        var menu = buttons.Single(b => AutomationProperties.GetName(b) == "More").ContextMenu;
        menu.DataContext = app.Shell;
        await Layout.RunAsync(menu);

        Assert.Equal(
            new Dictionary<string, ICommand>
            {
                ["_Import…"] = app.Exchange.ImportCommand,
                ["_Export…"] = app.Exchange.ExportCommand,
                ["_Add examples"] = app.Shell.AddExamplesCommand,
                ["E_xit RL Quick Chat"] = app.Shell.ExitCommand,
            },
            menu.Items.OfType<MenuItem>().Where(item => !item.IsCheckable).ToDictionary(item => (string)item.Header, item => item.Command));
        Assert.Same(app.Shell.AddExamplesCommand, buttons.Single(b => Equals(b.Content, "Start with a few examples")).Command);
    });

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

        Assert.Contains(app.Shell.Page == ShellPage.Settings ? "What it does" : "Add quick chat", names);
        Assert.Contains("Nothing appears in chat?", names);
        Assert.DoesNotContain(names, name => TypeName().IsMatch(name));
    });

    /// <summary>A state whose message never shows would prove nothing above.</summary>
    [Theory]
    [InlineData("first run", "Finish setup|Your keys work once you've accepted the notice.")]
    [InlineData("empty", "Your first quick chat|F1 types \"Problem.\" in All chat. F2 types \"Oops, quick chat!\" in All chat. F3 types \"Kobe!\" in All chat. F4 types \"This is Fortnite!\" in All chat. F5 types \"Spanish!\" in Team chat.")]
    [InlineData("list", "Another app is using F14.|Your keys type in any app but this one: the chat key first, then the message, then Enter.")]
    [InlineData("adding", "Nothing happening? Another app may be using that key.")]
    [InlineData("not saved", "The disk is full.|F14 is already used by \"Nice shot!\".")]
    [InlineData("nothing typed", "The disk is full.")]
    [InlineData("after a delete", "Deleted \"GG go!\"")]
    [InlineData("no Party key", "Party chat has no key yet, so this quick chat won't type.")]
    [InlineData("settings", "Version 1.2.3|Party messages aren't typed until you set it.|Program: RocketLeague.exe|Recognized as Rocket League|What it doesn't do")]
    [InlineData("settings with problems", "Your keys type in any app but this one: the chat key first, then the message, then Enter.|Windows has it turned off under Startup apps. Turn it on there.|The quick chat \"GG go!\" uses F13. Give it a different key first.|Wait for chat to open: use 0 to 1000 ms.|Pause in long messages: use 0 to 1000 ms.|A program name ends in .exe, such as RocketLeague.exe.|Use up to 256 characters of the window's title.|Not recognized as Rocket League")]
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

    [Theory]
    [MemberData(nameof(States))]
    public Task Nothing_lies_over_anything_else_in_the_smallest_window(string state) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);
        var content = await Layout.ShowAsync(app);
        var window = Window.GetWindow(content);
        await Layout.RunAsync(content, new Size(window.MinWidth, window.MinHeight));

        var places = Layout.Shown(content)
            .Where(c => c is ButtonBase { TemplatedParent: not ScrollBar } or TextBox or ListBoxItem)
            .Cast<FrameworkElement>()
            .Select(c => (Control: c, Place: Layout.Place(c, content)))
            .Where(c => c.Place is { IsEmpty: false, Width: > 0, Height: > 0 })
            .ToList();

        var overlaps = places.SelectMany((a, i) => places.Skip(i + 1)
            .Where(b => !a.Control.IsAncestorOf(b.Control) && Rect.Intersect(a.Place, b.Place) is { IsEmpty: false, Width: > 1, Height: > 1 })
            .Select(b => $"{a.Control} {a.Place} and {b.Control} {b.Place}"));
        Assert.Empty(overlaps);
        Assert.All(places, c => Assert.True(new Rect(0, 0, window.MinWidth, window.MinHeight).Contains(c.Place), $"{c.Control} {c.Place}"));
    });

    /// <summary>
    /// Texts too, and in a window as tall as the page: what is scrolled out of sight counts as nowhere, and most of this page is.
    /// </summary>
    [Theory]
    [InlineData("settings")]
    [InlineData("settings with problems")]
    public Task Nothing_on_the_settings_page_lies_over_a_control_or_a_text(string state) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);
        var content = await Layout.ShowAsync(app);
        var size = new Size(Window.GetWindow(content).MinWidth, 4000);
        await Layout.RunAsync(content, size);
        var page = Layout.Shown(content).OfType<SettingsPage>().Single();
        var controls = Layout.Shown(page).Where(c => c is ButtonBase { TemplatedParent: not ScrollBar and not Expander } or TextBox).ToList();
        var texts = Layout.Shown(page).OfType<TextBlock>().Where(t => t.Text.Length > 0 && !controls.Any(c => c.IsAncestorOf(t)));
        var all = controls.Concat(texts).Cast<FrameworkElement>().ToList();
        Assert.True(Layout.Place(all[^1], content).Bottom < size.Height);

        // What was folded away slides into its place.
        for (var patience = 100; patience > 0 && Overlaps().Any(); patience--)
        {
            await Task.Delay(50);
        }

        Assert.Empty(Overlaps());

        IEnumerable<string> Overlaps()
        {
            var places = all.ConvertAll(c => Layout.Place(c, content));
            return from a in Enumerable.Range(0, all.Count)
                   from b in Enumerable.Range(a + 1, all.Count - a - 1)
                   where !all[a].IsAncestorOf(all[b]) && !all[b].IsAncestorOf(all[a])
                   where Rect.Intersect(places[a], places[b]) is { IsEmpty: false, Width: > 1, Height: > 1 }
                   select $"{all[a]} {places[a]} and {all[b]} {places[b]}";
        }
    });

    /// <summary>Buttons on this page can fail too, and that is where it says so.</summary>
    [Fact]
    public Task A_message_shows_on_the_settings_page_too() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");
        app.Notice.ShowProblem("Windows couldn't open the folder.");

        Assert.Contains("Windows couldn't open the folder.", Layout.Texts(await Layout.ShowAsync(app)));
    });

    /// <summary>The order things are written in is the order Tab goes through them.</summary>
    [Theory]
    [InlineData("editing", "Quick chats on|Quick chats|Settings|Add quick chat|More|F13, All chat, GG go!, on|No key, All chat, Nice shot!, on|Key: F13|Remove the key|All chat|Team chat|Party chat|Message|Save|Cancel|Delete|Activity")]
    [InlineData("empty", "Quick chats on|Quick chats|Settings|Add quick chat|More|Start with a few examples|Activity")]
    [InlineData("after a delete", "Quick chats on|Quick chats|Settings|Add quick chat|More|No key, All chat, Nice shot!, on|Undo|Close, and don't undo|Activity")]
    [InlineData("settings", "Quick chats on|Quick chats|Settings|More|Start with Windows|Theme: System|Theme: Light|Theme: Dark|All chat key: T|Reset All chat key|Team chat key: Y|Reset Team chat key|Party chat key: No key|Reset Party chat key|Listen in every app|Wait for chat to open, in milliseconds|Pause in long messages, in milliseconds|Fast typing|Reset typing|Game detection|Program name|Window title starts with|Use this window|Reset game detection|Import…|Export…|Open data folder|Open log folder|Check now|Check automatically|GitHub|License|Third-party notices|What this app does and doesn't do|Activity")]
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
        Assert.All(
            Layout.Shown(content).OfType<ListBox>(),
            list => Assert.Equal(KeyboardNavigationMode.Once, KeyboardNavigation.GetTabNavigation(list)));
    });

    [Fact]
    public Task The_master_switch_turns_every_key_off() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("editing");
        var master = Layout.Shown(await Layout.ShowAsync(app)).OfType<Wpf.Ui.Controls.ToggleSwitch>().Single(b => Equals(b.Content, "Quick chats"));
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

    /// <summary>The question is about the editor, so it has to be on screen. What Windows calls when the player closes the window.</summary>
    [Fact]
    public Task Closing_from_the_settings_asks_beside_the_unsaved_changes() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("editing");
        var window = (MainWindow)Window.GetWindow(await Layout.ShowAsync(app));
        app.List.Editor!.Message = "Something else";
        app.Shell.ShowSettingsCommand.Execute(null);
        app.Dialogs.Answer = SaveChoice.Cancel;
        using var theme = new AppTheme(() => false);
        using var tray = new TrayIcon(theme, app.Ui, NullLogger<TrayIcon>.Instance);
        using var host = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).Build();
        var shell = new AppShell(() => window, new WpfDialogService(() => window), theme, tray, host, app.Updates, NullLogger<AppShell>.Instance);
        var closing = new CancelEventArgs();

        _ = typeof(AppShell)
            .GetMethod("OnWindowClosing", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(shell, [window, closing]);

        Assert.True(closing.Cancel);
        await Layout.UntilAsync(() => app.Dialogs.AskedCount == 1);
        Assert.Equal(ShellPage.QuickChats, app.Shell.Page);
    });

    /// <summary>
    /// Before the notice is accepted, and when the player chooses "Exit now". The host never finishes stopping here, because the
    /// last step ends the app that all these tests share.
    /// </summary>
    [Theory]
    [InlineData("first run")]
    [InlineData("list")]
    public Task Closing_can_end_the_app(string state) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);
        app.Dialogs.CloseNotice = () => Task.FromResult(true);
        var window = (MainWindow)Window.GetWindow(await Layout.ShowAsync(app));
        using var theme = new AppTheme(() => false);
        using var tray = new TrayIcon(theme, app.Ui, NullLogger<TrayIcon>.Instance);
        using var host = new StoppingHost();
        var shell = new AppShell(() => window, new WpfDialogService(() => window), theme, tray, host, app.Updates, NullLogger<AppShell>.Instance);

        _ = typeof(AppShell)
            .GetMethod("OnWindowClosing", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(shell, [window, new CancelEventArgs()]);

        await host.IsStopping.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    });

    /// <summary>WPF leaves the keyboard on the window when what had it goes away, and nobody can see it there.</summary>
    [Theory]
    [InlineData("settings", "Settings")]
    [InlineData("after a delete", "Add quick chat")]
    public Task When_what_had_the_keyboard_is_gone_the_page_takes_it(string state, string name) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);
        var window = Window.GetWindow(await Layout.ShowAsync(app));
        var gone = new Button { Visibility = Visibility.Collapsed };

        window.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, gone, window) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });

        var focused = Assert.IsType<UIElement>(FocusManager.GetFocusedElement(window), exactMatch: false);
        Assert.Equal(name, UIElementAutomationPeer.CreatePeerForElement(focused).GetName());
    });

    [Fact]
    public Task Each_tab_and_its_shortcut_lead_to_its_page() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("editing");
        var content = await Layout.ShowAsync(app);
        var window = Window.GetWindow(content);
        Assert.True(Tab("Quick chats").IsChecked);

        Tab("Settings").IsChecked = true;
        await ExpectAsync(ShellPage.Settings);

        Tab("Quick chats").IsChecked = true;
        await ExpectAsync(ShellPage.QuickChats);

        Press(Key.D2);
        await ExpectAsync(ShellPage.Settings);
        Assert.True(Tab("Settings").IsChecked);

        Press(Key.D1);
        await ExpectAsync(ShellPage.QuickChats);
        Assert.True(Tab("Quick chats").IsChecked);

        Assert.Same(app.Shell.AddCommand, Shortcut(Key.N).Command);
        Assert.Same(app.Shell.SaveCommand, Shortcut(Key.S).Command);

        // A shortcut asks the real keyboard whether Ctrl is down, so it can't be pressed here.
        void Press(Key key) => Shortcut(key).Command.Execute(null);

        KeyBinding Shortcut(Key key) =>
            window.InputBindings.OfType<KeyBinding>().Single(b => b.Key == key && b.Modifiers == ModifierKeys.Control);

        RadioButton Tab(string name) => Layout.Shown(content).OfType<RadioButton>().Single(t => Equals(t.Content, name));

        async Task ExpectAsync(ShellPage page)
        {
            await Layout.RunAsync(content);
            Assert.Equal(page, app.Shell.Page);
            var shown = Layout.Shown(content).ToList();
            Assert.Equal(page == ShellPage.Settings, shown.OfType<SettingsPage>().Any());
            Assert.Equal(page == ShellPage.QuickChats, shown.OfType<QuickChatList>().Any());
            Assert.Equal(page == ShellPage.QuickChats, shown.OfType<QuickChatEditor>().Any());
            Assert.Equal(page == ShellPage.QuickChats, shown.OfType<ButtonBase>().Any(b => Equals(b.Content, "Add quick chat")));
        }
    });

    /// <summary>A new view would lose the place of the caret, and start recording a key again for a new quick chat.</summary>
    [Fact]
    public Task The_open_editor_is_the_same_one_after_a_look_at_the_settings() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("editing");
        var content = await Layout.ShowAsync(app);
        var window = Window.GetWindow(content);
        var editor = Layout.Shown(content).OfType<QuickChatEditor>().Single();

        app.Shell.ShowSettingsCommand.Execute(null);
        await Layout.RunAsync(content);

        // It isn't on screen, so Esc doesn't mean it.
        Assert.False(TestKeyboard.Down(window, Key.Escape));
        Assert.NotNull(app.List.Editor);

        app.Shell.ShowQuickChatsCommand.Execute(null);
        await Layout.RunAsync(content);
        Assert.Same(editor, Layout.Shown(content).OfType<QuickChatEditor>().Single());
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
