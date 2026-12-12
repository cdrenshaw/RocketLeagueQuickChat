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
        _ = PanelContent.Focus();
    }

    private void OnPanelKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Panel.IsOpen = false;
            e.Handled = true;
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (Window.GetWindow(this) is { IsActive: true })
        {
            _ = Open.Focus();
        }
    }
}
