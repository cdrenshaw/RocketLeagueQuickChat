using System.ComponentModel;
using System.Windows;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>
/// The window's comings and goings, and the one way out of the app. Closing the window only hides it: the app keeps working
/// from the tray.
/// </summary>
internal sealed class AppShell(Func<MainWindow> createWindow, AppTheme theme, TrayIcon tray, IHost host, ILogger<AppShell> logger) : IAppShell
{
    private MainWindow? window;
    private Task? exiting;
    private bool isOpen;
    private bool isWanted;
    private bool isEnding;

    /// <summary>Startup has finished. Shows the window if it was asked for in the meantime, or is to be shown anyway.</summary>
    public void Open(bool showWindow)
    {
        isOpen = true;
        if (showWindow || isWanted)
        {
            ShowWindow();
        }
    }

    public void ShowWindow()
    {
        if (isEnding)
        {
            return;
        }

        if (!isOpen)
        {
            isWanted = true;
            return;
        }

        if (window is null)
        {
            window = createWindow();
            window.Closing += OnWindowClosing;
            theme.Attach(window);
        }

        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        _ = window.Activate();
    }

    public Task ExitAsync() => exiting ??= ExitOnceAsync();

    /// <summary>The app is ending, so a closing window really closes, and nothing is shown any more.</summary>
    public void PrepareToEnd() => isEnding = true;

    private async Task ExitOnceAsync()
    {
        PrepareToEnd();
        window?.Hide();
        tray.Dispose();
        try
        {
            await host.StopAsync();
        }
        catch (Exception exception)
        {
            UiLog.StopFailed(logger, exception);
        }

        System.Windows.Application.Current.Shutdown();
    }

    private async void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (isEnding || sender is not MainWindow closing)
        {
            return;
        }

        e.Cancel = true;
        if (await closing.ViewModel.QuickChats.TryCloseEditorAsync() && !isEnding)
        {
            closing.Hide();
        }
    }
}
