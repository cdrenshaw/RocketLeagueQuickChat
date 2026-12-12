using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Startup;
using Wpf.Ui.Controls;

namespace RocketLeagueQuickChat.UI;

/// <summary>The app's one window.</summary>
internal sealed partial class MainWindow : FluentWindow
{
    public MainWindow(ShellViewModel viewModel, DataFolder data)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        TitleIcon.Source = AppIcon.ForTitleBar(VisualTreeHelper.GetDpi(this));
        if (data.IsOverridden)
        {
            Title = $"{Program.AppName} ({data.Paths.DataFolder})";
        }

        viewModel.QuickChats.FocusRequested += OnFocusRequested;
    }

    public ShellViewModel ViewModel { get; }

    /// <summary>Where questions appear.</summary>
    public ContentDialogHost Dialogs => DialogHost;

    /// <summary>The player is back. What they did meanwhile may matter here: close an app that held a key, say.</summary>
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _ = ViewModel.RefreshAsync();
    }

    /// <summary>The window is on another screen, or this one has another scale now.</summary>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        TitleIcon.Source = AppIcon.ForTitleBar(newDpi);
    }

    /// <summary>
    /// What had the keyboard is gone: a bar that closed, or the first-run card. WPF then leaves the focus on the window, where
    /// nobody can see it.
    /// </summary>
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (ReferenceEquals(e.NewFocus, this) && e.OldFocus is UIElement { IsVisible: false })
        {
            _ = Add.Focus();
        }
    }

    /// <summary>
    /// Enter counts once for each press. Held a moment too long, it would go on to answer the question or press the button
    /// that it has just brought up.
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        e.Handled |= e.Key == Key.Enter && KeyRepeat.IsRepeat;
    }

    /// <summary>
    /// Esc closes the editor, asking first if something changed. Whatever has its own use for Esc gets it before this, and a
    /// question on screen comes first.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e is { Handled: false, Key: Key.Escape } && !KeyRepeat.IsRepeat && DialogHost.Content is null && ViewModel.QuickChats.Editor is not null)
        {
            e.Handled = true;
            _ = ViewModel.QuickChats.TryCloseEditorAsync();
        }
    }

    /// <summary>A left click opens the same menu that a right click does.</summary>
    private void OnMore(object sender, RoutedEventArgs e)
    {
        More.ContextMenu.PlacementTarget = More;
        More.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        More.ContextMenu.IsOpen = true;
    }

    /// <summary>Later, because the list may not show the card yet. Never while another window is in front.</summary>
    private void OnFocusRequested(object? sender, QuickChatCardViewModel? card) =>
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (IsActive && (card is null || !List.FocusCard(card)))
            {
                _ = Add.Focus();
            }
        });
}
