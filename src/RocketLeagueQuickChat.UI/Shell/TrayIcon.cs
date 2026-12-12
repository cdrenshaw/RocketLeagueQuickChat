using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>
/// The icon beside the clock: the app's state in its tooltip, a click to open the window, and a menu with Open and Exit. It
/// never shows a balloon or a toast.
/// </summary>
internal sealed class TrayIcon(AppTheme theme, ILogger<TrayIcon> logger) : IDisposable
{
    private TaskbarIcon? icon;
    private ShellViewModel? shell;

    public void Show(ShellViewModel viewModel)
    {
        shell = viewModel;
        icon = new TaskbarIcon
        {
            IconSource = new BitmapImage(new Uri("pack://application:,,,/RLQC;component/Assets/app.ico")),
            ToolTipText = shell.Status.TrayText,
            LeftClickCommand = shell.OpenCommand,
            NoLeftClickDelay = true,
        };
        icon.PreviewTrayContextMenuOpen += OnMenuOpening;
        try
        {
            // Efficiency Mode would slow the typing down whenever the window is hidden, which is nearly always.
            icon.ForceCreate(enablesEfficiencyMode: false);
        }
        catch (InvalidOperationException exception)
        {
            // At sign-in the app can be ahead of the taskbar. The icon adds itself when Windows announces one.
            UiLog.NoTaskbarYet(logger, exception);
        }

        shell.Status.PropertyChanged += OnStatusChanged;
    }

    public void Dispose()
    {
        if (shell is not null)
        {
            shell.Status.PropertyChanged -= OnStatusChanged;
            shell = null;
        }

        icon?.Dispose();
        icon = null;
    }

    /// <summary>Built each time it opens, so it has the colors Windows uses now.</summary>
    private void OnMenuOpening(object sender, RoutedEventArgs e)
    {
        if (icon is null || shell is null)
        {
            return;
        }

        theme.CatchUp();
        var menu = new ContextMenu();
        _ = menu.Items.Add(new MenuItem { Header = "_Open", Command = shell.OpenCommand, FontWeight = FontWeights.SemiBold });
        _ = menu.Items.Add(new Separator());
        _ = menu.Items.Add(new MenuItem { Header = "E_xit", Command = shell.ExitCommand });
        icon.ContextMenu = menu;
    }

    private void OnStatusChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StatusViewModel.TrayText) || icon is null || shell is null)
        {
            return;
        }

        try
        {
            icon.ToolTipText = shell.Status.TrayText;
        }
        catch (InvalidOperationException exception)
        {
            // Explorer is restarting. It asks for the icon again when it's back, and gets this text then.
            icon.TrayIcon.ToolTip = shell.Status.TrayText;
            UiLog.TrayTextNotChanged(logger, exception);
        }
    }
}
