using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>The notice the player accepts before any key works.</summary>
public sealed partial class FirstRunNoticeViewModel : ObservableObject, IDisposable
{
    private readonly QuickChatOverview overview;
    private readonly SettingsService settings;
    private readonly ServiceCalls calls;

    public FirstRunNoticeViewModel(QuickChatOverview overview, SettingsService settings, ServiceCalls calls)
    {
        ArgumentNullException.ThrowIfNull(overview);

        this.overview = overview;
        this.settings = settings;
        this.calls = calls;
        overview.Changed += OnOverviewChanged;
        Refresh();
    }

    [ObservableProperty]
    public partial bool IsNeeded { get; private set; }

    public string Title { get; } = DisclosureText.Title;

    public IReadOnlyList<DisclosureSection> Sections { get; } = DisclosureText.Sections;

    public void Dispose() => overview.Changed -= OnOverviewChanged;

    /// <summary>Accepting twice changes nothing, and a button that goes gray meanwhile would lose the keyboard focus.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task AcceptAsync()
    {
        _ = await calls.TryAsync(() => settings.AcceptDisclosureAsync(CancellationToken.None));
        overview.Refresh();
    }

    private void OnOverviewChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh() => IsNeeded = !overview.Snapshot.Settings.IsDisclosureAccepted;
}
