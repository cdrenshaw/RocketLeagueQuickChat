using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Settings;

/// <summary>Start with Windows, and how the app looks.</summary>
public sealed partial class GeneralSettingsViewModel : ObservableObject
{
    public const string StartupAppsPage = "ms-settings:startupapps";

    private readonly AutostartService autostart;
    private readonly SettingsService settings;
    private readonly QuickChatOverview overview;
    private readonly IThemeSwitcher themes;
    private readonly IShellLauncher launcher;
    private readonly ServiceCalls calls;

    public GeneralSettingsViewModel(
        AutostartService autostart,
        SettingsService settings,
        QuickChatOverview overview,
        IThemeSwitcher themes,
        IShellLauncher launcher,
        ServiceCalls calls,
        AppInfo app)
    {
        ArgumentNullException.ThrowIfNull(app);

        this.autostart = autostart;
        this.settings = settings;
        this.overview = overview;
        this.themes = themes;
        this.launcher = launcher;
        this.calls = calls;
        CanStartWithWindows = !app.IsTrialRun;
        StartWithWindows = new SwitchViewModel(SetStartWithWindowsAsync);
        ThemeChoice = new ChoiceViewModel<Theme>(Theme.System, SetThemeAsync);
    }

    /// <summary>
    /// Windows has one entry for this app, and it belongs to the copy the player really uses. A trial run neither changes it nor
    /// offers to.
    /// </summary>
    public bool CanStartWithWindows { get; }

    public SwitchViewModel StartWithWindows { get; }

    /// <summary>The entry is there, but the player turned it off in Windows. Only they can turn it on again, and only there.</summary>
    [ObservableProperty]
    public partial bool IsTurnedOffInWindows { get; private set; }

    public ChoiceViewModel<Theme> ThemeChoice { get; }

    /// <summary>Reads Windows' side again. The player may have been in Task Manager meanwhile.</summary>
    internal void Refresh()
    {
        if (!CanStartWithWindows)
        {
            return;
        }

        var state = autostart.GetState();
        StartWithWindows.Show(state == AutostartState.On);
        IsTurnedOffInWindows = state == AutostartState.DisabledInTaskManager;
    }

    internal void Show(AppSettings stored) => ThemeChoice.Show(stored.Theme);

    /// <summary>
    /// On the thread pool even though it's quick: a switch that has to go back must do that after the click is over, or WPF
    /// overwrites it.
    /// </summary>
    private async Task SetStartWithWindowsAsync(bool isOn)
    {
        if (!CanStartWithWindows)
        {
            return;
        }

        _ = await calls.TryAsync(() => Task.Run(() => autostart.SetEnabled(isOn)));
        Refresh();
    }

    private async Task SetThemeAsync(Theme theme)
    {
        if (await calls.TryAsync(() => settings.SetThemeAsync(theme, CancellationToken.None)))
        {
            themes.Use(theme);
        }

        overview.Refresh();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenStartupAppsAsync() => _ = await calls.TryAsync(() => launcher.OpenAsync(StartupAppsPage));
}
