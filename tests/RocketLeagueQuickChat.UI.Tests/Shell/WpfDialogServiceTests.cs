using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Exchange;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Tests.Support;
using RocketLeagueQuickChat.UI.Views;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

/// <summary>
/// The real questions in the real window, laid out but never on screen. Windows' own file dialogs aren't here: they would
/// appear.
/// </summary>
[Collection(WpfApp.Collection)]
public sealed class WpfDialogServiceTests
{
    private const string Question = "Replace your 12 quick chats with 8 from this file? This can't be undone.";

    private static readonly ApplicationTheme[] Themes = [ApplicationTheme.Light, ApplicationTheme.Dark, ApplicationTheme.HighContrast];

    private static readonly Dictionary<string, Func<Stage, Task>> All = new(StringComparer.Ordinal)
    {
        ["save"] = stage => stage.Dialogs.AskToSaveAsync(),
        ["first run"] = stage => stage.App.FirstRun.ShowAsync(),
        ["close notice"] = stage => stage.Dialogs.ShowCloseNoticeAsync(),
        ["import"] = async stage => await stage.Dialogs.AskToImportAsync(await ImportAsync(stage.App, "new taken bad")),
        ["import many problems"] = async stage => await stage.Dialogs.AskToImportAsync(await ImportAsync(stage.App, $"new{string.Concat(Enumerable.Repeat(" taken bad", 90))}")),
        ["import nothing usable"] = async stage => await stage.Dialogs.AskToImportAsync(await ImportAsync(stage.App, "bad bad")),
        ["replace"] = stage => stage.Dialogs.AskToReplaceAsync($"Exported 12 quick chats to mine.json.\n\n{Question}"),
    };

    public static TheoryData<string> Names => [.. All.Keys];

    public static TheoryData<string, ApplicationTheme> NamesAndThemes =>
        [.. All.Keys.SelectMany(name => Themes.Select(theme => (name, theme)))];

    // What every one of them has to be

    [Theory]
    [MemberData(nameof(NamesAndThemes))]
    public Task Every_binding_and_resource_is_found(string name, ApplicationTheme theme) => WpfApp.RunAsync(async () =>
    {
        WpfApp.Use(theme);
        using var stage = await Stage.StartAsync();
        using var problems = new WpfProblems();

        _ = await stage.ShowAsync(All[name]);

        Assert.Equal("", string.Join(Environment.NewLine, problems.Found));
    });

    /// <summary>What can be pressed has a name, and nothing is called by the name of its type.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public Task Everything_has_a_name(string name) => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();

        var dialog = await stage.ShowAsync(All[name]);

        var controls = Controls(dialog);
        Assert.NotEmpty(controls);
        Assert.All(controls, c => Assert.NotEqual("", UIElementAutomationPeer.CreatePeerForElement(c).GetName()));
        Assert.DoesNotContain(Layout.SpokenNames(dialog), spoken => spoken.Contains("RocketLeagueQuickChat.", StringComparison.Ordinal));
    });

    /// <summary>The title is all a screen reader says by itself. The player has to hear what they're agreeing to.</summary>
    [Theory]
    [InlineData("save", "This quick chat has changes that aren't saved.")]
    [InlineData("close notice", "keeps running in the tray")]
    [InlineData("import", "chats.json has 3 quick chats.")]
    [InlineData("import nothing usable", "None of them can be used.")]
    [InlineData("replace", Question)]
    public Task What_it_asks_is_said(string name, string text) => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();

        var dialog = await stage.ShowAsync(All[name]);

        var said = Layout.Shown(dialog).Select(Announce.GetText).Where(t => !string.IsNullOrEmpty(t));
        Assert.Contains(said, t => t!.Contains(text, StringComparison.Ordinal));
        Assert.Contains(Layout.Texts(dialog), t => t.Contains(text, StringComparison.Ordinal));
    });

    [Theory]
    [MemberData(nameof(Names))]
    public Task It_fits_into_the_smallest_window(string name) => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var size = new Size(stage.Window.MinWidth, stage.Window.MinHeight);

        var dialog = await stage.ShowAsync(All[name], size);

        // What scrolls may go on below what can be seen, but only there.
        var places = Controls(dialog).ConvertAll(c => (Control: c, Place: Layout.Place(c, stage.Content)));
        Assert.All(places, c => Assert.True(new Rect(size).Contains(c.Place), $"{c.Control} {c.Place}"));
        Assert.All(places, c => Assert.True(c.Place is { Width: > 1, Height: > 1 }, $"{c.Control} {c.Place}"));
        var overlaps = places.SelectMany((a, i) => places.Skip(i + 1)
            .Where(b => Rect.Intersect(a.Place, b.Place) is { IsEmpty: false, Width: > 1, Height: > 1 })
            .Select(b => $"{a.Control} {a.Place} and {b.Control} {b.Place}"));
        Assert.Empty(overlaps);
    });

    /// <summary>The bar lies over what it scrolls, so that has to leave room for it.</summary>
    [Theory]
    [InlineData("first run")]
    [InlineData("import many problems")]
    public Task Its_scroll_bar_covers_no_text(string name) => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var dialog = await stage.ShowAsync(All[name], new Size(stage.Window.MinWidth, stage.Window.MinHeight));
        var scroller = Scroller(dialog);
        Assert.True(scroller.ScrollableHeight > 0);

        var bar = Layout.Shown(scroller).OfType<ScrollBar>().Single(b => b.Orientation == Orientation.Vertical);
        var edge = bar.TranslatePoint(default, scroller).X;

        Assert.All(
            Layout.Shown((DependencyObject)scroller.Content).OfType<System.Windows.Controls.TextBlock>(),
            text => Assert.InRange(text.TranslatePoint(new Point(text.ActualWidth, 0), scroller).X, 0, edge));
    });

    // What each button means

    [Theory]
    [InlineData("Save", SaveChoice.Save)]
    [InlineData("Don't save", SaveChoice.Discard)]
    [InlineData("Cancel", SaveChoice.Cancel)]
    public Task Unsaved_changes(string button, SaveChoice expected) =>
        AnswerAsync(dialogs => dialogs.AskToSaveAsync(), button, expected);

    [Theory]
    [InlineData("OK", false)]
    [InlineData("Exit now", true)]
    public Task Closing_the_window(string button, bool expected) =>
        AnswerAsync(dialogs => dialogs.ShowCloseNoticeAsync(), button, expected);

    [Theory]
    [InlineData("Export mine first…", ReplaceChoice.ExportFirst)]
    [InlineData("Replace", ReplaceChoice.Replace)]
    [InlineData("Cancel", ReplaceChoice.Cancel)]
    public Task Replacing(string button, ReplaceChoice expected) =>
        AnswerAsync(dialogs => dialogs.AskToReplaceAsync(Question), button, expected);

    /// <summary>Enter presses the button that stands out, and that one must not delete anything.</summary>
    [Fact]
    public Task Enter_never_replaces() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();

        var dialog = await stage.ShowAsync(All["replace"]);

        Assert.Equal("Export mine first…", Buttons(dialog).Single(b => b.IsDefault).Content);
        Assert.Equal("Cancel", Buttons(dialog).Single(b => b.IsCancel).Content);
    });

    /// <summary>It shows up in the middle of closing the window. Neither key may end the app by accident.</summary>
    [Fact]
    public Task Neither_Enter_nor_Esc_exits_the_app() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();

        var dialog = await stage.ShowAsync(All["close notice"]);

        Assert.Equal("OK", Buttons(dialog).Single(b => b.IsDefault).Content);
        Assert.Equal("OK", Buttons(dialog).Single(b => b.IsCancel).Content);
    });

    [Theory]
    [InlineData("Import", true)]
    [InlineData("Cancel", false)]
    public Task Importing(string button, bool expected) => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var import = await ImportAsync(stage.App, "new taken bad");
        var answer = stage.Dialogs.AskToImportAsync(import);
        var dialog = await stage.LookAsync();

        Press(dialog, button);

        Assert.Equal(expected, await answer);
    });

    [Fact]
    public Task The_import_follows_the_choice() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var import = await ImportAsync(stage.App, "new taken bad");
        _ = stage.Dialogs.AskToImportAsync(import);
        var dialog = await stage.LookAsync();
        var choices = Layout.Shown(dialog).OfType<RadioButton>().ToList();
        Assert.Equal(
            ["Add to yours. Adds 2.", "Replace yours. Deletes your quick chat, then adds 2."],
            choices.Select(c => UIElementAutomationPeer.CreatePeerForElement(c).GetName()));
        Assert.Equal([true, false], choices.Select(c => c.IsChecked));
        Assert.Contains("1 comes in without its key", Layout.Texts(dialog));
        Assert.Contains("F13 is already used by \"GG\".", Layout.Texts(dialog));

        choices[1].IsChecked = true;
        _ = await stage.LookAsync();

        Assert.Equal(ImportMode.Replace, import.Mode);
        Assert.DoesNotContain("1 comes in without its key", Layout.Texts(dialog));
        Assert.Contains("Its chat must be all, team or party.", Layout.Texts(dialog));
    });

    /// <summary>The choices would move away from the mouse, and the buttons too.</summary>
    [Theory]
    [InlineData("new taken bad")]
    [InlineData("new taken taken taken taken")]
    public Task Nothing_moves_when_the_player_chooses(string file) => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var import = await ImportAsync(stage.App, file);
        _ = stage.Dialogs.AskToImportAsync(import);
        var before = Places(await stage.LookAsync());

        import.Mode = ImportMode.Replace;
        var replacing = Places(await stage.LookAsync());
        import.Mode = ImportMode.Add;

        Assert.Equal(before, replacing);
        Assert.Equal(before, Places(await stage.LookAsync()));

        List<Rect> Places(ContentDialog dialog) =>
            [.. Layout.Shown(dialog).Where(c => c is RadioButton or System.Windows.Controls.Button { TemplatedParent: not ScrollBar })
                .Select(c => Layout.Place((FrameworkElement)c, stage.Content))];
    });

    [Fact]
    public Task A_file_with_nothing_usable_offers_no_import() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();

        var dialog = await stage.ShowAsync(All["import nothing usable"]);

        Assert.Equal(["Close"], Buttons(dialog).Select(b => b.Content));
        Assert.Empty(Layout.Shown(dialog).OfType<RadioButton>());
        Assert.Equal("2 can't come in", UIElementAutomationPeer.CreatePeerForElement(Scroller(dialog)).GetName());
    });

    // The first-run notice

    [Fact]
    public Task Continue_waits_for_the_tick() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var answer = stage.Dialogs.ShowFirstRunAsync(stage.App.FirstRun);
        var dialog = await stage.LookAsync();

        Press(dialog, "Continue");
        _ = await stage.LookAsync();
        Assert.False(answer.IsCompleted);
        Assert.Contains(FirstRunNoticeViewModel.NotTickedMessage, Layout.Texts(dialog));

        var understood = Layout.Shown(dialog).OfType<CheckBox>().Single(box => Equals(box.Content, "I understand"));
        Assert.Same(understood, FocusManager.GetFocusedElement(stage.Window));
        understood.IsChecked = true;
        Press(dialog, "Continue");

        Assert.True(await answer);
        Assert.Equal(Disclosure.CurrentVersion, stage.App.SettingsRepository.Stored.DisclosureAcceptedVersion);
        Assert.Null(stage.Window.Dialogs.Content);
    });

    [Fact]
    public Task Leaving_the_notice_accepts_nothing() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var answer = stage.Dialogs.ShowFirstRunAsync(stage.App.FirstRun);
        var dialog = await stage.LookAsync();
        stage.App.FirstRun.IsUnderstood = true;

        Press(dialog, "Exit");

        Assert.False(await answer);
        Assert.Equal(0, stage.App.SettingsRepository.Stored.DisclosureAcceptedVersion);
    });

    /// <summary>
    /// The text comes first, for the arrow keys and for a screen reader. A dialog that started at the tick would have scrolled
    /// past it.
    /// </summary>
    [Fact]
    public Task The_text_gets_the_keyboard_first() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();

        var dialog = await stage.ShowAsync(All["first run"]);

        var first = Layout.Shown((FirstRunNotice)dialog.Content).OfType<Control>().First(c => c is { Focusable: true, IsTabStop: true });
        Assert.Same(Scroller(dialog), first);
        Assert.Equal(stage.App.FirstRun.SpokenText, UIElementAutomationPeer.CreatePeerForElement(first).GetName());
        Assert.All(DisclosureText.Sections.SelectMany(s => s.Points), point => Assert.Contains(point, Layout.Texts(dialog)));
    });

    /// <summary>Neither is ticked for the player.</summary>
    [Fact]
    public Task The_notice_offers_to_start_with_Windows() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();

        var boxes = Layout.Shown(await stage.ShowAsync(All["first run"])).OfType<CheckBox>().ToList();

        Assert.Equal(["I understand", "Start with Windows (runs in the tray)"], boxes.Select(b => b.Content));
        Assert.All(boxes, b => Assert.False(b.IsChecked));
        boxes[1].IsChecked = true;
        Assert.True(stage.App.FirstRun.StartsWithWindows);
    });

    // The end

    /// <summary>The window is gone by then, so nobody could answer. An import that went on would write while the app stops.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public Task Once_the_app_is_ending_nothing_is_asked(string name) => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var answer = All[name](stage);
        _ = await stage.LookAsync();
        Assert.False(answer.IsCompleted);

        stage.Dialogs.End();
        await answer;
        Assert.Null(stage.Window.Dialogs.Content);

        await All[name](stage);
        Assert.Null(stage.Window.Dialogs.Content);
        Assert.Equal(0, stage.App.SettingsRepository.Stored.DisclosureAcceptedVersion);
    });

    /// <summary>The player's answer and the end at the same moment: the answer came too late.</summary>
    [Fact]
    public Task An_answer_given_at_the_end_does_not_count() => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var answer = stage.Dialogs.AskToReplaceAsync(Question);
        var dialog = await stage.LookAsync();

        Press(dialog, "Replace");
        stage.Dialogs.End();

        Assert.Equal(ReplaceChoice.Cancel, await answer);
    });

    private static Task AnswerAsync<T>(Func<WpfDialogService, Task<T>> ask, string button, T expected) => WpfApp.RunAsync(async () =>
    {
        using var stage = await Stage.StartAsync();
        var answer = ask(stage.Dialogs);
        var dialog = await stage.LookAsync();

        Press(dialog, button);

        Assert.Equal(expected, await answer);
        Assert.Null(stage.Window.Dialogs.Content);
    });

    /// <summary>Everything the keyboard can reach.</summary>
    private static List<FrameworkElement> Controls(ContentDialog dialog) =>
        [.. Layout.Shown(dialog).Where(c => c is ButtonBase { TemplatedParent: not ScrollBar } or ScrollViewer { IsTabStop: true }).Cast<FrameworkElement>()];

    private static IEnumerable<System.Windows.Controls.Button> Buttons(ContentDialog dialog) =>
        Layout.Shown(dialog).OfType<System.Windows.Controls.Button>();

    /// <summary>The one of ours. The dialog has another around everything.</summary>
    private static ScrollViewer Scroller(ContentDialog dialog) =>
        Layout.Shown((DependencyObject)dialog.Content).OfType<ScrollViewer>().Single();

    /// <summary>What a click does. A real one needs a window on screen.</summary>
    private static void Press(ContentDialog dialog, string text)
    {
        var button = Buttons(dialog).Single(b => Equals(b.Content, text));
        button.Command.Execute(button.CommandParameter);
    }

    /// <summary>What the dialog gets for a file with these items, when the player has one quick chat with F13.</summary>
    private static async Task<ImportViewModel> ImportAsync(Harness app, string file)
    {
        app.Files.Document = new ExchangeDocument(1, null, [.. file.Split(' ').Select((item, i) => item switch
        {
            "taken" => new ExchangeItem($"Thanks {i}", "all", "F13", true),
            "bad" => new ExchangeItem($"Sorry {i}", "global", null, true),
            _ => new ExchangeItem("What a save!", "team", "F15", true),
        })]);
        app.Dialogs.ImportFile = () => Task.FromResult<string?>(@"C:\Files\chats.json");
        ImportViewModel? shown = null;
        app.Dialogs.Import = import =>
        {
            shown = import;
            return Task.FromResult(false);
        };
        await app.Exchange.ImportCommand.ExecuteAsync(null);
        return shown!;
    }

    /// <summary>The window, and the real questions over it.</summary>
    private sealed class Stage : IDisposable
    {
        private Size size = new(960, 600);

        private Stage(Harness app, FrameworkElement content)
        {
            App = app;
            Content = content;
            Window = (MainWindow)System.Windows.Window.GetWindow(content);
            Dialogs = new WpfDialogService(() => Window);
            app.Dialogs.FirstRun = Dialogs.ShowFirstRunAsync;
        }

        public Harness App { get; }

        public FrameworkElement Content { get; }

        public MainWindow Window { get; }

        public WpfDialogService Dialogs { get; }

        public static async Task<Stage> StartAsync()
        {
            var app = await Harness.StartAsync(TestChats.Settings with { DisclosureAcceptedVersion = 0 }, TestChats.Chat("GG", TestChats.F13));
            return new Stage(app, await Layout.ShowAsync(app));
        }

        public async Task<ContentDialog> ShowAsync(Func<Stage, Task> ask, Size? into = null)
        {
            size = into ?? size;
            _ = ask(this);
            return await LookAsync();
        }

        /// <summary>The question on screen, laid out as it is now.</summary>
        public async Task<ContentDialog> LookAsync()
        {
            await Layout.UntilAsync(() => Window.Dialogs.Content is ContentDialog);
            await Layout.RunAsync(Content, size);
            return (ContentDialog)Window.Dialogs.Content;
        }

        public void Dispose()
        {
            Dialogs.End();
            App.Dispose();
        }
    }
}
