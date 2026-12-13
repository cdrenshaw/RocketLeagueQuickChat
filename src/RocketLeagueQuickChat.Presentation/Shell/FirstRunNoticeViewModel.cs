using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Settings;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>The notice the player accepts before any key works. Not accepting it ends the app, which has nothing to do then.</summary>
public sealed partial class FirstRunNoticeViewModel : ObservableObject, IDisposable
{
    public const string NotTickedMessage = "Tick \"I understand\" to continue.";

    private readonly QuickChatOverview overview;
    private readonly SettingsService settings;
    private readonly GeneralSettingsViewModel general;
    private readonly IDialogService dialogs;
    private readonly IAppShell app;
    private readonly ServiceCalls calls;
    private bool isOnScreen;

    public FirstRunNoticeViewModel(
        QuickChatOverview overview,
        SettingsService settings,
        GeneralSettingsViewModel general,
        IDialogService dialogs,
        IAppShell app,
        ServiceCalls calls)
    {
        ArgumentNullException.ThrowIfNull(overview);

        this.overview = overview;
        this.settings = settings;
        this.general = general;
        this.dialogs = dialogs;
        this.app = app;
        this.calls = calls;
        overview.Changed += OnOverviewChanged;
        Refresh();
    }

    [ObservableProperty]
    public partial bool IsNeeded { get; private set; }

    public string Title { get; } = DisclosureText.Title;

    public IReadOnlyList<DisclosureSection> Sections { get; } = DisclosureText.Sections;

    /// <summary>All of it in one, for a screen reader to read when the notice opens.</summary>
    public string SpokenText { get; } =
        string.Join(" ", DisclosureText.Sections.Select(section => $"{section.Heading}: {string.Join(" ", section.Points)}"));

    [ObservableProperty]
    public partial bool IsUnderstood { get; set; }

    [ObservableProperty]
    public partial bool StartsWithWindows { get; set; }

    /// <summary>
    /// Not when it's on already, or the player turned it off in Windows: the notice comes back when its text changes. And not in
    /// a trial run.
    /// </summary>
    [ObservableProperty]
    public partial bool OffersStartWithWindows { get; private set; }

    /// <summary>Why the notice is still there. The bar for messages is behind it.</summary>
    [ObservableProperty]
    public partial string? Problem { get; private set; }

    public void Dispose() => overview.Changed -= OnOverviewChanged;

    /// <summary>Called whenever the window is shown. Does nothing when the notice has been accepted, or is on screen.</summary>
    public async Task ShowAsync()
    {
        if (!IsNeeded || isOnScreen)
        {
            return;
        }

        isOnScreen = true;
        general.Refresh();
        OffersStartWithWindows = general is { CanStartWithWindows: true, IsTurnedOffInWindows: false, StartWithWindows.IsOn: false };
        var isAccepted = await dialogs.ShowFirstRunAsync(this);
        isOnScreen = false;
        if (!isAccepted)
        {
            await app.ExitAsync();
        }
    }

    /// <summary>
    /// It can always be pressed, and says what's missing. Accepting twice changes nothing, and a button that goes gray
    /// meanwhile would lose the keyboard focus.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task AcceptAsync()
    {
        // Gone first, so a screen reader says it again when it's still the same.
        Problem = null;
        if (!IsUnderstood)
        {
            Problem = NotTickedMessage;
            return;
        }

        try
        {
            _ = await settings.AcceptDisclosureAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            Problem = calls.Describe(exception);
            return;
        }

        if (StartsWithWindows)
        {
            general.StartWithWindows.IsOn = true;
        }

        overview.Refresh();
    }

    partial void OnIsUnderstoodChanged(bool value) => Problem = null;

    private void OnOverviewChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh() => IsNeeded = !overview.Snapshot.Settings.IsDisclosureAccepted;
}
