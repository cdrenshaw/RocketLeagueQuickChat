using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Presentation.Activity;
using RocketLeagueQuickChat.Presentation.Chats;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>Everything the window and the tray icon show.</summary>
public sealed partial class ShellViewModel(
    QuickChatOverview overview,
    StatusViewModel status,
    FirstRunNoticeViewModel firstRun,
    QuickChatListViewModel quickChats,
    UndoDeleteViewModel undo,
    NoticeViewModel notice,
    ActivityViewModel activity,
    IAppShell app) : ObservableObject
{
    public StatusViewModel Status { get; } = status;

    public FirstRunNoticeViewModel FirstRun { get; } = firstRun;

    public QuickChatListViewModel QuickChats { get; } = quickChats;

    public UndoDeleteViewModel Undo { get; } = undo;

    public NoticeViewModel Notice { get; } = notice;

    public ActivityViewModel Activity { get; } = activity;

    /// <summary>
    /// After startup, and each time the player comes back to the window: they may have closed the app that held a key, or
    /// changed the keyboard layout.
    /// </summary>
    public Task RefreshAsync()
    {
        overview.Refresh();
        return overview.CheckKeysAsync();
    }

    [RelayCommand]
    private void Open() => app.ShowWindow();

    /// <summary>
    /// The player may be asked about unsaved changes first, so the window has to be there for that. If they were already being
    /// asked, that answer counts here too.
    /// </summary>
    [RelayCommand]
    private async Task ExitAsync()
    {
        if (QuickChats.Editor is { IsDirty: true })
        {
            app.ShowWindow();
        }

        if (await QuickChats.FinishClosingEditorAsync() && await QuickChats.TryCloseEditorAsync())
        {
            await app.ExitAsync();
        }
    }
}
