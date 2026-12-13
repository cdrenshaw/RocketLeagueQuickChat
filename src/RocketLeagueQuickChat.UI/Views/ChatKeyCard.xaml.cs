using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using RocketLeagueQuickChat.Presentation.Settings;

namespace RocketLeagueQuickChat.UI.Views;

/// <summary>The key that opens one chat in the game. Its data context is a <see cref="ChatKeyViewModel"/>.</summary>
internal sealed partial class ChatKeyCard : UserControl
{
    private ChatKeyViewModel? key;

    public ChatKeyCard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Follow(DataContext as ChatKeyViewModel);
        Recorder.KeyReleased += (_, _) => _ = key?.OnKeyReleasedAsync();
    }

    private void Follow(ChatKeyViewModel? next)
    {
        if (key is not null)
        {
            key.Wanted -= OnWanted;
        }

        key = next;
        if (key is not null)
        {
            key.Wanted += OnWanted;
        }
    }

    /// <summary>
    /// The editor sent the player here. Later, because the page may never have been on screen yet, and after the window has
    /// found a place for the keyboard focus that went with the other page.
    /// </summary>
    private void OnWanted(object? sender, EventArgs e) =>
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            BringIntoView();
            Recorder.Record();
        });
}
