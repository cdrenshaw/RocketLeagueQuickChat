using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Typing;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Settings;

/// <summary>How fast messages are typed.</summary>
public sealed partial class TypingSettingsViewModel
{
    private readonly SettingsService settings;
    private readonly QuickChatOverview overview;
    private readonly ServiceCalls calls;

    public TypingSettingsViewModel(SettingsService settings, QuickChatOverview overview, ServiceCalls calls)
    {
        this.settings = settings;
        this.overview = overview;
        this.calls = calls;
        ChatOpenWait = new TextSettingViewModel(
            text => StoreAsync(() => settings.SetChatOpenWaitAsync(Milliseconds(text), CancellationToken.None)),
            calls);
        BatchPause = new TextSettingViewModel(
            text => StoreAsync(() => settings.SetBatchPauseAsync(Milliseconds(text), CancellationToken.None)),
            calls);
        FastTyping = new SwitchViewModel(SetFastTypingAsync);
    }

    public TextSettingViewModel ChatOpenWait { get; }

    public TextSettingViewModel BatchPause { get; }

    public SwitchViewModel FastTyping { get; }

    internal void Show(TypingSettings stored)
    {
        ChatOpenWait.Show(stored.ChatOpenWaitMs.ToString(CultureInfo.InvariantCulture));
        BatchPause.Show(stored.BatchPauseMs.ToString(CultureInfo.InvariantCulture));
        FastTyping.Show(stored.PressesOnly);
    }

    /// <summary>What isn't a whole number is as wrong as one that's too low, and gets the same answer.</summary>
    private static int Milliseconds(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms) ? ms : -1;

    /// <summary>
    /// After whatever is still being stored: leaving a box to click this stores that box first, and the reset has to win.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ResetAsync()
    {
        await Task.WhenAll(ChatOpenWait.LastChange, BatchPause.LastChange, FastTyping.LastChange);
        if (await calls.TryAsync(() => StoreAsync(() => settings.ResetTypingAsync(CancellationToken.None))))
        {
            // Text that was stored after the reset is what counts then, so the boxes wait for it too.
            await Task.WhenAll(ChatOpenWait.LastChange, BatchPause.LastChange);
            ChatOpenWait.RevertCommand.Execute(null);
            BatchPause.RevertCommand.Execute(null);
        }
    }

    private async Task SetFastTypingAsync(bool isOn)
    {
        _ = await calls.TryAsync(() => settings.SetFastTypingAsync(isOn, CancellationToken.None));
        overview.Refresh();
    }

    private async Task StoreAsync(Func<Task> store)
    {
        await store();
        overview.Refresh();
    }
}
