using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// The app's real engine, executor and configuration sync over the real input and typing threads. Only the desktop, the
/// hotkeys, the keyboard state, the clock and SendInput are fakes: nothing is injected. The keyboard layout is the PC's own,
/// so a test skips when it can't type the messages. The game is in front and every quick chat's trigger is registered.
/// </summary>
internal sealed class TestEngine : IDisposable
{
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(5);

    private readonly ActiveConfiguration configuration = new();
    private readonly TypingWorkerThread worker = new(NullLogger<TypingWorkerThread>.Instance);
    private readonly HighResolutionDelay delay = new(NullLogger<HighResolutionDelay>.Instance);
    private readonly InputConfigurationSync sync;

    public TestEngine(params QuickChat[] chats)
    {
        Assert.SkipUnless(
            new Win32KeyboardLayoutMapper().LayoutFor(0).MapCharacter('G') is not null,
            "This PC's keyboard layout can't type the test messages.");
        Publish(chats);
        Input.Windows.Foreground = FakeWindows.Game;
        Activity = new ActivityFeed(Input.Time, NullLogger<ActivityFeed>.Instance);
        var executor = new TypingScriptExecutor(
            Injector, new NoKeyHeld(), Input.Loop, delay, Input.Time, NullLogger<TypingScriptExecutor>.Instance);
        Engine = new QuickChatEngine(
            configuration, Input.Loop, Input.Loop, new Win32KeyboardLayoutMapper(), worker, executor, delay, Activity, Input.Time, NullLogger<QuickChatEngine>.Instance);
        sync = new InputConfigurationSync(configuration, Input.Loop, Input.Loop, Activity, NullLogger<InputConfigurationSync>.Instance);

        worker.Start();
        Input.Loop.Start();
        Engine.Start();
        sync.Start();
        Assert.True(SpinWait.SpinUntil(() => Input.Loop.Status.Registered == chats.Length, Generous));
    }

    public TestLoop Input { get; } = new();

    public RecordingInjector Injector { get; } = new();

    public ActivityFeed Activity { get; }

    public QuickChatEngine Engine { get; }

    public static QuickChat Chat(string message, KeyChord trigger, int order) =>
        QuickChat.Create(new Guid(order + 1, 0, 0, new byte[8]), message, Channel.All, trigger, isEnabled: true, order).Value;

    /// <summary>What saving in the app does, from any thread but one at a time.</summary>
    public void Publish(params QuickChat[] chats)
    {
        var settings = AppSettings.Default with { DisclosureAcceptedVersion = Disclosure.CurrentVersion };
        using var update = configuration.BeginUpdateAsync(CancellationToken.None).GetAwaiter().GetResult();
        update.Publish(new ConfigurationSnapshot(settings, QuickChatSet.Create(chats, settings.ChannelKeys).Value));
    }

    /// <summary>In the order the host stops them.</summary>
    public void Dispose()
    {
        Engine.CancelTyping();
        sync.Dispose();
        Input.Dispose();
        Engine.Dispose();
        worker.Dispose();
        delay.Dispose();
        configuration.Dispose();
    }

    /// <summary>Takes every batch whole and presses nothing.</summary>
    internal sealed class RecordingInjector : IKeyInjector
    {
        /// <summary>Runs inside each Send, on the typing thread, with what it was given.</summary>
        public Action<IReadOnlyList<KeyEvent>>? OnSend { get; set; }

        public int Send(ReadOnlySpan<KeyEvent> events)
        {
            OnSend?.Invoke(events.ToArray());
            return events.Length;
        }

        public void WarmUp()
        {
        }
    }

    private sealed class NoKeyHeld : IKeyboardState
    {
        public bool IsDown(ushort virtualKey) => false;
    }
}
