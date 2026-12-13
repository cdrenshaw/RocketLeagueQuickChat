using System.Windows;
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
/// The shell with a real window that is really shown, though where nobody sees it. WPF has rules for a window that is closing,
/// and they only show here.
/// </summary>
[Collection(WpfApp.Collection)]
public sealed class ClosingWindowTests
{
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
