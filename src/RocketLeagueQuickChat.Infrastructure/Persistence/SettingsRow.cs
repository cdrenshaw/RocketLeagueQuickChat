namespace RocketLeagueQuickChat.Infrastructure.Persistence;

/// <summary>The one row of the Settings table. Integer columns are long so any stored value reads.</summary>
internal sealed class SettingsRow
{
    public const int SingleId = 1;

    public int Id { get; set; }

    public bool IsEnabled { get; set; }

    public bool OnlyWhenGameFocused { get; set; }

    public long AllChatKey { get; set; }

    public long TeamChatKey { get; set; }

    public long? PartyChatKey { get; set; }

    public long ChatOpenWaitMs { get; set; }

    public long BatchPauseMs { get; set; }

    public bool PressesOnly { get; set; }

    public string GameProcessName { get; set; } = "";

    public string GameTitlePrefix { get; set; } = "";

    public long Theme { get; set; }

    public bool CheckForUpdates { get; set; }

    public long DisclosureAcceptedVersion { get; set; }

    public bool CloseNoticeShown { get; set; }
}
