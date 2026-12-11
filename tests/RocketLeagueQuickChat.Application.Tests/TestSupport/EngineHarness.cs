using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Tests.TestSupport;

/// <summary>
/// The real engine, executor, builder, activity feed and configuration, wired to fakes that share one fake clock and
/// one call log. The game is in front, setup is finished, and <see cref="Chat"/> ("GG" on F13, All chat) is the only
/// quick chat. Unless <c>start</c> is false the engine is started with its warm-up already run, and the counters and the
/// call log are cleared, so a test sees only what its presses do.
/// </summary>
internal sealed class EngineHarness : IDisposable
{
    public EngineHarness(FakeTypingScheduler.RunMode mode = FakeTypingScheduler.RunMode.Immediate, bool start = true)
    {
        Layouts = new FakeKeyboardLayoutMapper(Layout, Log);
        Injector = new FakeKeyInjector(Time, Log);
        Keyboard = new FakeKeyboardState(Time);
        Foreground = new FakeForegroundMonitor(Log) { Current = TestWindows.Game };
        Delay = new FakePreciseDelay(Time, Log);
        Hotkeys = new FakeHotkeySource(Log, Time);
        Activity = new ActivityFeed(Time, NullLogger<ActivityFeed>.Instance);
        Executor = new TypingScriptExecutor(Injector, Keyboard, Foreground, Delay, Time, NullLogger<TypingScriptExecutor>.Instance);
        Engine = new QuickChatEngine(Configuration, Hotkeys, Foreground, Layouts, Scheduler, Executor, Delay, Activity, Time, Logger);

        Chat = TestChats.Chat("GG", TestChats.F13);
        Use(TestChats.Snapshot(Chat));

        if (start)
        {
            Engine.Start();
            Scheduler.ResetCount();
            Layouts.Clear();
            Log.Clear();
        }

        Scheduler.Mode = mode;
    }

    public FakeTimeProvider Time { get; } = new();

    public CallLog Log { get; } = new();

    public FakeKeyLayout Layout { get; } = new();

    public FakeKeyboardLayoutMapper Layouts { get; }

    public FakeKeyInjector Injector { get; }

    public FakeKeyboardState Keyboard { get; }

    public FakeForegroundMonitor Foreground { get; }

    public FakePreciseDelay Delay { get; }

    public FakeHotkeySource Hotkeys { get; }

    public FakeTypingScheduler Scheduler { get; } = new();

    public ActiveConfiguration Configuration { get; } = new();

    public ActivityFeed Activity { get; }

    public TypingScriptExecutor Executor { get; }

    public ListLogger<QuickChatEngine> Logger { get; } = new();

    public QuickChatEngine Engine { get; }

    /// <summary>"GG" on F13, in All chat.</summary>
    public QuickChat Chat { get; }

    /// <summary>The activity texts, newest first.</summary>
    public IReadOnlyList<string> Texts => [.. Activity.Entries.Select(e => e.Text)];

    /// <summary>Publishes <paramref name="snapshot"/> through the update gate, which is free, so it completes at once.</summary>
    public void Use(ConfigurationSnapshot snapshot) => TestConfiguration.Publish(Configuration, snapshot).GetAwaiter().GetResult();

    /// <summary>Makes <paramref name="chats"/> the only quick chats, with <paramref name="settings"/> or the test defaults.</summary>
    public void Use(AppSettings? settings, params QuickChat[] chats) => Use(TestChats.Snapshot(settings ?? TestChats.Settings, chats));

    /// <summary>A press of <paramref name="chat"/>'s trigger (<see cref="Chat"/> by default), made now.</summary>
    public HotkeyPress PressOf(QuickChat? chat = null, bool capsLockOn = false)
    {
        var pressed = chat ?? Chat;
        return new HotkeyPress(pressed.Id, pressed.Trigger ?? TestChats.F13, capsLockOn, Time.GetTimestamp());
    }

    /// <summary>Raises a press of <paramref name="chat"/>'s trigger (<see cref="Chat"/> by default), as the input thread would.</summary>
    public void Press(QuickChat? chat = null, bool capsLockOn = false) => Hotkeys.Press(PressOf(chat, capsLockOn));

    /// <summary>The script the engine builds for <paramref name="chat"/> on the game's layout.</summary>
    public TypingScript ScriptFor(QuickChat? chat = null, bool capsLockOn = false)
    {
        var typed = chat ?? Chat;
        var chatKey = TestChats.Settings.ChannelKeys.KeyFor(typed.Channel) ?? throw new InvalidOperationException("No chat key.");
        return TypingScriptBuilder.Build(typed.Message, chatKey, Layout, capsLockOn, TestChats.Settings.Typing).Script
            ?? throw new InvalidOperationException($"\"{typed.Message}\" can't be typed on the fake layout.");
    }

    /// <summary>
    /// Every "SuspendColliding" in the call log is followed by a later "ResumeSuspended" (one resume undoes every earlier
    /// suspend).
    /// </summary>
    public bool EverySuspendIsResumed()
    {
        var pending = 0;
        foreach (var entry in Log.Entries)
        {
            if (entry == "SuspendColliding")
            {
                pending++;
            }
            else if (entry == "ResumeSuspended")
            {
                pending = 0;
            }
        }

        return pending == 0;
    }

    public void Dispose()
    {
        // A run a test left queued ends at once, cancelled, so disposing never waits out the shutdown timeout.
        Engine.CancelTyping();
        Scheduler.RunAll();
        Engine.Dispose();
        Configuration.Dispose();
        Delay.Dispose();
    }
}
