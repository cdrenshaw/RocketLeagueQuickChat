using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Settings;

/// <summary>Which version this is, whether there is a newer one, and installing it.</summary>
public sealed partial class UpdatesViewModel : ObservableObject, IDisposable
{
    private readonly UpdateCoordinator updates;
    private readonly SettingsService settings;
    private readonly QuickChatOverview overview;
    private readonly ServiceCalls calls;
    private readonly CoalescedRefresh refresh;

    public UpdatesViewModel(
        UpdateCoordinator updates,
        SettingsService settings,
        QuickChatOverview overview,
        ServiceCalls calls,
        IUiDispatcher dispatcher,
        AppInfo app)
    {
        ArgumentNullException.ThrowIfNull(updates);
        ArgumentNullException.ThrowIfNull(app);

        this.updates = updates;
        this.settings = settings;
        this.overview = overview;
        this.calls = calls;
        Version = $"Version {app.Version}";
        IsAvailable = updates.State.Status != UpdateStatus.Unsupported;
        ChecksAutomatically = new SwitchViewModel(SetChecksAutomaticallyAsync);
        refresh = new CoalescedRefresh(dispatcher, Refresh);
        updates.StateChanged += OnStateChanged;
        Refresh();
    }

    /// <summary>The player wants the new version now. The app has to end for that, so whoever can do that listens.</summary>
    public event EventHandler? RestartWanted;

    public string Version { get; }

    /// <summary>False in a copy that can't update itself, such as one built from source.</summary>
    public bool IsAvailable { get; }

    /// <summary>Where things stand, in a sentence.</summary>
    [ObservableProperty]
    public partial string Status { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsChecking { get; private set; }

    /// <summary>A newer version is downloaded and can be installed.</summary>
    [ObservableProperty]
    public partial bool IsReady { get; private set; }

    public SwitchViewModel ChecksAutomatically { get; }

    public void Dispose() => updates.StateChanged -= OnStateChanged;

    internal void Show(AppSettings stored) => ChecksAutomatically.Show(stored.CheckForUpdates);

    /// <summary>
    /// Has the update installed when the app ends, which the caller sees to right after this. Whether it worked. If not, the
    /// notice says why.
    /// </summary>
    internal Task<bool> RequestRestartAsync() => calls.TryAsync(() =>
    {
        updates.RequestRestartToUpdate();
        return Task.CompletedTask;
    });

    internal static string Describe(UpdateState state) => state.Status switch
    {
        UpdateStatus.Unsupported => "This copy doesn't update itself. New versions are on GitHub.",
        UpdateStatus.Idle => "Not checked yet.",
        UpdateStatus.Checking => "Checking for updates…",
        UpdateStatus.UpToDate => "You have the latest version.",
        UpdateStatus.Failed => "The last check failed.",
        UpdateStatus.Ready => $"Version {state.ReadyVersion} is ready. It's installed the next time the app starts.",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state.Status, null),
    };

    /// <summary>A second click joins the check that runs.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task CheckNowAsync() => _ = await calls.TryAsync(async () =>
    {
        try
        {
            _ = await updates.CheckNowAsync(CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            // The app is ending.
        }
    });

    [RelayCommand]
    private void Restart() => RestartWanted?.Invoke(this, EventArgs.Empty);

    private async Task SetChecksAutomaticallyAsync(bool isOn)
    {
        _ = await calls.TryAsync(() => settings.SetCheckForUpdatesAsync(isOn, CancellationToken.None));
        overview.Refresh();
    }

    private void OnStateChanged(object? sender, UpdateState state) => refresh.Request();

    private void Refresh()
    {
        var state = updates.State;
        Status = Describe(state);
        IsChecking = state.Status == UpdateStatus.Checking;
        IsReady = state.Status == UpdateStatus.Ready;
    }
}
