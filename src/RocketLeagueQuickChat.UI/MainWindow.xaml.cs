using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Shell;
using RocketLeagueQuickChat.UI.Startup;
using RocketLeagueQuickChat.UI.Views;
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

    /// <summary>
    /// The player is back. What they did meanwhile may matter here: close an app that held a key, say. It may also take away the
    /// button that had the keyboard. WPF then gives it to nothing at all, and no shortcut would work.
    /// </summary>
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _ = ViewModel.RefreshAsync();
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (IsActive && (Keyboard.FocusedElement is null || DialogHost.Content is UIElement { IsKeyboardFocusWithin: false }))
            {
                FocusPage();
            }
        });
    }

    /// <summary>The window is on another screen, or this one has another scale now.</summary>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        TitleIcon.Source = AppIcon.ForTitleBar(newDpi);
    }

    /// <summary>
    /// What had the keyboard is gone: a bar that closed, or the other page. WPF then leaves the focus on the
    /// window, where nobody can see it.
    /// </summary>
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (ReferenceEquals(e.NewFocus, this) && e.OldFocus is UIElement { IsVisible: false })
        {
            FocusPage();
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
    /// question on screen comes first. On the settings page the editor isn't on screen, so it stays.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e is { Handled: false, Key: Key.Escape }
            && !KeyRepeat.IsRepeat
            && DialogHost.Content is null
            && ViewModel is { Page: ShellPage.QuickChats, QuickChats.Editor: not null })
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

    /// <summary>
    /// The keyboard needs a place on the page that is on screen, and an open editor is what the player is busy with. A question
    /// comes before both. One that appeared while the window was closed never got the keyboard.
    /// </summary>
    private void FocusPage()
    {
        if (DialogHost.Content is UIElement dialog)
        {
            _ = dialog.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
        else if (ViewModel.Page == ShellPage.Settings)
        {
            _ = SettingsTab.Focus();
        }
        else if (ViewModel.QuickChats.Editor is not null && FindEditor() is { IsVisible: true } editor)
        {
            editor.FocusMessage();
        }
        else
        {
            _ = Add.Focus();
        }
    }

    /// <summary>It comes from a template, so it has no name here.</summary>
    private QuickChatEditor? FindEditor()
    {
        DependencyObject? view = EditorHost;
        while (view is not null and not QuickChatEditor)
        {
            view = VisualTreeHelper.GetChildrenCount(view) > 0 ? VisualTreeHelper.GetChild(view, 0) : null;
        }

        return view as QuickChatEditor;
    }

    /// <summary>
    /// Later, because the list may not show the card yet. Never while another window or a question is in front, or after the
    /// player has gone on to the settings.
    /// </summary>
    private void OnFocusRequested(object? sender, QuickChatCardViewModel? card) =>
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (IsActive && DialogHost.Content is null && ViewModel.Page == ShellPage.QuickChats && (card is null || !List.FocusCard(card)))
            {
                _ = Add.Focus();
            }
        });
}
