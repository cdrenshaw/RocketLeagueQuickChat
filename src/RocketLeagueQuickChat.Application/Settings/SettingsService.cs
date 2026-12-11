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
/// were writes nothing. Each change moves to the thread pool before it takes the gate, so a caller on the UI thread never
/// runs the database work itself. Each method returns the settings now in use.
/// </summary>
public sealed class SettingsService(ISettingsRepository settings, ActiveConfiguration configuration, ILogger<SettingsService> logger)
{
    public Task<AppSettings> SetEnabledAsync(bool isEnabled, CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { IsEnabled = isEnabled }, "IsEnabled", cancellationToken);

    public Task<AppSettings> SetOnlyWhenGameFocusedAsync(bool onlyWhenGameFocused, CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { OnlyWhenGameFocused = onlyWhenGameFocused }, "OnlyWhenGameFocused", cancellationToken);

    /// <summary>
    /// The keys that open each chat in the game. Checked by the Domain, then against the quick chats: a chat key can't be
    /// a quick chat's trigger, and the problem names that quick chat. Resetting one key is passing its default (Party: null).
    /// </summary>
    public Task<AppSettings> SetChannelKeysAsync(ushort all, ushort team, ushort? party, CancellationToken cancellationToken) =>
        ChangeAsync(
            current =>
            {
                var keys = Checked(ChannelKeyBindings.Create(all, team, party));
                var clashes = current.Chats.CheckChannelKeys(keys);
                return clashes.Count > 0 ? throw new UserFacingException(clashes) : current.Settings with { ChannelKeys = keys };
            },
            "ChannelKeys",
            cancellationToken);

    /// <summary>The two waits (0 to 1000 ms, problems on their own fields) and fast typing.</summary>
    public Task<AppSettings> SetTypingAsync(int chatOpenWaitMs, int batchPauseMs, bool fastTyping, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { Typing = Checked(TypingSettings.Create(chatOpenWaitMs, batchPauseMs, pressesOnly: fastTyping)) },
            "Typing",
            cancellationToken);

    public Task<AppSettings> ResetTypingAsync(CancellationToken cancellationToken) =>
        ChangeAsync(current => current.Settings with { Typing = TypingSettings.Default }, "Typing", cancellationToken);

    /// <summary>The game's program name and window title prefix, trimmed and checked by the Domain.</summary>
    public Task<AppSettings> SetGameDetectionAsync(string processName, string titlePrefix, CancellationToken cancellationToken) =>
        ChangeAsync(
            current => current.Settings with { GameDetection = Checked(GameDetection.Create(processName, titlePrefix)) },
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
