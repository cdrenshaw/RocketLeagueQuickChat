using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>
/// The window's comings and goings, and the one way out of the app. Closing the window usually only hides it, and the app keeps
/// working from the tray. <see cref="ShellViewModel.CloseAsync"/> decides.
/// </summary>
internal sealed class AppShell(
    Func<MainWindow> createWindow,
    WpfDialogService dialogs,
    AppTheme theme,
    TrayIcon tray,
    IHost host,
    UpdateCoordinator updates,
    ILogger<AppShell> logger) : IAppShell
{
    private MainWindow? window;
    private Task? exiting;
    private bool isOpen;
    private bool isWanted;
    private bool isEnding;

    /// <summary>What went wrong on the way out, for the player, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>The last step. Tests replace it, because it ends the app they all share.</summary>
    internal Action EndApp { get; init; } = () => System.Windows.Application.Current.Shutdown();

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
        _ = window.ViewModel.FirstRun.ShowAsync();
    }

    public Task ExitAsync() => exiting ??= ExitOnceAsync();

    /// <summary>The app is ending, so a closing window really closes, and nothing is shown or asked any more.</summary>
    public void PrepareToEnd()
    {
        isEnding = true;
        dialogs.End();
    }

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

        // The updater waits until this process is gone.
        if (!updates.OnExiting())
        {
            Problem = UpdateCoordinator.InstallFailedMessage;
        }

        EndApp();
    }

    private async void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (isEnding || sender is not MainWindow closing)
        {
            return;
        }

        // WPF refuses to show a window until this event is over, and a minimized one has to come up before it can ask anything.
        e.Cancel = true;
        await Dispatcher.Yield(DispatcherPriority.Normal);
        if (isEnding)
        {
            return;
        }

        switch (await closing.ViewModel.CloseAsync())
        {
            case WindowClosing.Hide when !isEnding:
                closing.Hide();
                break;
            case WindowClosing.Exit:
                await ExitAsync();
                break;
            default:
                break;
        }
    }
}
