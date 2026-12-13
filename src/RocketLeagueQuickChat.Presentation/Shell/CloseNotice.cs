using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>Tells the player that closing the window doesn't end the app. Once ever.</summary>
public sealed class CloseNotice(QuickChatOverview overview, SettingsService settings, IDialogService dialogs, ServiceCalls calls)
{
    /// <summary>The player hasn't seen it yet.</summary>
    internal bool IsDue => !overview.Snapshot.Settings.CloseNoticeShown;

    /// <summary>True when the player would rather exit.</summary>
    internal async Task<bool> ShowAsync()
    {
        var wantsToExit = await dialogs.ShowCloseNoticeAsync();
        _ = await calls.TryAsync(() => settings.MarkCloseNoticeShownAsync(CancellationToken.None));
        overview.Refresh();
        return wantsToExit;
    }
}
