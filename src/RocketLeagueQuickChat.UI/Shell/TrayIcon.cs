using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>
/// The icon beside the clock: the app's state in its tooltip, a click or Enter to open the window, and a menu with Open and
/// Exit. It never shows a balloon or a toast.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const int MaxTries = 20;

    private readonly AppTheme theme;
    private readonly IUiDispatcher ui;
    private readonly ILogger<TrayIcon> logger;
    private readonly Action<TaskbarIcon> create;
    private readonly TimeSpan pause;
    private TaskbarIcon? icon;
    private ShellViewModel? shell;
    private DispatcherTimer? retry;
    private int tries;

    /// <summary>
    /// Efficiency Mode would slow the typing down whenever the window is hidden, which is nearly always. An Explorer too busy to
    /// answer keeps this thread waiting for seconds, so there is a long pause before it's asked again.
    /// </summary>
    public TrayIcon(AppTheme theme, IUiDispatcher ui, ILogger<TrayIcon> logger)
        : this(theme, ui, logger, icon => icon.ForceCreate(enablesEfficiencyMode: false), TimeSpan.FromSeconds(15))
    {
    }

    internal TrayIcon(AppTheme theme, IUiDispatcher ui, ILogger<TrayIcon> logger, Action<TaskbarIcon> create, TimeSpan pause)
    {
        this.theme = theme;
        this.ui = ui;
        this.logger = logger;
        this.create = create;
        this.pause = pause;
    }

    public void Show(ShellViewModel viewModel)
    {
        shell = viewModel;
        icon = new TaskbarIcon
        {
            ToolTipText = shell.Status.TrayText,
            LeftClickCommand = new RelayCommand(Open),
            NoLeftClickDelay = true,
        };
        icon.Icon = AppIcon.ForTray(AppIcon.OfMainScreen());
        icon.PreviewTrayContextMenuOpen += OnMenuOpening;
        icon.TrayKeyboardKeySelect += (_, _) => Open();
        icon.TrayKeyboardContextMenu += (_, _) => ui.Post(ShowMenuForKeyboard);

        // The library puts the menu's window in front but the keyboard nowhere, so the arrow keys and Esc would do nothing.
        icon.TrayContextMenuOpen += (_, _) => _ = icon?.ContextMenu?.Focus();
        icon.TrayIcon.MessageWindow.TaskbarCreated += (_, _) => ui.Post(OnTaskbarCreated);
        retry = new DispatcherTimer { Interval = pause };
        retry.Tick += (_, _) => Create();
        Create();

        shell.Status.PropertyChanged += OnStatusChanged;
    }

    /// <summary>
    /// Explorer has started again, or the main screen has another scale now. The library has added the icon again by then, with
    /// the old image, or it couldn't and said nothing.
    /// </summary>
    internal void OnTaskbarCreated()
    {
        if (icon is not null)
        {
            icon.Icon = AppIcon.ForTray(AppIcon.OfMainScreen());
            tries = 0;
            Create();
        }
    }

    public void Dispose()
    {
        retry?.Stop();
        retry = null;
        if (shell is not null)
        {
            shell.Status.PropertyChanged -= OnStatusChanged;
            shell = null;
        }

        icon?.Dispose();
        icon = null;
    }

    /// <summary>
    /// At sign-in there may be no taskbar yet, or one that is too busy to answer. Windows announces a new taskbar, but not that it
    /// has time again.
    /// </summary>
    private void Create()
    {
        retry?.Stop();
        if (icon is null or { IsCreated: true })
        {
            return;
        }

        tries++;
        try
        {
            create(icon);
            if (tries > 1)
            {
                UiLog.TrayIconTaken(logger, tries);
            }
        }
        catch (InvalidOperationException exception)
        {
            if (tries == 1)
            {
                UiLog.TrayIconRefused(logger, exception);
            }

            if (tries < MaxTries)
            {
                retry?.Start();
            }
            else
            {
                UiLog.TrayIconGivenUp(logger, tries);
            }
        }
    }

    /// <summary>
    /// Posted, because the icon calls from a timer's thread and from inside a window procedure. An error there would end the
    /// app; from the UI thread's queue it's logged and shown.
    /// </summary>
    private void Open() => ui.Post(() => shell?.OpenCommand.Execute(null));

    /// <summary>Windows sends the same message after a right click, when the menu is open already.</summary>
    private void ShowMenuForKeyboard()
    {
        if (icon is { ContextMenu: not { IsOpen: true } })
        {
            icon.ShowContextMenu(TaskbarIcon.GetPopupTrayPosition());
        }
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
