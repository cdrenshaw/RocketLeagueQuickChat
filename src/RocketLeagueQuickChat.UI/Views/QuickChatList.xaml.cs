using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.UI.Controls;

namespace RocketLeagueQuickChat.UI.Views;

/// <summary>
/// The cards. A click or Enter opens one in the editor; being selected only means that the arrow keys are there. Its data
/// context is a <see cref="QuickChatListViewModel"/>.
/// </summary>
internal sealed partial class QuickChatList : UserControl
{
    public QuickChatList() => InitializeComponent();

    /// <summary>False when the card isn't on screen.</summary>
    public bool FocusCard(QuickChatCardViewModel card)
    {
        // A card added a moment ago has no container until the next layout.
        List.UpdateLayout();
        if (List.ItemContainerGenerator.ContainerFromItem(card) is not ListBoxItem container)
        {
            return false;
        }

        List.SelectedItem = card;
        container.BringIntoView();
        return container.Focus();
    }

    private static QuickChatCardViewModel? CardOf(RoutedEventArgs e) =>
        (e.OriginalSource as FrameworkElement)?.DataContext as QuickChatCardViewModel;

    /// <summary>The switch handles its own clicks, so those never get here.</summary>
    private void OnListClick(object sender, MouseButtonEventArgs e) => CardOf(e)?.EditCommand.Execute(null);

    /// <summary>Before the list box, which would use Space and Enter to select.</summary>
    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        if (KeyRepeat.IsRepeat || e.KeyboardDevice.Modifiers != ModifierKeys.None || CardOf(e) is not { } card)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                card.EditCommand.Execute(null);
                break;
            case Key.Delete:
                card.DeleteCommand.Execute(null);
                break;
            case Key.Space:
                card.Enabled.IsOn = !card.Enabled.IsOn;
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
