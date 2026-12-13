using System.Windows.Data;
using System.Windows.Input;
using RocketLeagueQuickChat.Presentation.Common;
using TextBox = Wpf.Ui.Controls.TextBox;

namespace RocketLeagueQuickChat.UI.Controls;

/// <summary>
/// The box of a setting that is typed. Its data context is a <see cref="TextSettingViewModel"/>. The text is stored when the
/// player presses Enter or the keyboard goes elsewhere. A binding that updates on LostFocus wouldn't do: WPF doesn't count
/// Alt+Tab as losing the focus, and the player may go straight back to the game. Esc brings back what is stored.
/// </summary>
internal sealed class SettingBox : TextBox
{
    public SettingBox() =>
        _ = SetBinding(TextProperty, new Binding(nameof(TextSettingViewModel.Text)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });

    private TextSettingViewModel? Setting => DataContext as TextSettingViewModel;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Setting?.CommitCommand.Execute(null);
        }
        else if (e.Key == Key.Escape && Setting is { } setting && (setting.IsChanged || setting.Problem is not null))
        {
            e.Handled = true;
            setting.RevertCommand.Execute(null);
            SelectAll();
        }

        base.OnKeyDown(e);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);

        // Its own menu only borrows the keyboard.
        if (e.NewFocus is not (System.Windows.Controls.ContextMenu or System.Windows.Controls.MenuItem))
        {
            Setting?.CommitCommand.Execute(null);
        }
    }
}
