using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Activity;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Settings;

namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>Everything the window and the tray icon show.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private readonly QuickChatOverview overview;
    private readonly IAppShell app;

    public ShellViewModel(
        QuickChatOverview overview,
        StatusViewModel status,
        FirstRunNoticeViewModel firstRun,
        QuickChatListViewModel quickChats,
        UndoDeleteViewModel undo,
        SettingsViewModel settings,
        NoticeViewModel notice,
        ActivityViewModel activity,
        IAppShell app)
    {
        ArgumentNullException.ThrowIfNull(quickChats);
        ArgumentNullException.ThrowIfNull(settings);

        this.overview = overview;
        this.app = app;
        Status = status;
        FirstRun = firstRun;
        QuickChats = quickChats;
        Undo = undo;
        Settings = settings;
        Notice = notice;
        Activity = activity;
        quickChats.ChannelKeyWanted += OnChannelKeyWanted;
        settings.ChatKeys.PickedForEditor += OnChannelKeyPicked;
    }

    public StatusViewModel Status { get; }

    public FirstRunNoticeViewModel FirstRun { get; }

    public QuickChatListViewModel QuickChats { get; }

    public UndoDeleteViewModel Undo { get; }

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
        Settings.ChatKeys.PickedForEditor -= OnChannelKeyPicked;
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
    /// Before the window closes or the app ends. Unsaved changes are asked about beside what they were made to, whichever page
    /// is on screen. False when the player wants to go on editing.
    /// </summary>
    public Task<bool> TryLeaveAsync()
    {
        if (QuickChats.Editor is { IsDirty: true })
        {
            Page = ShellPage.QuickChats;
        }

        return QuickChats.TryCloseEditorAsync();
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

    /// <summary>
    /// The player may be asked about unsaved changes first, so the window has to be there for that. If they were already being
    /// asked, that answer counts here too.
    /// </summary>
    [RelayCommand]
    private async Task ExitAsync()
    {
        if (QuickChats.Editor is { IsDirty: true })
        {
            app.ShowWindow();
        }

        if (await QuickChats.FinishClosingEditorAsync() && await TryLeaveAsync())
        {
            await app.ExitAsync();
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

    private void OnChannelKeyWanted(object? sender, Channel channel)
    {
        GoTo(ShellPage.Settings);
        if (Page == ShellPage.Settings)
        {
            Settings.ChatKeys.Ask(channel);
        }
    }

    private void OnChannelKeyPicked(object? sender, EventArgs e) => GoTo(ShellPage.QuickChats);
}
