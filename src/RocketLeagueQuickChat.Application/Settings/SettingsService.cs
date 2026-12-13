using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Settings;

/// <summary>
/// Changes the player's settings. Each change holds the update gate from read to publish, is checked by the Domain, is
/// stored, and only then is published; if storing fails, nothing is published. A change that leaves the settings as they
/// were writes nothing. Each setting is changed on its own, so that two changes made quickly one after the other can't undo
/// each other. Each change moves to the thread pool before it takes the gate, so a caller on the UI thread never
/// runs the database work itself. Each method returns the settings now in use.
/// </summary>
public sealed class SettingsService(ISettingsRepository settings, ActiveConfiguration configuration, ILogger<SettingsService> logger)
{
    public Task<AppSettings> SetEnabledAsync(bool isEnabled, CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { IsEnabled = isEnabled }, "IsEnabled", cancellationToken);

    public Task<AppSettings> SetOnlyWhenGameFocusedAsync(bool onlyWhenGameFocused, CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { OnlyWhenGameFocused = onlyWhenGameFocused }, "OnlyWhenGameFocused", cancellationToken);

    /// <summary>
    /// The key that opens one chat in the game. A chat key can't be another chat's or a quick chat's trigger, and the problem
    /// says whose it is. Resetting it is passing its default (Party: null).
    /// </summary>
    public Task<AppSettings> SetChannelKeyAsync(Channel channel, ushort? key, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { ChannelKeys = Checked(current.WithChannelKey(channel, key)) },
            "ChannelKeys",
            cancellationToken);

    /// <summary>0 to 1000 ms.</summary>
    public Task<AppSettings> SetChatOpenWaitAsync(int ms, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { Typing = Checked(current.Settings.Typing.WithChatOpenWait(ms)) },
            "Typing",
            cancellationToken);

    /// <summary>0 to 1000 ms.</summary>
    public Task<AppSettings> SetBatchPauseAsync(int ms, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { Typing = Checked(current.Settings.Typing.WithBatchPause(ms)) },
            "Typing",
            cancellationToken);

    public Task<AppSettings> SetFastTypingAsync(bool fastTyping, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { Typing = current.Settings.Typing.WithPressesOnly(fastTyping) },
            "Typing",
            cancellationToken);

    public Task<AppSettings> ResetTypingAsync(CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { Typing = TypingSettings.Default }, "Typing", cancellationToken);

    /// <summary>The game's program name, trimmed and checked by the Domain.</summary>
    public Task<AppSettings> SetGameProcessNameAsync(string processName, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { GameDetection = Checked(current.Settings.GameDetection.WithProcessName(processName)) },
            "GameDetection",
            cancellationToken);

    /// <summary>How the game's window title starts, trimmed and checked by the Domain. Empty accepts any title.</summary>
    public Task<AppSettings> SetGameTitlePrefixAsync(string titlePrefix, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { GameDetection = Checked(current.Settings.GameDetection.WithTitlePrefix(titlePrefix)) },
            "GameDetection",
            cancellationToken);

    /// <summary>The player pointed at a window and said that it's the game.</summary>
    public Task<AppSettings> UseAsGameAsync(string processName, string windowTitle, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { GameDetection = Checked(current.Settings.GameDetection.FittedTo(processName, windowTitle)) },
            "GameDetection",
            cancellationToken);

    public Task<AppSettings> ResetGameDetectionAsync(CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { GameDetection = GameDetection.Default }, "GameDetection", cancellationToken);

    public Task<AppSettings> SetThemeAsync(Theme theme, CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { Theme = theme }, "Theme", cancellationToken);

    public Task<AppSettings> SetCheckForUpdatesAsync(bool checkForUpdates, CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { CheckForUpdates = checkForUpdates }, "CheckForUpdates", cancellationToken);

    /// <summary>Records that the player accepted the current <see cref="Disclosure"/>.</summary>
    public Task<AppSettings> AcceptDisclosureAsync(CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { DisclosureAcceptedVersion = Disclosure.CurrentVersion }, "Disclosure", cancellationToken);

    public Task<AppSettings> MarkCloseNoticeShownAsync(CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { CloseNoticeShown = true }, "CloseNotice", cancellationToken);

    /// <summary>The value, or the Domain's problems as a <see cref="UserFacingException"/>, wording and fields unchanged.</summary>
    private static T Checked<T>(Outcome<T> outcome)
        where T : notnull => outcome.IsValid ? outcome.Value : throw new UserFacingException(outcome.Problems);

    /// <summary>
    /// Under the update gate: works out the new settings from the current snapshot (which may throw a
    /// <see cref="UserFacingException"/>), and stores and publishes them unless they equal the old ones.
    /// </summary>
    private async Task<AppSettings> ChangeAsync(
        Func<ConfigurationSnapshot, AppSettings> change,
        string settingName,
        CancellationToken cancellationToken)
    {
        await ThreadPoolHop.Yield();
        using var update = await configuration.BeginUpdateAsync(cancellationToken).ConfigureAwait(false);
        var current = update.Current;
        var changed = change(current);
        if (changed == current.Settings)
        {
            return current.Settings;
        }

        await settings.SaveAsync(changed, cancellationToken).ConfigureAwait(false);
        update.Publish(current with { Settings = changed });
        SettingsLog.Changed(logger, settingName);
        return changed;
    }
}
