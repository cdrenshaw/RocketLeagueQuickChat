using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

/// <summary>Maps the settings to the one row and back. Reading never throws for row content.</summary>
internal static class SettingsMapper
{
    // The same names as SettingsService's setting names, so the two logs read alike.
    public const string ChannelKeysPart = "ChannelKeys";
    public const string TypingPart = "Typing";
    public const string GameDetectionPart = "GameDetection";
    public const string ThemePart = "Theme";
    public const string DisclosurePart = "Disclosure";

    public static SettingsRow ToRow(AppSettings settings)
    {
        var row = new SettingsRow { Id = SettingsRow.SingleId };
        CopyTo(settings, row);
        return row;
    }

    public static void CopyTo(AppSettings settings, SettingsRow row)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(row);
        row.IsEnabled = settings.IsEnabled;
        row.OnlyWhenGameFocused = settings.OnlyWhenGameFocused;
        row.AllChatKey = settings.ChannelKeys.All;
        row.TeamChatKey = settings.ChannelKeys.Team;
        row.PartyChatKey = settings.ChannelKeys.Party;
        row.ChatOpenWaitMs = settings.Typing.ChatOpenWaitMs;
        row.BatchPauseMs = settings.Typing.BatchPauseMs;
        row.PressesOnly = settings.Typing.PressesOnly;
        row.GameProcessName = settings.GameDetection.ProcessName;
        row.GameTitlePrefix = settings.GameDetection.TitlePrefix;
        row.Theme = StoredCodes.ThemeCode(settings.Theme);
        row.CheckForUpdates = settings.CheckForUpdates;
        row.DisclosureAcceptedVersion = settings.DisclosureAcceptedVersion;
        row.CloseNoticeShown = settings.CloseNoticeShown;
    }

    public static Stored FromRow(SettingsRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        List<string> reset = [];

        var keys = IsKey(row.AllChatKey) && IsKey(row.TeamChatKey) && (row.PartyChatKey is null || IsKey(row.PartyChatKey.Value))
            && ChannelKeyBindings.Create((ushort)row.AllChatKey, (ushort)row.TeamChatKey, (ushort?)row.PartyChatKey) is { IsValid: true } k
                ? k.Value
                : Reset(ChannelKeyBindings.Default, ChannelKeysPart);

        var typing = IsInt(row.ChatOpenWaitMs) && IsInt(row.BatchPauseMs)
            && TypingSettings.Create((int)row.ChatOpenWaitMs, (int)row.BatchPauseMs, row.PressesOnly) is { IsValid: true } t
                ? t.Value
                : Reset(TypingSettings.Default, TypingPart);

        var game = GameDetection.Create(row.GameProcessName, row.GameTitlePrefix) is { IsValid: true } g
            ? g.Value
            : Reset(GameDetection.Default, GameDetectionPart);

        var theme = StoredCodes.ThemeFrom(row.Theme) ?? Reset(Theme.System, ThemePart);
        var disclosure = row.DisclosureAcceptedVersion is >= 0 and <= int.MaxValue
            ? (int)row.DisclosureAcceptedVersion
            : Reset(0, DisclosurePart);

        var settings = AppSettings.Default with
        {
            IsEnabled = row.IsEnabled,
            OnlyWhenGameFocused = row.OnlyWhenGameFocused,
            ChannelKeys = keys,
            Typing = typing,
            GameDetection = game,
            Theme = theme,
            CheckForUpdates = row.CheckForUpdates,
            DisclosureAcceptedVersion = disclosure,
            CloseNoticeShown = row.CloseNoticeShown,
        };
        return new Stored(settings, reset);

        T Reset<T>(T fallback, string part)
        {
            reset.Add(part);
            return fallback;
        }
    }

    private static bool IsKey(long value) => value is >= 0 and <= ushort.MaxValue;

    private static bool IsInt(long value) => value is >= int.MinValue and <= int.MaxValue;

    /// <summary>The settings read from the row, and the parts that fell back to their defaults.</summary>
    internal sealed record Stored(AppSettings Settings, IReadOnlyList<string> ResetParts);
}
