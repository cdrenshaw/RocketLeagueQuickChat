using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>
/// The icon beside the clock: the app's state in its look and its tooltip, a click or Enter to open the window, and a menu with
/// the state, the master switch, Open and Exit, and the way to a new version once there is one. It never shows a balloon or a
/// toast.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const int MaxTries = 20;

    private readonly AppTheme theme;
    private readonly IUiDispatcher ui;
    private readonly ILogger<TrayIcon> logger;
    private readonly Action<TaskbarIcon> create;
    private readonly Func<TaskbarIcon, nint, string, bool> change;
    private readonly TimeSpan pause;
    private TaskbarIcon? icon;
    private Icon? image;
    private TrayLook look;
    private ShellViewModel? shell;
    private DispatcherTimer? retry;
    private int tries;
    private int changeTries;
    private bool isChangeDue;

    /// <summary>
    /// Efficiency Mode would slow the typing down whenever the window is hidden, which is nearly always. An Explorer too busy to
    /// answer keeps this thread waiting for seconds, so there is a long pause before it's asked again.
    /// </summary>
    public TrayIcon(AppTheme theme, IUiDispatcher ui, ILogger<TrayIcon> logger)
        : this(
            theme,
            ui,
            logger,
            icon => icon.ForceCreate(enablesEfficiencyMode: false),
            Change,
            TimeSpan.FromSeconds(15))
    {
    }

    /// <param name="theme">The menu's colors.</param>
    /// <param name="ui">The UI thread.</param>
    /// <param name="logger">For what Explorer refuses.</param>
    /// <param name="create">Asks Explorer for the icon, and throws if it refuses.</param>
    /// <param name="change">Gives Explorer an image and a tooltip. False if it refuses.</param>
    /// <param name="pause">How long to wait before Explorer is asked again.</param>
    internal TrayIcon(
        AppTheme theme,
        IUiDispatcher ui,
        ILogger<TrayIcon> logger,
        Action<TaskbarIcon> create,
        Func<TaskbarIcon, nint, string, bool> change,
        TimeSpan pause)
    {
        this.theme = theme;
        this.ui = ui;
        this.logger = logger;
        this.create = create;
        this.change = change;
        this.pause = pause;
    }

    public void Show(ShellViewModel viewModel)
    {
        shell = viewModel;
        icon = new TaskbarIcon
        {
            LeftClickCommand = new RelayCommand(Open),
            NoLeftClickDelay = true,
        };
        icon.PreviewTrayContextMenuOpen += OnMenuOpening;
        icon.TrayKeyboardKeySelect += (_, _) => Open();
        icon.TrayKeyboardContextMenu += (_, _) => ui.Post(ShowMenuForKeyboard);

        // The library puts the menu's window in front but the keyboard nowhere, so the arrow keys and Esc would do nothing.
        icon.TrayContextMenuOpen += (_, _) => _ = icon?.ContextMenu?.Focus();
        icon.TrayIcon.MessageWindow.TaskbarCreated += (_, _) => ui.Post(OnTaskbarCreated);
        retry = new DispatcherTimer { Interval = pause };
        retry.Tick += (_, _) => AskAgain();
        look = TrayLooks.For(shell.Status.TrayLevel);
        ShowImage();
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
            ShowImage();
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
        image?.Dispose();
        image = null;
    }

    /// <summary>The library says no to an image with false, and to a text with an exception.</summary>
    private static bool Change(TaskbarIcon icon, nint image, string text)
    {
        try
        {
            icon.TrayIcon.UpdateToolTip(text);
            return icon.TrayIcon.UpdateIcon(image);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Whatever is refused once more starts the next pause.</summary>
    private void AskAgain()
    {
        retry?.Stop();
        Create();
        if (isChangeDue)
        {
            Send();
        }
    }

    /// <summary>
    /// The library would throw the old image away before Explorer has the new one, and keep the old one's handle if Explorer
    /// refuses. So the images are this class's own, and the library only gets their handles.
    /// </summary>
    private void ShowImage()
    {
        var old = image;
        image = AppIcon.ForTray(AppIcon.OfMainScreen(), look);
        changeTries = 0;
        Send();
        old?.Dispose();
    }

    /// <summary>The image and the tooltip go together, so they can't say different things for long.</summary>
    private void Send()
    {
        if (icon is null || image is null || shell is null)
        {
            return;
        }

        changeTries++;
        var text = shell.Status.TrayText;
        isChangeDue = !change(icon, image.Handle, text);
        if (!isChangeDue)
        {
            return;
        }

        // For a new taskbar, which the library gives the icon to by itself.
        icon.TrayIcon.Icon = image.Handle;
        icon.TrayIcon.ToolTip = text;
        if (changeTries == 1)
        {
            UiLog.TrayIconNotChanged(logger);
        }

        if (changeTries < MaxTries)
        {
            retry?.Start();
        }
    }

    /// <summary>
    /// At sign-in there may be no taskbar yet, or one that is too busy to answer. Windows announces a new taskbar, but not that it
    /// has time again.
    /// </summary>
    private void Create()
    {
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
        icon.ContextMenu = BuildMenu(shell);
    }

    internal static ContextMenu BuildMenu(ShellViewModel shell)
    {
        var status = new MenuItem { IsEnabled = false };
        _ = status.SetBinding(HeaderedItemsControl.HeaderProperty, new Binding(nameof(StatusViewModel.TrayStatus)) { Source = shell.Status });
        var master = new MenuItem { Header = "_Quick chats on", IsCheckable = true };
        _ = master.SetBinding(MenuItem.IsCheckedProperty, new Binding(nameof(SwitchViewModel.IsOn)) { Source = shell.Status.Enabled });

        var menu = new ContextMenu();
        _ = menu.Items.Add(status);
        _ = menu.Items.Add(new Separator());
        _ = menu.Items.Add(master);
        _ = menu.Items.Add(new MenuItem { Header = "_Open", Command = shell.OpenCommand, FontWeight = FontWeights.SemiBold });
        _ = menu.Items.Add(new Separator());
        if (shell.Settings.Updates.IsReady)
        {
            _ = menu.Items.Add(new MenuItem { Header = "_Restart to update", Command = shell.Settings.Updates.RestartCommand });
        }

        _ = menu.Items.Add(new MenuItem { Header = "E_xit", Command = shell.ExitCommand });
        return menu;
    }

    private void OnStatusChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (icon is null || shell is null)
        {
            return;
        }

        if (e.PropertyName == nameof(StatusViewModel.TrayText))
        {
            changeTries = 0;
            Send();
        }
        else if (e.PropertyName == nameof(StatusViewModel.TrayLevel) && TrayLooks.For(shell.Status.TrayLevel) is var next && next != look)
        {
            look = next;
            ShowImage();
        }
    }
}
