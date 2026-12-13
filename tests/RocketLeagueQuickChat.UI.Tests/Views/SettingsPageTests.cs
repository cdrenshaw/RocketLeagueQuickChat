using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Tests.Support;
using RocketLeagueQuickChat.UI.Views;

namespace RocketLeagueQuickChat.UI.Tests.Views;

/// <summary>The page's controls do what they say: two of them mixed up would look right and bind without an error.</summary>
[Collection(WpfApp.Collection)]
public sealed class SettingsPageTests
{
    [Theory]
    [InlineData("System", Theme.System)]
    [InlineData("Light", Theme.Light)]
    [InlineData("Dark", Theme.Dark)]
    public Task Each_theme_is_its_own_choice(string content, Theme theme) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");
        app.Page.General.ThemeChoice.Value = theme == Theme.Light ? Theme.Dark : Theme.Light;
        var choices = (await ShownAsync(app)).OfType<RadioButton>().ToList();
        Assert.Equal(3, choices.Count);

        var choice = choices.Single(c => Equals(c.Content, content));
        Assert.Equal($"Theme: {content}", AutomationProperties.GetName(choice));
        Assert.False(choice.IsChecked);
        choice.IsChecked = true;

        Assert.Equal(theme, app.Page.General.ThemeChoice.Value);
        Assert.Same(choice, Assert.Single(choices, c => c.IsChecked == true));
    });

    [Fact]
    public Task Each_switch_is_its_own_setting() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");
        var switches = (await ShownAsync(app)).OfType<Wpf.Ui.Controls.ToggleSwitch>().ToDictionary(AutomationProperties.GetName);
        (string Name, SwitchViewModel Setting)[] expected =
        [
            ("Start with Windows", app.Page.General.StartWithWindows),
            ("Listen in every app", app.Page.ListensEverywhere),
            ("Fast typing", app.Page.Typing.FastTyping),
            ("Check automatically", app.Page.Updates.ChecksAutomatically),
        ];
        Assert.Equal(expected.Select(e => e.Name), switches.Keys);

        foreach (var (name, setting) in expected)
        {
            Assert.Equal(setting.IsOn, switches[name].IsChecked);

            switches[name].IsChecked = !setting.IsOn;

            Assert.Equal(setting.IsOn, switches[name].IsChecked);
        }

        Assert.Equal([true, true, false, false], expected.Select(e => e.Setting.IsOn));
    });

    [Fact]
    public Task Each_button_has_its_own_command() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings with problems");
        var page = app.Page;
        var buttons = (await ShownAsync(app)).OfType<Wpf.Ui.Controls.Button>()
            .ToDictionary(b => UIElementAutomationPeer.CreatePeerForElement(b).GetName(), b => b.Command);

        Assert.Equal(
            new Dictionary<string, ICommand>
            {
                ["Open Startup apps"] = page.General.OpenStartupAppsCommand,
                ["Reset All chat key"] = page.ChatKeys.Keys[0].ResetCommand,
                ["Reset Team chat key"] = page.ChatKeys.Keys[1].ResetCommand,
                ["Reset Party chat key"] = page.ChatKeys.Keys[2].ResetCommand,
                ["Reset typing"] = page.Typing.ResetCommand,
                ["Use this window"] = page.GameDetection.UseLastWindowCommand,
                ["Reset game detection"] = page.GameDetection.ResetCommand,
                ["Import…"] = app.Exchange.ImportCommand,
                ["Export…"] = app.Exchange.ExportCommand,
                ["Open data folder"] = page.About.OpenDataFolderCommand,
                ["Open log folder"] = page.About.OpenLogsFolderCommand,
                ["Check now"] = page.Updates.CheckNowCommand,
                ["GitHub"] = page.About.OpenRepositoryCommand,
                ["License"] = page.About.OpenLicenseCommand,
                ["Third-party notices"] = page.About.OpenNoticesCommand,
            },
            buttons);
    });

    [Fact]
    public Task Each_box_is_its_own_setting() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");
        var page = app.Page;

        var boxes = (await ShownAsync(app)).OfType<SettingBox>().ToDictionary(AutomationProperties.GetName, b => b.DataContext);

        Assert.Equal(
            new Dictionary<string, object>
            {
                ["Wait for chat to open, in milliseconds"] = page.Typing.ChatOpenWait,
                ["Pause in long messages, in milliseconds"] = page.Typing.BatchPause,
                ["Program name"] = page.GameDetection.ProcessName,
                ["Window title starts with"] = page.GameDetection.TitlePrefix,
            },
            boxes);
        Assert.All((await ShownAsync(app)).OfType<SettingBox>(), b => Assert.False(b.ClearButtonEnabled || SpellCheck.GetIsEnabled(b)));
    });

    /// <summary>What a setting is for stands under its name, and a screen reader says it after the control's name.</summary>
    [Fact]
    public Task Each_caption_is_shown_and_said() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");

        var cards = (await ShownAsync(app)).OfType<SettingCard>().Where(c => !string.IsNullOrEmpty(c.Caption)).ToList();

        Assert.Equal(
            ["Start with Windows", "Theme", "Listen in every app", "Wait for chat to open", "Pause in long messages", "Fast typing", "Window title starts with", "Import and export", "Folders", "Check automatically"],
            cards.Select(c => c.Title));
        Assert.All(cards, card =>
        {
            Assert.Contains(card.Caption!, Layout.Texts(card));
            var controls = Layout.Shown(card).Where(c => c is ButtonBase or SettingBox).ToList();
            Assert.NotEmpty(controls);
            Assert.All(controls, c => Assert.Equal(card.Caption, AutomationProperties.GetHelpText(c)));
        });
    });

    [Fact]
    public Task It_says_what_the_game_needs_and_who_made_the_app() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");

        var texts = (await ShownAsync(app)).OfType<TextBlock>().Select(t => t.Text).ToList();

        Assert.Contains("In Rocket League's chat settings, Match Chat must allow at least friends and teammates.", texts);
        Assert.Contains("These must be the keys that open each chat in the game. You'll find them in Rocket League's settings, under Controls.", texts);
        Assert.Contains("Unofficial. Not affiliated with Psyonix or Epic Games.", texts);
    });

    [Fact]
    public Task What_few_players_need_is_folded_away() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");

        var folds = Layout.Shown(await Layout.ShowAsync(app, opensFolds: false)).OfType<Expander>().ToList();

        Assert.Equal(["Game detection", "What this app does and doesn't do"], folds.Select(f => f.Header));
        Assert.All(folds, f => Assert.False(f.IsExpanded));
    });

    [Fact]
    public Task Without_a_last_window_there_is_only_the_hint() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Shell.ShowSettingsCommand.Execute(null);

        var shown = await ShownAsync(app);

        var texts = shown.OfType<TextBlock>().Select(t => t.Text).ToList();
        Assert.Contains("Switch to Rocket League, then come back here.", texts);
        Assert.DoesNotContain(texts, t => t.StartsWith("Program: ", StringComparison.Ordinal) || t.StartsWith("Window class: ", StringComparison.Ordinal));
        Assert.DoesNotContain(shown.OfType<ButtonBase>(), b => Equals(b.Content, "Use this window"));
    });

    /// <summary>The player switches to the game and back to see whether it's recognized.</summary>
    [Fact]
    public Task The_verdict_on_the_last_window_is_said_when_it_changes() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");

        var text = (await ShownAsync(app)).OfType<TextBlock>().Single(t => t.Text == app.Page.GameDetection.LastVerdict);

        Assert.Equal(text.Text, Announce.GetText(text));
    });

    /// <summary>Each problem is beside the box it's about, and is said when it appears.</summary>
    [Fact]
    public Task Each_problem_is_on_the_card_of_its_setting() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings with problems");
        var page = app.Page;
        (string Title, string? Problem)[] expected =
        [
            ("Party chat key", page.ChatKeys.Keys[2].Problem),
            ("Wait for chat to open", page.Typing.ChatOpenWait.Problem),
            ("Pause in long messages", page.Typing.BatchPause.Problem),
            ("Program name", page.GameDetection.ProcessName.Problem),
            ("Window title starts with", page.GameDetection.TitlePrefix.Problem),
        ];

        var cards = (await ShownAsync(app)).OfType<SettingCard>().ToList();

        Assert.Equal(expected, cards.Where(c => c.Problem is not null).Select(c => (c.Title!, c.Problem)));
        Assert.All(expected, e =>
        {
            var card = cards.Single(c => c.Title == e.Title);
            var text = Layout.Shown(card).OfType<TextBlock>().Single(t => t.Text == e.Problem);
            Assert.Equal(e.Problem, Announce.GetText(text));
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(text));
        });
    });

    /// <summary>
    /// The mouse button going down takes the keyboard from a box, and the problem that shows or goes then moves everything
    /// below it. The button may be gone from under the mouse when it comes up.
    /// </summary>
    [Fact]
    public Task Nothing_waits_for_the_mouse_button_to_come_up() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings with problems");

        var buttons = (await ShownAsync(app)).OfType<ButtonBase>().Where(b => b.TemplatedParent is not ScrollBar).ToList();

        Assert.Equal(27, buttons.Count);
        Assert.All(buttons, b => Assert.Equal(ClickMode.Press, b.ClickMode));
    });

    /// <summary>
    /// "Reset" for the Party chat key is right above this switch. If the page moved when it's turned on or off, a second click
    /// would take that key away, and the game has none to bring back.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_second_click_on_Listen_in_every_app_hits_no_other_button(bool isOn) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");
        var content = await Layout.ShowAsync(app, opensFolds: false);
        var page = Layout.Shown(content).OfType<SettingsPage>().Single();
        var scroll = Layout.Shown(page).OfType<ScrollViewer>().First();
        var control = Layout.Shown(page).OfType<Wpf.Ui.Controls.ToggleSwitch>().Single(s => AutomationProperties.GetName(s) == "Listen in every app");
        List<string> others = [];
        var clicks = 0;
        for (var height = 520; height <= 1600; height += 60)
        {
            var size = new Size(760, height);
            for (var step = 0; step <= 8; step++)
            {
                app.Page.ListensEverywhere.IsOn = !isOn;
                await Layout.RunAsync(content, size);
                scroll.ScrollToVerticalOffset(scroll.ScrollableHeight * step / 8);
                await Layout.RunAsync(content, size);
                var place = Layout.Place(control, content);
                if (place.IsEmpty || place.Height < control.RenderSize.Height)
                {
                    continue;
                }

                var mouse = new Point(place.X + (place.Width / 2), place.Y + (place.Height / 2));
                Assert.Same(control, ButtonAt(mouse));
                clicks++;

                app.Page.ListensEverywhere.IsOn = isOn;
                await Layout.RunAsync(content, size);
                if (ButtonAt(mouse) is { } hit && hit != control)
                {
                    others.Add($"{height} high, scrolled {step}/8: {AutomationProperties.GetName(hit)}");
                }
            }
        }

        Assert.True(clicks > 40, $"{clicks}");
        Assert.Empty(others);

        ButtonBase? ButtonAt(Point point)
        {
            var hit = VisualTreeHelper.HitTest(content, point)?.VisualHit;
            while (hit is not null and not ButtonBase)
            {
                hit = VisualTreeHelper.GetParent(hit);
            }

            return hit as ButtonBase;
        }
    });

    [Fact]
    public Task An_update_that_is_ready_can_be_installed_and_is_said() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("update ready");

        var shown = await ShownAsync(app);

        var restart = shown.OfType<Wpf.Ui.Controls.Button>().Single(b => Equals(b.Content, "Restart to update"));
        Assert.Same(app.Page.Updates.RestartCommand, restart.Command);
        var text = shown.OfType<TextBlock>().Single(t => t.Text == app.Page.Updates.Status);
        Assert.Equal(text.Text, Announce.GetText(text));
    });

    /// <summary>What comes up while it checks, and after it, must not push another button under the mouse.</summary>
    [Fact]
    public Task Check_now_stays_where_it_is() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("settings");
        var hold = new TaskCompletionSource();
        app.UpdateSource.Hold = hold;
        app.UpdateSource.Returns("2.0.0");
        var content = await Layout.ShowAsync(app);
        var button = Layout.Shown(content).OfType<Wpf.Ui.Controls.Button>().Single(b => Equals(b.Content, "Check now"));
        var left = Layout.Place(button, content).Left;

        var check = app.Page.Updates.CheckNowCommand.ExecuteAsync(null);
        app.Ui.Run();
        await Layout.RunAsync(content);
        _ = Assert.Single(Layout.Shown(content).OfType<Wpf.Ui.Controls.ProgressRing>());
        Assert.Equal(left, Layout.Place(button, content).Left);

        hold.SetResult();
        await check;
        app.Ui.Run();
        await Layout.RunAsync(content);
        Assert.Empty(Layout.Shown(content).OfType<Wpf.Ui.Controls.ProgressRing>());
        Assert.Contains(Layout.Shown(content).OfType<Wpf.Ui.Controls.Button>(), b => Equals(b.Content, "Restart to update"));
        Assert.Equal(left, Layout.Place(button, content).Left);
    });

    [Fact]
    public Task A_copy_that_cant_update_itself_offers_nothing_to_click() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(updates => updates.IsSupported = false);
        app.Shell.ShowSettingsCommand.Execute(null);

        var shown = await ShownAsync(app);

        Assert.Contains(shown.OfType<TextBlock>(), t => t.Text == app.Page.Updates.Status);
        Assert.DoesNotContain(shown.OfType<ButtonBase>(), b => Equals(b.Content, "Check now"));
        Assert.DoesNotContain(shown.OfType<SettingCard>(), c => c.Title == "Check automatically");
    });

    /// <summary>A start with Windows would use the player's own data, not the folder this run was given.</summary>
    [Fact]
    public Task A_trial_run_offers_no_start_with_Windows() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(isTrialRun: true, TestChats.Settings);
        app.Shell.ShowSettingsCommand.Execute(null);

        var shown = await ShownAsync(app);

        Assert.DoesNotContain(shown.OfType<SettingCard>(), c => c.Title == "Start with Windows");
        Assert.Contains(shown.OfType<SettingCard>(), c => c.Title == "Theme");
    });

    [Fact]
    public Task The_key_the_editor_asked_for_leads_back_to_it_once_it_comes_up() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("no Party key");
        var content = await Layout.ShowAsync(app);
        var party = app.Page.ChatKeys.Keys[2];
        List<object> broughtIntoView = [];
        ((FrameworkElement)content).AddHandler(
            FrameworkElement.RequestBringIntoViewEvent,
            new RequestBringIntoViewEventHandler((_, e) => broughtIntoView.Add(((FrameworkElement)e.TargetObject).DataContext)),
            handledEventsToo: true);
        app.List.Editor!.SetChannelKeyCommand.Execute(null);
        await Layout.RunAsync(content);
        Assert.Contains(party, broughtIntoView);
        var recorder = Layout.Shown(content).OfType<KeyRecorder>().Single(r => ReferenceEquals(r.DataContext, party.Recorder));
        party.Recorder.StartCommand.Execute(null);

        Assert.True(TestKeyboard.Down(recorder, Key.U));
        Assert.Equal(ShellPage.Settings, app.Shell.Page);

        Assert.True(TestKeyboard.Up(recorder, Key.U));
        await Layout.UntilAsync(() => app.Shell.Page == ShellPage.QuickChats);
        Assert.Equal(VirtualKeys.U, app.SettingsRepository.Stored.ChannelKeys.KeyFor(Channel.Party));
    });

    private static async Task<IReadOnlyList<UIElement>> ShownAsync(Harness app) =>
        [.. Layout.Shown(Layout.Shown(await Layout.ShowAsync(app)).OfType<SettingsPage>().Single())];
}
