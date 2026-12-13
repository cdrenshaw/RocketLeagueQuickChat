using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using RocketLeagueQuickChat.Presentation.Exchange;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Views;
using Wpf.Ui.Controls;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>Asks inside the window, so a question never appears on its own over a game. Only the file dialogs are Windows' own.</summary>
internal sealed class WpfDialogService(Func<MainWindow> window) : IDialogService
{
    private const string FileTypes = "Quick chats (*.json)|*.json|All files (*.*)|*.*";

    private static readonly TimeSpan LookAgain = TimeSpan.FromMilliseconds(20);

    private ContentDialog? current;
    private bool isEnding;

    /// <summary>The app is ending. What's on screen goes away unanswered, and so does everything that would come after it.</summary>
    public void End()
    {
        isEnding = true;
        current?.Hide();
    }

    public async Task<SaveChoice> AskToSaveAsync()
    {
        var dialog = Create("Save changes?", Say("This quick chat has changes that aren't saved."), "Cancel");
        dialog.PrimaryButtonText = "Save";
        dialog.SecondaryButtonText = "Don't save";
        dialog.DefaultButton = ContentDialogButton.Primary;
        return await ShowAsync(dialog) switch
        {
            ContentDialogResult.Primary => SaveChoice.Save,
            ContentDialogResult.Secondary => SaveChoice.Discard,
            _ => SaveChoice.Cancel,
        };
    }

    public async Task<bool> ShowFirstRunAsync(FirstRunNoticeViewModel notice)
    {
        var view = new FirstRunNotice { DataContext = notice };
        var dialog = Create(notice.Title, view, "Exit");
        dialog.PrimaryButtonText = "Continue";
        dialog.DefaultButton = ContentDialogButton.Primary;
        LetTheContentScroll(dialog);
        dialog.Closing += OnClosing;
        notice.PropertyChanged += OnNoticeChanged;
        _ = await ShowAsync(dialog);
        notice.PropertyChanged -= OnNoticeChanged;
        return !notice.IsNeeded;

        // Any button closes a dialog. This one only asks to go on, and the dialog goes when that has worked.
        void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs e)
        {
            if (e.Result == ContentDialogResult.Primary && notice.IsNeeded)
            {
                e.Cancel = true;
                notice.AcceptCommand.Execute(null);
                if (!notice.IsUnderstood)
                {
                    view.FocusUnderstood();
                }
            }
        }

        void OnNoticeChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (!notice.IsNeeded)
            {
                dialog.Hide();
            }
        }
    }

    public async Task<bool> ShowCloseNoticeAsync()
    {
        var dialog = Create(
            "Still running",
            Say("RL Quick Chat keeps running in the tray, beside the clock. To open it again, click its icon or start the app again. "
                + "To end it, choose Exit in the icon's menu."),
            "OK");
        dialog.PrimaryButtonText = "Exit now";
        dialog.PrimaryButtonAppearance = ControlAppearance.Secondary;
        dialog.CloseButtonAppearance = ControlAppearance.Primary;
        dialog.DefaultButton = ContentDialogButton.Close;
        return await ShowAsync(dialog) == ContentDialogResult.Primary;
    }

    public Task<string?> AskForImportFileAsync() =>
        AskForFileAsync(new OpenFileDialog { Title = "Import quick chats", Filter = FileTypes });

    public Task<string?> AskForExportFileAsync(string suggestedName) =>
        AskForFileAsync(new SaveFileDialog { Title = "Export quick chats", Filter = FileTypes, FileName = suggestedName, DefaultExt = ".json" });

    public async Task<bool> AskToImportAsync(ImportViewModel import)
    {
        var dialog = Create("Import quick chats", new ImportDialog { DataContext = import }, import.CanImport ? "Cancel" : "Close");
        dialog.PrimaryButtonText = "Import";
        dialog.IsPrimaryButtonEnabled = import.CanImport;
        dialog.DefaultButton = import.CanImport ? ContentDialogButton.Primary : ContentDialogButton.Close;
        LetTheContentScroll(dialog);
        return await ShowAsync(dialog) == ContentDialogResult.Primary;
    }

    /// <summary>The button that stands out is the one that loses nothing.</summary>
    public async Task<ReplaceChoice> AskToReplaceAsync(string question)
    {
        var dialog = Create("Replace your quick chats?", Say(question), "Cancel");
        dialog.PrimaryButtonText = "Export mine first…";
        dialog.SecondaryButtonText = "Replace";
        dialog.DefaultButton = ContentDialogButton.Primary;
        return await ShowAsync(dialog) switch
        {
            ContentDialogResult.Primary => ReplaceChoice.ExportFirst,
            ContentDialogResult.Secondary => ReplaceChoice.Replace,
            _ => ReplaceChoice.Cancel,
        };
    }

    /// <summary>A screen reader only says a dialog's title by itself.</summary>
    private static System.Windows.Controls.TextBlock Say(string text)
    {
        var said = new System.Windows.Controls.TextBlock
        {
            MaxWidth = 440,
            Style = (Style)System.Windows.Application.Current.FindResource("BodyLine"),
            Text = text,
        };
        Announce.SetText(said, text);
        return said;
    }

    /// <summary>Otherwise the dialog scrolls all of it, and what has to stay in sight goes out of it.</summary>
    private static void LetTheContentScroll(ContentDialog dialog) =>
        ScrollViewer.SetVerticalScrollBarVisibility(dialog, ScrollBarVisibility.Disabled);

    /// <summary>
    /// Until the mouse button and the keys that press buttons are up, and that has been handled. Not for longer than anyone
    /// would hold them by accident.
    /// </summary>
    private static async Task UntilLetGoAsync()
    {
        // After a dialog of Windows' own, WPF takes the mouse button for up until it has seen the mouse again.
        await Dispatcher.Yield(DispatcherPriority.Background);
        for (var patience = 100; patience > 0 && IsAnythingDown(); patience--)
        {
            await Task.Delay(LookAgain);
        }

        await Dispatcher.Yield(DispatcherPriority.Background);

        static bool IsAnythingDown() =>
            Mouse.LeftButton == MouseButtonState.Pressed
            || Keyboard.IsKeyDown(Key.Enter)
            || Keyboard.IsKeyDown(Key.Space)
            || Keyboard.IsKeyDown(Key.Escape);
    }

    private ContentDialog Create(string title, object content, string closeText) =>
        new(window().Dialogs) { Title = title, Content = content, CloseButtonText = closeText };

    private async Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
    {
        if (isEnding)
        {
            return ContentDialogResult.None;
        }

        current = dialog;
        var answer = await dialog.ShowAsync();
        if (ReferenceEquals(current, dialog))
        {
            current = null;
        }

        // The dialog gives the keyboard back a moment after it has closed. What comes next may want it somewhere else.
        await Dispatcher.Yield(DispatcherPriority.Background);
        return isEnding ? ContentDialogResult.None : answer;
    }

    /// <summary>
    /// A key held down too long after it opened the dialog would go on to press Save in it, and Esc would go on to answer the
    /// next question. And a double-click on a file closes the dialog before the button is up, which would then be a click on the
    /// card behind it.
    /// </summary>
    private async Task<string?> AskForFileAsync(FileDialog dialog)
    {
        // Otherwise the folder stays in use until the app ends, and a USB drive can't be removed.
        dialog.RestoreDirectory = true;

        // The first time. Windows would start in the folder the app runs from, where an update deletes what isn't its own.
        dialog.DefaultDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var owner = window();
        var behind = (UIElement)owner.Content;
        await UntilLetGoAsync();
        if (isEnding)
        {
            return null;
        }

        behind.IsHitTestVisible = false;
        try
        {
            var path = dialog.ShowDialog(owner) == true ? dialog.FileName : null;
            await UntilLetGoAsync();
            return isEnding ? null : path;
        }
        finally
        {
            behind.IsHitTestVisible = true;
        }
    }
}
