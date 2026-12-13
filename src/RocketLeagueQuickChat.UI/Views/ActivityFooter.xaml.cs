using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RocketLeagueQuickChat.UI.Views;

/// <summary>The last thing that happened, and the list behind it.</summary>
internal sealed partial class ActivityFooter : UserControl
{
    public ActivityFooter() => InitializeComponent();

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        Panel.IsOpen = true;
        _ = Scroller.Focus();
    }

    private void OnPanelKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Panel.IsOpen = false;
            e.Handled = true;
        }
    }

    /// <summary>
    /// The window's shortcuts wait until the panel is closed. An editor opened behind it would lose the keyboard again when it
    /// closes.
    /// </summary>
    private void OnPanelShortcut(object sender, KeyEventArgs e) =>
        e.Handled |= e.KeyboardDevice.Modifiers == ModifierKeys.Control;

    private void OnClosed(object? sender, EventArgs e)
    {
        if (Window.GetWindow(this) is { IsActive: true })
        {
            _ = Open.Focus();
        }
    }
}
