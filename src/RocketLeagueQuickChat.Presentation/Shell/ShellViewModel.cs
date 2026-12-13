using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Activity;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Exchange;
using RocketLeagueQuickChat.Presentation.Settings;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>Everything the window and the tray icon show.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private readonly QuickChatOverview overview;
    private readonly CloseNotice closeNotice;
    private readonly IAppShell app;
    private bool isClosing;
    private bool isExiting;

    public ShellViewModel(
        QuickChatOverview overview,
        StatusViewModel status,
        FirstRunNoticeViewModel firstRun,
        QuickChatListViewModel quickChats,
        UndoDeleteViewModel undo,
        ExchangeViewModel exchange,
        SettingsViewModel settings,
        NoticeViewModel notice,
        ActivityViewModel activity,
        CloseNotice closeNotice,
        IAppShell app)
    {
        ArgumentNullException.ThrowIfNull(quickChats);
        ArgumentNullException.ThrowIfNull(exchange);
        ArgumentNullException.ThrowIfNull(settings);

        this.overview = overview;
        this.closeNotice = closeNotice;
        this.app = app;
        Status = status;
        FirstRun = firstRun;
        QuickChats = quickChats;
        Undo = undo;
        Exchange = exchange;
        Settings = settings;
        Notice = notice;
        Activity = activity;
        quickChats.ChannelKeyWanted += OnChannelKeyWanted;
        quickChats.AskingToSave += OnAskingToSave;
        exchange.Imported += OnImported;
        settings.ChatKeys.PickedForEditor += OnChannelKeyPicked;
        settings.Updates.RestartWanted += OnRestartWanted;
    }

    public StatusViewModel Status { get; }

    public FirstRunNoticeViewModel FirstRun { get; }

    public QuickChatListViewModel QuickChats { get; }

    public UndoDeleteViewModel Undo { get; }

    public ExchangeViewModel Exchange { get; }

    public SettingsViewModel Settings { get; }

    public NoticeViewModel Notice { get; }

    public ActivityViewModel Activity { get; }

    /// <summary>
    /// Which page is on screen. Going to the settings leaves the editor open with everything in it, so nothing is asked: "Set
    /// the key" has to lead there and back.
    /// </summary>
    [ObservableProperty]
    public partial ShellPage Page { get; set; }

    public void Dispose()
    {
        QuickChats.ChannelKeyWanted -= OnChannelKeyWanted;
        QuickChats.AskingToSave -= OnAskingToSave;
        Exchange.Imported -= OnImported;
        Settings.ChatKeys.PickedForEditor -= OnChannelKeyPicked;
        Settings.Updates.RestartWanted -= OnRestartWanted;
    }

    /// <summary>
    /// After startup, and each time the player comes back to the window: they may have closed the app that held a key, changed
    /// the keyboard layout, or been in Task Manager.
    /// </summary>
    public Task RefreshAsync()
    {
        overview.Refresh();
        Settings.General.Refresh();
        return overview.CheckKeysAsync();
    }

    /// <summary>
    /// The player closes the window. What's unsaved is asked about first, and the first time they learn that the app goes on
    /// without a window.
    /// </summary>
    public async Task<WindowClosing> CloseAsync()
    {
        if (FirstRun.IsNeeded)
        {
            return WindowClosing.Exit;
        }

        // Something is being asked already, and Windows' own dialog needs the window it belongs to. It may be minimized.
        if (isClosing || Exchange.IsChoosingFile || QuickChats.IsAsking)
        {
            app.ShowWindow();
            return WindowClosing.Stay;
        }

        isClosing = true;
        try
        {
            if (!await QuickChats.TryCloseEditorAsync())
            {
                return WindowClosing.Stay;
            }

            // An import goes on without the window, and its questions wait there. The notice would take their place.
            if (isExiting || Exchange.IsBusy || !closeNotice.IsDue)
            {
                return WindowClosing.Hide;
            }

            // A window can be closed while it's minimized, and then nobody would see the notice.
            app.ShowWindow();
            return await closeNotice.ShowAsync() ? WindowClosing.Exit : WindowClosing.Hide;
        }
        finally
        {
            isClosing = false;
        }
    }

    [RelayCommand]
    private void ShowQuickChats() => GoTo(ShellPage.QuickChats);

    [RelayCommand]
    private void ShowSettings() => GoTo(ShellPage.Settings);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AddAsync()
    {
        GoTo(ShellPage.QuickChats);
        return QuickChats.AddCommand.ExecuteAsync(null);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AddExamplesAsync()
    {
        GoTo(ShellPage.QuickChats);
        return QuickChats.AddExamplesCommand.ExecuteAsync(null);
    }

    /// <summary>
    /// Only what's on screen is saved: on the settings page there is nothing to save. While the player is asked whether to
    /// save, only their answer counts.
    /// </summary>
    [RelayCommand]
    private void Save()
    {
        if (Page == ShellPage.QuickChats && !QuickChats.IsAsking)
        {
            QuickChats.Editor?.SaveCommand.Execute(null);
        }
    }

    [RelayCommand]
    private void Open() => app.ShowWindow();

    [RelayCommand]
    private Task ExitAsync() => LeaveAsync(toUpdate: false);

    /// <summary>
    /// An import or export that is being written is finished first. That can take a while on a slow drive, and the window can be
    /// used meanwhile, so the player is asked about unsaved changes after it. If they were already being asked, that answer
    /// counts here too.
    /// </summary>
    /// <param name="toUpdate">Install the update that is ready, and come back.</param>
    private async Task LeaveAsync(bool toUpdate)
    {
        // Windows' own dialog is in front of the window, so nothing else can be answered before it.
        if (Exchange.IsChoosingFile)
        {
            app.ShowWindow();
            return;
        }

        if (QuickChats is { IsAsking: true, Editor.IsDirty: true })
        {
            app.ShowWindow();
        }

        isExiting = true;
        try
        {
            await Exchange.FinishWritingAsync();
            if (!await QuickChats.FinishClosingEditorAsync() || !await QuickChats.TryCloseEditorAsync())
            {
                return;
            }

            // Last, so that an update isn't still asked for when the player decides to stay.
            if (toUpdate && !await Settings.Updates.RequestRestartAsync())
            {
                // It may have been asked for in the tray's menu, and the window says why not.
                app.ShowWindow();
                return;
            }

            await app.ExitAsync();
        }
        finally
        {
            isExiting = false;
        }
    }

    /// <summary>
    /// Not while a question about the editor is on screen. The question takes the window's shortcuts away, so this is only for
    /// whatever gets past it.
    /// </summary>
    private void GoTo(ShellPage page)
    {
        if (!QuickChats.IsAsking)
        {
            Page = page;
        }
    }

    partial void OnPageChanged(ShellPage value)
    {
        if (value != ShellPage.Settings)
        {
            Settings.ChatKeys.StopAsking();
        }
    }

    private async void OnRestartWanted(object? sender, EventArgs e) => await LeaveAsync(toUpdate: true);

    private void OnChannelKeyWanted(object? sender, Channel channel)
    {
        GoTo(ShellPage.Settings);
        if (Page == ShellPage.Settings)
        {
            Settings.ChatKeys.Ask(channel);
        }
    }

    /// <summary>
    /// Unsaved changes are asked about beside what they were made to, whichever page is on screen, and where the player can see
    /// it: the window may be minimized or in the tray. <see cref="GoTo"/> would refuse, because the question counts already.
    /// </summary>
    private void OnAskingToSave(object? sender, EventArgs e)
    {
        Page = ShellPage.QuickChats;
        app.ShowWindow();
    }

    private void OnImported(object? sender, Guid first)
    {
        GoTo(ShellPage.QuickChats);
        QuickChats.Focus(first);
    }

    private void OnChannelKeyPicked(object? sender, EventArgs e) => GoTo(ShellPage.QuickChats);
}
