namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>Questions that need an answer before the app can go on. The UI thread only.</summary>
public interface IDialogService
{
    /// <summary>Asks what to do with unsaved changes to a quick chat.</summary>
    Task<SaveChoice> AskToSaveAsync();
}
