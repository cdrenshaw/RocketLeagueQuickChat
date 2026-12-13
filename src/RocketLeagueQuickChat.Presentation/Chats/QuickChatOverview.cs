using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Chats;

/// <summary>
/// The configuration as the window shows it, with what stops each quick chat from working. The header, the list and the editor
/// all read this one copy, so they always agree. The UI thread only.
/// </summary>
public sealed class QuickChatOverview : IDisposable
{
    private readonly ActiveConfiguration configuration;
    private readonly QuickChatService service;
    private readonly IForegroundMonitor foreground;
    private readonly IKeyboardLayoutMapper layouts;
    private readonly ILogger<QuickChatOverview> logger;
    private readonly CoalescedRefresh refresh;
    private IReadOnlyList<HotkeyBinding> checkedBindings = [];
    private HashSet<HotkeyBinding> keysInUse = [];
    private Task check = Task.CompletedTask;
    private bool isChecking;
    private bool isCheckWanted;

    public QuickChatOverview(
        ActiveConfiguration configuration,
        QuickChatService service,
        IForegroundMonitor foreground,
        IKeyboardLayoutMapper layouts,
        IUiDispatcher dispatcher,
        ILogger<QuickChatOverview> logger)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(layouts);

        this.configuration = configuration;
        this.service = service;
        this.foreground = foreground;
        this.layouts = layouts;
        this.logger = logger;
        refresh = new CoalescedRefresh(dispatcher, Refresh);
        Snapshot = configuration.Current;
        Layout = layouts.LayoutFor(0);
        configuration.Changed += OnConfigurationChanged;
        Describe();
    }

    /// <summary>Raised on the UI thread after any of the properties may have changed.</summary>
    public event EventHandler? Changed;

    public ConfigurationSnapshot Snapshot { get; private set; }

    /// <summary>The keyboard layout messages are judged by: the game's if the player came from it, otherwise this app's.</summary>
    public IKeyLayout Layout { get; private set; }

    /// <summary>Every quick chat, in list order.</summary>
    public IReadOnlyList<ChatState> Chats { get; private set; } = [];

    public ChatReadiness Readiness { get; private set; }

    /// <summary>At the last check, another app held this key of this quick chat.</summary>
    public bool IsKeyInUse(Guid id, KeyChord key) => keysInUse.Contains(new HotkeyBinding(id, key));

    /// <summary>
    /// Reads everything again now. Also called after every change the player made, so the window shows it before the next
    /// line of code runs rather than when the posted refresh gets its turn.
    /// </summary>
    public void Refresh()
    {
        Snapshot = configuration.Current;
        Layout = layouts.LayoutFor(foreground.LastOtherWindow is { IsGame: true } game ? game.ThreadId : 0);
        Describe();
        Changed?.Invoke(this, EventArgs.Empty);

        if (!HotkeyPlan.BindingsFor(Snapshot.Chats).SequenceEqual(checkedBindings))
        {
            _ = CheckKeysAsync();
        }
    }

    /// <summary>
    /// Finds out which keys other apps hold. One check runs at a time; asking during one makes another follow it. Completes
    /// when no check is left to do. Never fails.
    /// </summary>
    public Task CheckKeysAsync()
    {
        isCheckWanted = true;
        if (!isChecking)
        {
            check = CheckUntilDoneAsync();
        }

        return check;
    }

    public void Dispose() => configuration.Changed -= OnConfigurationChanged;

    private void OnConfigurationChanged(object? sender, ConfigurationSnapshot snapshot) => refresh.Request();

    private async Task CheckUntilDoneAsync()
    {
        isChecking = true;
        while (isCheckWanted)
        {
            isCheckWanted = false;
            await CheckOnceAsync();
        }

        isChecking = false;
    }

    private async Task CheckOnceAsync()
    {
        // Remembered with their keys: a quick chat that gets another key while the check runs isn't blamed for the old one.
        checkedBindings = HotkeyPlan.BindingsFor(configuration.Current.Chats);
        var bindings = checkedBindings;
        try
        {
            var inUse = await service.FindKeysInUseAsync(CancellationToken.None);
            keysInUse = [.. bindings.Where(b => inUse.Contains(b.ChatId))];
        }
        catch (Exception exception)
        {
            PresentationLog.KeyCheckFailed(logger, exception);
            return;
        }

        Describe();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Describe()
    {
        Chats = [.. Snapshot.Chats.Chats.Select(chat => new ChatState(chat, ProblemWith(chat)))];
        var on = Chats.Where(state => state.Chat.IsEnabled).ToList();
        var ready = on.Count(state => state.CanWork);
        Readiness = new ChatReadiness(ready, on.Count - ready);
    }

    /// <summary>The first thing that would stop it, starting with what the player can't see anywhere else.</summary>
    private string? ProblemWith(QuickChat chat)
    {
        if (chat.Trigger is { } trigger && IsKeyInUse(chat.Id, trigger))
        {
            return $"Another app is using {trigger.DisplayText}.";
        }

        return Snapshot.Settings.ChannelKeys.KeyFor(chat.Channel) is null
            ? $"{chat.Channel} chat has no key yet."
            : TypingScriptBuilder.Preview(chat.Message, Layout, Snapshot.Settings.Typing).ProblemText;
    }
}
