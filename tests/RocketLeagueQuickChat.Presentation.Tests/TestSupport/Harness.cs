using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Settings;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Activity;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Exchange;
using RocketLeagueQuickChat.Presentation.Settings;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

/// <summary>
/// Every view model over the real services and in-memory ports. What other threads post waits in <see cref="Ui"/> until the
/// test runs it. A test with calls that overlap runs in <see cref="UiThread"/>.
/// </summary>
internal sealed class Harness : IDisposable
{
    private readonly AppInfo info;
    private readonly Lazy<UpdateCoordinator> updates;

    private Harness(bool isTrialRun)
    {
        info = Info with { IsTrialRun = isTrialRun };
        Feed = new ActivityFeed(Time, NullLogger<ActivityFeed>.Instance);
        Service = new QuickChatService(Repository, Configuration, Hotkeys, NullLogger<QuickChatService>.Instance);
        Settings = new SettingsService(SettingsRepository, Configuration, NullLogger<SettingsService>.Instance);
        updates = new Lazy<UpdateCoordinator>(
            () => new UpdateCoordinator(UpdateSource, Configuration, Typing, Time, NullLogger<UpdateCoordinator>.Instance));
    }

    public static AppInfo Info { get; } = new(
        "1.2.3",
        @"C:\RLQC\data",
        @"C:\RLQC\data\logs",
        @"C:\RLQC\LICENSE.txt",
        @"C:\RLQC\THIRD-PARTY-NOTICES.txt",
        "https://example.com/rlqc",
        IsTrialRun: false);

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));

    public QueuedDispatcher Ui { get; } = new();

    public FakeQuickChatRepository Repository { get; } = new();

    public FakeSettingsRepository SettingsRepository { get; } = new();

    public FakeHotkeySource Hotkeys { get; } = new();

    public FakeForegroundMonitor Foreground { get; } = new();

    public FakeTypingStatus Typing { get; } = new();

    public FakeKeyboardLayoutMapper Layouts { get; } = new(new FakeKeyLayout());

    public FakeQuickChatExchange Files { get; } = new();

    public FakeDialogs Dialogs { get; } = new();

    public FakeAppShell App { get; } = new();

    public FakeAutostart Autostart { get; } = new();

    public FakeThemeSwitcher Themes { get; } = new();

    public FakeShellLauncher Launcher { get; } = new();

    public FakeUpdateService UpdateSource { get; } = new();

    /// <summary>It reads <see cref="UpdateSource"/> once, when the view models are made.</summary>
    public UpdateCoordinator Updates => updates.Value;

    public ActiveConfiguration Configuration { get; } = new();

    public ActivityFeed Feed { get; }

    public QuickChatService Service { get; }

    public SettingsService Settings { get; }

    public ListLogger<ServiceCalls> CallsLog { get; } = new();

    public ListLogger<QuickChatOverview> OverviewLog { get; } = new();

    public ListLogger<KeyRecorderViewModel> RecorderLog { get; } = new();

    public NoticeViewModel Notice { get; private set; } = null!;

    public QuickChatOverview Overview { get; private set; } = null!;

    public StatusViewModel Status { get; private set; } = null!;

    public FirstRunNoticeViewModel FirstRun { get; private set; } = null!;

    public UndoDeleteViewModel Undo { get; private set; } = null!;

    public QuickChatListViewModel List { get; private set; } = null!;

    public ExchangeViewModel Exchange { get; private set; } = null!;

    public ActivityViewModel Activity { get; private set; } = null!;

    public SettingsViewModel Page { get; private set; } = null!;

    public ShellViewModel Shell { get; private set; } = null!;

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public IReadOnlyList<QuickChat> Stored => Repository.Stored;

    /// <summary>Setup is finished, and these are the quick chats.</summary>
    public static Task<Harness> StartAsync(params QuickChat[] chats) => StartAsync(TestChats.Settings, chats);

    public static Task<Harness> StartAsync(AppSettings settings, params QuickChat[] chats) => StartAsync(isTrialRun: false, settings, chats);

    public static Task<Harness> StartAsync(bool isTrialRun, AppSettings settings, params QuickChat[] chats) =>
        StartAsync(isTrialRun, _ => { }, settings, chats);

    /// <param name="arrangeUpdates">What the updater knows before the app starts.</param>
    public static Task<Harness> StartAsync(Action<FakeUpdateService> arrangeUpdates, params QuickChat[] chats) =>
        StartAsync(isTrialRun: false, arrangeUpdates, TestChats.Settings, chats);

    private static async Task<Harness> StartAsync(
        bool isTrialRun,
        Action<FakeUpdateService> arrangeUpdates,
        AppSettings settings,
        params QuickChat[] chats)
    {
        var harness = new Harness(isTrialRun);
        arrangeUpdates(harness.UpdateSource);
        harness.SettingsRepository.Stored = settings;
        harness.Repository.Seed(chats);
        await harness.LoadAsync();
        harness.Compose();
        return harness;
    }

    /// <summary>Reads what is stored, as the app does when it starts.</summary>
    public Task LoadAsync() => new ConfigurationLoader(
        SettingsRepository, Repository, Configuration, Feed, NullLogger<ConfigurationLoader>.Instance).LoadAsync(Token);

    public QuickChatCardViewModel Card(string message) => List.Cards.Single(c => c.Message == message);

    /// <summary>Opens the editor on a quick chat, as a click on its card does.</summary>
    public async Task<QuickChatEditorViewModel> EditAsync(string message)
    {
        await Card(message).EditCommand.ExecuteAsync(null);
        return List.Editor!;
    }

    public async Task<QuickChatEditorViewModel> AddAsync()
    {
        await List.AddCommand.ExecuteAsync(null);
        return List.Editor!;
    }

    public void Dispose()
    {
        Shell.Dispose();
        Page.Dispose();
        Page.Updates.Dispose();
        Updates.Dispose();
        Page.GameDetection.Dispose();
        Page.ChatKeys.Dispose();
        Activity.Dispose();
        List.Dispose();
        Undo.Dispose();
        FirstRun.Dispose();
        Status.Dispose();
        Overview.Dispose();
        Notice.Dispose();
        Configuration.Dispose();
    }

    private void Compose()
    {
        Notice = new NoticeViewModel(Time, Ui);
        var calls = new ServiceCalls(Notice, CallsLog);
        Overview = new QuickChatOverview(Configuration, Service, Foreground, Layouts, Ui, OverviewLog);
        Status = new StatusViewModel(Overview, Hotkeys, Typing, Settings, calls, Ui);
        var general = new GeneralSettingsViewModel(
            new AutostartService(Autostart, NullLogger<AutostartService>.Instance), Settings, Overview, Themes, Launcher, calls, info);
        FirstRun = new FirstRunNoticeViewModel(Overview, Settings, general, Dialogs, App, calls);
        Undo = new UndoDeleteViewModel(Service, Overview, calls, Notice, Time, Ui);
        List = new QuickChatListViewModel(Overview, Service, Hotkeys, Undo, Notice, calls, Dialogs, RecorderLog);
        Exchange = new ExchangeViewModel(
            new ExchangeService(Files, Repository, Configuration, Time, NullLogger<ExchangeService>.Instance),
            Overview,
            List,
            Notice,
            Dialogs,
            calls);
        Activity = new ActivityViewModel(Feed, Time, Ui);
        Page = new SettingsViewModel(
            Overview,
            Status,
            general,
            new ChatKeysViewModel(Overview, Settings, Hotkeys, calls, RecorderLog),
            new TypingSettingsViewModel(Settings, Overview, calls),
            new GameDetectionViewModel(Foreground, Settings, Overview, calls, Ui),
            Exchange,
            new UpdatesViewModel(Updates, Settings, Overview, calls, Ui, info),
            new AboutViewModel(info, Launcher, calls));
        Shell = new ShellViewModel(
            Overview,
            Status,
            FirstRun,
            List,
            Undo,
            Exchange,
            Page,
            Notice,
            Activity,
            new CloseNotice(Overview, Settings, Dialogs, calls),
            App);
    }
}
