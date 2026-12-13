using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Startup;
using RocketLeagueQuickChat.UI.Tests.Support;
using Wpf.Ui.Controls;

namespace RocketLeagueQuickChat.UI.Tests.Shell;

/// <summary>
/// The shell with a real window that is really shown, though where nobody sees it. WPF has rules for a window that is closing or
/// hidden, and they only show here.
/// </summary>
[Collection(WpfApp.Collection)]
public sealed class ShownWindowTests
{
    [DesktopFact]
    public Task Opening_the_window_brings_up_the_first_run_notice() =>
        RunAsync(TestChats.Settings with { DisclosureAcceptedVersion = 0 }, async (window, app) =>
        {
            await Layout.UntilAsync(() => window.Dialogs.Content is ContentDialog);

            Assert.Equal(["first run"], app.Dialogs.Asked);
            Assert.Equal("Before you start", ((ContentDialog)window.Dialogs.Content).Title);
        });

    /// <summary>An import can ask while the window is closed. Until then nothing in the question could take the keyboard.</summary>
    [DesktopFact]
    public Task A_question_that_came_up_in_a_hidden_window_gets_the_keyboard() => RunAsync(TestChats.Settings, async (window, app) =>
    {
        // WPF gives the keyboard back to what had it before, which is behind the question now.
        await Layout.UntilAsync(() => window.Add.Focus() && window.Add.IsKeyboardFocused);
        window.Hide();
        _ = app.Dialogs.ShowCloseNoticeAsync();
        await Layout.UntilAsync(() => window.Dialogs.Content is ContentDialog { IsLoaded: true });
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

        app.App.ShowWindow();

        await Layout.UntilAsync(() => ((ContentDialog)window.Dialogs.Content).IsKeyboardFocusWithin);
    });

    /// <summary>A file on a slow drive: the player goes to another app, and the question comes up meanwhile.</summary>
    [DesktopFact]
    public Task A_question_that_came_up_behind_another_window_gets_the_keyboard() => RunAsync(TestChats.Settings, async (window, app) =>
    {
        await Layout.UntilAsync(() => window.Add.Focus() && window.Add.IsKeyboardFocused);
        var other = new Window { Left = -20000, Top = -20000, Width = 100, Height = 100, ShowInTaskbar = false, Content = new System.Windows.Controls.TextBox() };
        other.Show();
        try
        {
            _ = other.Activate();
            await Layout.UntilAsync(() => other.IsActive && !window.IsActive);
            _ = app.Dialogs.ShowCloseNoticeAsync();
            await Layout.UntilAsync(() => window.Dialogs.Content is ContentDialog { IsLoaded: true });
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            app.App.ShowWindow();

            await Layout.UntilAsync(() => ((ContentDialog)window.Dialogs.Content).IsKeyboardFocusWithin);
        }
        finally
        {
            other.Close();
        }
    });

    [DesktopFact]
    public Task The_first_time_it_says_that_the_app_keeps_running() => RunAsync(TestChats.Settings, async (window, app) =>
    {
        window.Close();
        await Layout.UntilAsync(() => window.Dialogs.Content is ContentDialog);
        Assert.True(window.IsVisible);

        ((ContentDialog)window.Dialogs.Content).Hide();
        await Layout.UntilAsync(() => !window.IsVisible);
        Assert.True(app.SettingsRepository.Stored.CloseNoticeShown);
    });

    [DesktopFact]
    public Task A_minimized_window_comes_up_to_say_it() => RunAsync(TestChats.Settings, async (window, _) =>
    {
        window.WindowState = WindowState.Minimized;

        window.Close();

        await Layout.UntilAsync(() => window.Dialogs.Content is ContentDialog);
        Assert.Equal(WindowState.Normal, window.WindowState);
    });

    [DesktopFact]
    public Task After_that_it_just_closes() => RunAsync(TestChats.Settings with { CloseNoticeShown = true }, async (window, _) =>
    {
        window.Close();

        await Layout.UntilAsync(() => !window.IsVisible);
        Assert.Null(window.Dialogs.Content);
    });

    private static Task RunAsync(AppSettings settings, Func<MainWindow, Harness, Task> test) => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync(settings);
        using var host = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).Build();
        using var theme = new AppTheme(() => false);
        using var tray = new TrayIcon(theme, new QueuedDispatcher(), NullLogger<TrayIcon>.Instance);
        var window = new MainWindow(app.Shell, new DataFolder(new AppPaths(@"C:\RLQC"), IsOverridden: false))
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000,
            Top = -20000,
            ShowInTaskbar = false,
        };
        var dialogs = new WpfDialogService(() => window);
        app.Dialogs.CloseNotice = dialogs.ShowCloseNoticeAsync;
        app.Dialogs.FirstRun = dialogs.ShowFirstRunAsync;
        var shell = new AppShell(() => window, dialogs, theme, tray, host, NullLogger<AppShell>.Instance);
        app.App.Showing = shell.ShowWindow;
        shell.Open(showWindow: true);
        try
        {
            await test(window, app);
        }
        finally
        {
            shell.PrepareToEnd();

            // WPF-UI would go on telling a window that's gone about every new Windows theme.
            theme.Use(Theme.Light);
            window.Close();
        }
    });
}
