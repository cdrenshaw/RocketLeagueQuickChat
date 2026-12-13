using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>The header: whether the keys work right now and why, the master switch, and the caution for listening in every app.</summary>
public sealed partial class StatusViewModel : ObservableObject, IDisposable
{
    private readonly QuickChatOverview overview;
    private readonly IHotkeySource hotkeys;
    private readonly ITypingStatus typing;
    private readonly CoalescedRefresh refresh;

    public StatusViewModel(
        QuickChatOverview overview,
        IHotkeySource hotkeys,
        ITypingStatus typing,
        SettingsService settings,
        ServiceCalls calls,
        IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(overview);
        ArgumentNullException.ThrowIfNull(hotkeys);
        ArgumentNullException.ThrowIfNull(typing);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(calls);

        this.overview = overview;
        this.hotkeys = hotkeys;
        this.typing = typing;
        Enabled = new SwitchViewModel(isOn => StoreAsync(calls, () => settings.SetEnabledAsync(isOn, CancellationToken.None)));
        ListensEverywhere = new SwitchViewModel(
            isOn => StoreAsync(calls, () => settings.SetOnlyWhenGameFocusedAsync(!isOn, CancellationToken.None)));
        refresh = new CoalescedRefresh(dispatcher, Refresh);

        overview.Changed += OnOverviewChanged;
        hotkeys.StatusChanged += OnStatusChanged;
        typing.Changed += OnTypingChanged;
        Refresh();
    }

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    public partial string Subtitle { get; private set; } = "";

    [ObservableProperty]
    public partial StatusLevel Level { get; private set; }

    /// <summary>
    /// What a screen reader says when the state changes: the title, except while a message is being typed. That takes a
    /// moment, and the state is usually the same after it.
    /// </summary>
    [ObservableProperty]
    public partial string Announcement { get; private set; } = "";

    /// <summary>The state as the tray's menu shows it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrayText))]
    public partial string TrayStatus { get; private set; } = "";

    /// <summary>The tray icon's tooltip.</summary>
    public string TrayText => $"{StatusText.AppName}: {TrayStatus}";

    /// <summary>
    /// What the tray icon looks like. Like <see cref="Announcement"/>, it stays as it is while a message is being typed.
    /// </summary>
    [ObservableProperty]
    public partial StatusLevel TrayLevel { get; private set; }

    /// <summary>The master switch: "Quick chats", on or off.</summary>
    public SwitchViewModel Enabled { get; }

    /// <summary>"Listen in every app". Its caution follows the setting, so it also shows while quick chats are paused.</summary>
    public SwitchViewModel ListensEverywhere { get; }

    /// <summary>What listening in every app means. Shown below the quick chats for as long as that's on.</summary>
    public string ListeningCaution { get; } = StatusText.ListeningCaution;

    public void Dispose()
    {
        overview.Changed -= OnOverviewChanged;
        hotkeys.StatusChanged -= OnStatusChanged;
        typing.Changed -= OnTypingChanged;
    }

    /// <summary>"Only in Rocket League": the way out that the caution offers.</summary>
    [RelayCommand]
    private void ListenOnlyInTheGame() => ListensEverywhere.IsOn = false;

    private async Task StoreAsync(ServiceCalls calls, Func<Task> store)
    {
        _ = await calls.TryAsync(store);
        overview.Refresh();
    }

    private void OnOverviewChanged(object? sender, EventArgs e) => Refresh();

    private void OnStatusChanged(object? sender, HotkeyStatus status) => refresh.Request();

    private void OnTypingChanged(object? sender, TypingRun? run) => refresh.Request();

    private void Refresh()
    {
        var snapshot = overview.Snapshot;
        var run = typing.Current;
        var verdict = hotkeys.Status.Verdict;
        var display = StatusText.Describe(verdict, run, snapshot.Chats.Chats.Count > 0, overview.Readiness);
        Level = display.Level;
        Title = display.Title;
        Subtitle = display.Subtitle;
        TrayStatus = StatusText.DescribeForTray(verdict, display, run);
        if (run is null)
        {
            Announcement = display.Title;
            TrayLevel = display.Level;
        }

        Enabled.Show(snapshot.Settings.IsEnabled);
        ListensEverywhere.Show(!snapshot.Settings.OnlyWhenGameFocused);
    }
}
