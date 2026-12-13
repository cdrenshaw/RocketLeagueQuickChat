using RocketLeagueQuickChat.Presentation.Exchange;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>
/// Questions that only the player can answer. A new one takes the place of the one on screen, which then counts as not
/// answered. Once the app is ending nothing is shown, and that counts as not answered too. The UI thread only.
/// </summary>
public interface IDialogService
{
    /// <summary>Asks what to do with unsaved changes to a quick chat.</summary>
    Task<SaveChoice> AskToSaveAsync();

    /// <summary>
    /// Shows the first-run notice until it's accepted or the player leaves. True when it's accepted: the dialog then closes by
    /// itself.
    /// </summary>
    Task<bool> ShowFirstRunAsync(FirstRunNoticeViewModel notice);

    /// <summary>Says that the app goes on in the tray. True when the player would rather exit.</summary>
    Task<bool> ShowCloseNoticeAsync();

    /// <summary>Windows' own dialog. The file to import, or null.</summary>
    Task<string?> AskForImportFileAsync();

    /// <summary>Windows' own dialog, which also asks before a file is overwritten. The file to export to, or null.</summary>
    Task<string?> AskForExportFileAsync(string suggestedName);

    /// <summary>Shows what an import would do. True when the player wants it, the way <paramref name="import"/> says by then.</summary>
    Task<bool> AskToImportAsync(ImportViewModel import);

    /// <summary>The last question before quick chats are deleted for good.</summary>
    Task<ReplaceChoice> AskToReplaceAsync(string question);
}
