using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RocketLeagueQuickChat.Presentation.Chats;

namespace RocketLeagueQuickChat.UI.Views;

/// <summary>What just happened, and the way back from a delete. Its data context is the shell's view model.</summary>
internal sealed partial class MessageBars : UserControl
{
    public MessageBars() => InitializeComponent();

    private void OnUndoBarMouse(object sender, MouseEventArgs e) => ShowHeld();

    private void OnUndoBarHeldChanged(object sender, DependencyPropertyChangedEventArgs e) => ShowHeld();

    /// <summary>The bar doesn't go away under the pointer or the focus.</summary>
    private void ShowHeld()
    {
        if (UndoBar.DataContext is UndoDeleteViewModel undo)
        {
            undo.IsHeld = UndoBar.IsMouseOver || UndoBar.IsKeyboardFocusWithin;
        }
    }
}
