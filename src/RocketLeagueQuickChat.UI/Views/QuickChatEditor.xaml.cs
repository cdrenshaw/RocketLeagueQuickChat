using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using RocketLeagueQuickChat.Presentation.Chats;

namespace RocketLeagueQuickChat.UI.Views;

/// <summary>
/// The editor beside the list. The same view stays when another quick chat is opened and only its data context changes, so
/// it starts anew on either.
/// </summary>
internal sealed partial class QuickChatEditor : UserControl
{
    private QuickChatEditorViewModel? editor;

    public QuickChatEditor()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Begin();
        Loaded += (_, _) => Begin();
        Unloaded += (_, _) => Follow(null);
        Recorder.KeyReleased += OnKeyReleased;
    }

    /// <summary>Puts the keyboard where the player most likely goes on.</summary>
    public void FocusMessage()
    {
        _ = MessageBox.Focus();
        MessageBox.CaretIndex = MessageBox.Text.Length;
    }

    private bool IsInUse => Window.GetWindow(this) is { IsActive: true };

    /// <summary>A new quick chat starts with its key. For one that has everything, the message is what changes most.</summary>
    private void Begin()
    {
        var opened = IsLoaded ? DataContext as QuickChatEditorViewModel : null;
        if (ReferenceEquals(opened, editor))
        {
            return;
        }

        Follow(opened);
        if (opened is null)
        {
            return;
        }

        // Once everything is bound and laid out, and after the list has put the focus on the card just left.
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!ReferenceEquals(opened, editor) || !IsInUse)
            {
                return;
            }

            if (opened.Key.RecordWhenShown)
            {
                Recorder.Record();
            }
            else
            {
                FocusMessage();
            }
        });
    }

    private void Follow(QuickChatEditorViewModel? opened)
    {
        if (editor is not null)
        {
            editor.FocusRequested -= OnFocusRequested;
        }

        editor = opened;
        if (editor is not null)
        {
            editor.FocusRequested += OnFocusRequested;
        }
    }

    private void OnFocusRequested(object? sender, EditorField field)
    {
        if (!IsInUse)
        {
            return;
        }

        if (field == EditorField.Key)
        {
            _ = Recorder.Focus();
        }
        else
        {
            FocusMessage();
        }

        // The reason is under its field, which in a small window is under the edge. Once it's laid out it can be shown.
        var problem = field == EditorField.Key ? KeyProblem : MessageProblem;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => problem.BringIntoView());
    }

    /// <summary>A key was picked, so on to the message.</summary>
    private void OnKeyReleased(object? sender, EventArgs e)
    {
        if (Recorder.IsKeyboardFocused)
        {
            FocusMessage();
        }
    }

    /// <summary>Before the button removes the key and goes gray, which would leave the keyboard focus nowhere.</summary>
    private void OnRemoveKey(object sender, RoutedEventArgs e) => _ = Recorder.Focus();
}
