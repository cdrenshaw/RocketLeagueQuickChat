using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Exchange;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Settings;

/// <summary>The settings page. Everything on it takes effect as soon as it's changed.</summary>
public sealed class SettingsViewModel : IDisposable
{
    private readonly QuickChatOverview overview;

    public SettingsViewModel(
        QuickChatOverview overview,
        StatusViewModel status,
        GeneralSettingsViewModel general,
        ChatKeysViewModel chatKeys,
        TypingSettingsViewModel typing,
        GameDetectionViewModel gameDetection,
        ExchangeViewModel exchange,
        UpdatesViewModel updates,
        AboutViewModel about)
    {
        ArgumentNullException.ThrowIfNull(overview);
        ArgumentNullException.ThrowIfNull(status);

        this.overview = overview;
        ListensEverywhere = status.ListensEverywhere;
        General = general;
        ChatKeys = chatKeys;
        Typing = typing;
        GameDetection = gameDetection;
        Exchange = exchange;
        Updates = updates;
        About = about;
        overview.Changed += OnOverviewChanged;
        Refresh();
    }

    public GeneralSettingsViewModel General { get; }

    public ChatKeysViewModel ChatKeys { get; }

    /// <summary>The same switch as in the window's menu, so the two can't disagree.</summary>
    public SwitchViewModel ListensEverywhere { get; }

    /// <summary>What that means. Shown beside the switch for as long as it's on.</summary>
    public string ListeningCaution { get; } = StatusText.ListeningCaution;

    public TypingSettingsViewModel Typing { get; }

    public GameDetectionViewModel GameDetection { get; }

    public ExchangeViewModel Exchange { get; }

    public UpdatesViewModel Updates { get; }

    public AboutViewModel About { get; }

    public void Dispose() => overview.Changed -= OnOverviewChanged;

    private void OnOverviewChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var snapshot = overview.Snapshot;
        General.Show(snapshot.Settings);
        ChatKeys.Show(snapshot);
        Typing.Show(snapshot.Settings.Typing);
        GameDetection.Show(snapshot.Settings.GameDetection);
        Updates.Show(snapshot.Settings);
    }
}
