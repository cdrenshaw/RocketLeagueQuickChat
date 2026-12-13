using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Settings;

/// <summary>How the app recognizes the game, for the day the game changes its program or its window.</summary>
public sealed partial class GameDetectionViewModel : ObservableObject, IDisposable
{
    private readonly IForegroundMonitor foreground;
    private readonly SettingsService settings;
    private readonly QuickChatOverview overview;
    private readonly ServiceCalls calls;
    private readonly CoalescedRefresh refresh;
    private ForegroundWindow lastWindow = ForegroundWindow.None;

    public GameDetectionViewModel(
        IForegroundMonitor foreground,
        SettingsService settings,
        QuickChatOverview overview,
        ServiceCalls calls,
        IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(foreground);

        this.foreground = foreground;
        this.settings = settings;
        this.overview = overview;
        this.calls = calls;
        ProcessName = new TextSettingViewModel(
            text => StoreAsync(() => settings.SetGameProcessNameAsync(text, CancellationToken.None)),
            calls);
        TitlePrefix = new TextSettingViewModel(
            text => StoreAsync(() => settings.SetGameTitlePrefixAsync(text, CancellationToken.None)),
            calls);
        refresh = new CoalescedRefresh(dispatcher, ShowLastWindow);
        foreground.Changed += OnForegroundChanged;
    }

    public TextSettingViewModel ProcessName { get; }

    public TextSettingViewModel TitlePrefix { get; }

    /// <summary>The player has used another window since the app started.</summary>
    [ObservableProperty]
    public partial bool HasLastWindow { get; private set; }

    /// <summary>"RocketLeague.exe".</summary>
    [ObservableProperty]
    public partial string LastProgram { get; private set; } = "";

    /// <summary>The title as it is now, or what stands for it when there is none.</summary>
    [ObservableProperty]
    public partial string LastTitle { get; private set; } = "";

    /// <summary>
    /// Only to look at: nothing is recognized by it. If the game ever changes, someone who asks for help can say what it is now.
    /// </summary>
    [ObservableProperty]
    public partial string LastClass { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastVerdict))]
    public partial bool IsLastWindowTheGame { get; private set; }

    public string LastVerdict => IsLastWindowTheGame ? "Recognized as Rocket League" : "Not recognized as Rocket League";

    public void Dispose() => foreground.Changed -= OnForegroundChanged;

    internal void Show(GameDetection stored)
    {
        ProcessName.Show(stored.ProcessName);
        TitlePrefix.Show(stored.TitlePrefix);
        ShowLastWindow();
    }

    private void OnForegroundChanged(object? sender, ForegroundWindow window) => refresh.Request();

    /// <summary>
    /// Whether it's the game is worked out here rather than taken from the window: the input thread looks at the window again
    /// only a moment after the settings change.
    /// </summary>
    private void ShowLastWindow()
    {
        lastWindow = foreground.LastOtherWindow;
        LastProgram = lastWindow.ExeName;
        LastTitle = lastWindow.Title.Length > 0 ? lastWindow.Title : "No title";
        LastClass = lastWindow.ClassName;
        IsLastWindowTheGame = overview.Snapshot.Settings.GameDetection.Matches(lastWindow.ExeName, lastWindow.Title);
        HasLastWindow = lastWindow.Handle != 0;
    }

    /// <summary>The window on screen here, even if another one has come to the front since.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task UseLastWindowAsync()
    {
        if (HasLastWindow)
        {
            var window = lastWindow;
            await ReplaceAsync(() => settings.UseAsGameAsync(window.ExeName, window.Title, CancellationToken.None));
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ResetAsync() => ReplaceAsync(() => settings.ResetGameDetectionAsync(CancellationToken.None));

    /// <summary>
    /// After whatever is still being stored: leaving a box to click the button stores that box first, and the button has to win.
    /// </summary>
    private async Task ReplaceAsync(Func<Task> store)
    {
        await Task.WhenAll(ProcessName.LastChange, TitlePrefix.LastChange);
        if (await calls.TryAsync(() => StoreAsync(store)))
        {
            // Text that was stored after that is what counts then, so the boxes wait for it too.
            await Task.WhenAll(ProcessName.LastChange, TitlePrefix.LastChange);
            ProcessName.RevertCommand.Execute(null);
            TitlePrefix.RevertCommand.Execute(null);
        }
    }

    private async Task StoreAsync(Func<Task> store)
    {
        await store();
        overview.Refresh();
    }
}
