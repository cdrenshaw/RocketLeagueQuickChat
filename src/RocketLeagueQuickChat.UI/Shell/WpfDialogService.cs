using RocketLeagueQuickChat.Presentation.Shell;
using Wpf.Ui.Controls;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>Asks inside the window, so a question never appears on its own over a game.</summary>
internal sealed class WpfDialogService(Func<MainWindow> window) : IDialogService
{
    public async Task<SaveChoice> AskToSaveAsync()
    {
        var dialog = new ContentDialog(window().Dialogs)
        {
            Title = "Save changes?",
            Content = "This quick chat has changes that aren't saved.",
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Don't save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        return await dialog.ShowAsync() switch
        {
            ContentDialogResult.Primary => SaveChoice.Save,
            ContentDialogResult.Secondary => SaveChoice.Discard,
            _ => SaveChoice.Cancel,
        };
    }
}
