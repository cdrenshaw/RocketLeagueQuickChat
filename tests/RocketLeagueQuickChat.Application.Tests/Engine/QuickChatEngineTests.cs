using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Engine;

/// <summary>
/// The engine with the real executor, builder, activity feed and configuration. Unless a test says otherwise the
/// scheduler runs each run inline, so a press is typed before <c>Press</c> returns.
/// </summary>
public class QuickChatEngineTests
{
    private const FakeTypingScheduler.RunMode Immediate = FakeTypingScheduler.RunMode.Immediate;
    private const FakeTypingScheduler.RunMode Queue = FakeTypingScheduler.RunMode.Queue;
    private const FakeTypingScheduler.RunMode Refuse = FakeTypingScheduler.RunMode.Refuse;

    public static TheoryData<string> EarlyExits =>
    [
        "chat off",
        "Party key",
        "not in front",
        "busy",
        "refusal",
        "untypeable",
        "suspend failure",
        "keys held",
        "focus loss",
        "injector exception",
        "injector exception on batch 0",
        "layout exception",
        "handler throws on claim",
        "handler throws on release",
        "cancelled while queued",
    ];

    public static TheoryData<string> RunEndings => ["success", "untypeable", "suspend failure", "exception"];

    /// <summary>The points in a run's release where something outside the engine runs; see <see cref="AtReleaseStep"/>.</summary>
    public static TheoryData<string> ReleaseSteps => ["hotkeys resumed", "outcome recorded", "status cleared"];

    /// <summary>
    /// Whether a shutdown at each release step finds the engine idle: not until the outcome is kept, and already by the
    /// time the status says nothing is being typed.
    /// </summary>
    public static TheoryData<string, bool> IdleAtEachReleaseStep => new()
    {
        { "hotkeys resumed", false },
        { "outcome recorded", false },
        { "status cleared", true },
    };

    // Normal run

    [Fact]
    public void A_press_types_the_chat()
    {
        using var h = new EngineHarness();

        h.Press();

        var entry = Assert.Single(h.Activity.Entries);
        Assert.Equal(ActivityKind.Typed, entry.Kind);
        Assert.StartsWith("Typed \"GG\" in ", entry.Text, StringComparison.Ordinal);
        Assert.Equal(h.ScriptFor().EventCount, h.Injector.Calls.Sum(c => c.Inserted));
        Assert.False(h.Engine.IsTyping);
        Assert.Null(h.Engine.Current);
    }

    [Fact]
    public void The_layout_comes_from_the_target_windows_thread()
    {
        using var h = new EngineHarness();

        h.Press();

        Assert.Equal([TestWindows.Game.ThreadId], h.Layouts.ThreadIds);
        Assert.Contains("LayoutFor(7)", h.Log.Entries);
    }

    [Fact]
    public void The_Caps_Lock_state_of_the_press_is_used()
    {
        using var h = new EngineHarness();
        var withCapsLock = h.ScriptFor(capsLockOn: true);
        var without = h.ScriptFor(capsLockOn: false);

        h.Press(capsLockOn: true);

        var sent = h.Injector.Calls.SelectMany(c => c.Events).ToList();
        Assert.Equal(withCapsLock.Batches.SelectMany(b => b.Events), sent);
        Assert.NotEqual(without.Batches.SelectMany(b => b.Events), sent);
    }

    [Fact]
    public void A_press_queued_too_long_types_nothing()
    {
        using var h = new EngineHarness(Queue);

        h.Press();
        h.Time.Advance(TimeSpan.FromMilliseconds(500));
        h.Scheduler.RunNext();

        Assert.Equal(["Skipped \"GG\": Windows paused typing for too long"], h.Texts);
        Assert.Empty(h.Injector.Calls);
    }

    // Skips before busy is claimed

    [Fact]
    public void A_press_for_a_chat_that_is_off_or_gone_is_skipped_without_claiming_busy()
    {
        using var h = new EngineHarness();
        var off = TestChats.Chat("GG", TestChats.F14, enabled: false);
        h.Use(null, h.Chat, off);
        var changes = 0;
        h.Engine.Changed += (_, _) => changes++;

        h.Press(off);
        h.Hotkeys.Press(h.PressOf() with { ChatId = Guid.NewGuid() });

        Assert.Equal(["Skipped: that quick chat is off or was changed", "Skipped: that quick chat is off or was changed"], h.Texts);
        Assert.Equal(0, h.Scheduler.StartCount);
        Assert.Equal(0, changes);
        Assert.False(h.Engine.IsTyping);
    }

    [Fact]
    public void A_stale_key_press_is_skipped()
    {
        using var h = new EngineHarness();

        h.Hotkeys.Press(h.PressOf() with { Chord = TestChats.F14 });

        Assert.Equal(["Skipped: that quick chat is off or was changed"], h.Texts);
        Assert.Equal(0, h.Scheduler.StartCount);
    }

    [Fact]
    public void A_Party_chat_with_no_Party_key_is_skipped_with_a_notice()
    {
        using var h = new EngineHarness();
        var party = TestChats.Chat("GG", TestChats.F14, Channel.Party);
        h.Use(null, party);

        h.Press(party);

        Assert.Equal(["Skipped \"GG\": set your Party chat key in Settings"], h.Texts);
        Assert.Equal(0, h.Scheduler.StartCount);
    }

    [Fact]
    public void A_press_while_the_game_is_not_in_front_is_skipped_when_gated()
    {
        using var h = new EngineHarness();
        h.Foreground.Current = TestWindows.Notepad;

        h.Press();

        Assert.Equal(["Skipped \"GG\": Rocket League isn't in front"], h.Texts);
        Assert.Equal(0, h.Scheduler.StartCount);
    }

    [Fact]
    public void A_press_types_into_any_app_when_listening_everywhere()
    {
        using var h = new EngineHarness();
        h.Use(TestChats.Settings with { OnlyWhenGameFocused = false }, h.Chat);
        h.Foreground.Current = TestWindows.Notepad;

        h.Press();

        Assert.StartsWith("Typed \"GG\"", Assert.Single(h.Texts), StringComparison.Ordinal);
        Assert.Equal([TestWindows.Notepad.ThreadId], h.Layouts.ThreadIds);
    }

    [Fact]
    public void A_press_while_RL_Quick_Chat_is_in_front_is_skipped()
    {
        using var h = new EngineHarness();
        h.Use(TestChats.Settings with { OnlyWhenGameFocused = false }, h.Chat);
        h.Foreground.Current = TestWindows.Self;

        h.Press();
        h.Foreground.Current = TestWindows.Minimized;
        h.Press();

        Assert.Equal(["Skipped \"GG\": no app is in front", "Skipped \"GG\": RL Quick Chat is in front"], h.Texts);
        Assert.Equal(0, h.Scheduler.StartCount);
    }

    [Fact]
    public void A_press_while_switched_off_does_nothing()
    {
        using var h = new EngineHarness();
        h.Use(TestChats.Settings with { IsEnabled = false }, h.Chat);

        h.Press();

        Assert.Empty(h.Activity.Entries);
        Assert.Empty(h.Injector.Calls);
        Assert.Equal(0, h.Scheduler.StartCount);
        Assert.Contains(1210, h.Logger.EventIds);
    }

    [Fact]
    public void A_press_after_CancelTyping_is_ignored()
    {
        using var h = new EngineHarness();

        h.Engine.CancelTyping();
        h.Press();

        Assert.Equal(0, h.Scheduler.StartCount);
        Assert.Empty(h.Activity.Entries);
        Assert.Empty(h.Injector.Calls);
    }

    // Busy, scheduler and handler isolation

    [Fact]
    public void A_press_while_typing_is_skipped_as_still_typing()
    {
        using var h = new EngineHarness(Immediate);
        var pressedAgain = false;
        h.Delay.DuringWait = _ =>
        {
            if (!pressedAgain)
            {
                pressedAgain = true;
                h.Press();
            }
        };

        h.Press();

        Assert.Equal(1, h.Scheduler.StartCount);
        Assert.Equal(2, h.Texts.Count);
        Assert.StartsWith("Typed \"GG\"", h.Texts[0], StringComparison.Ordinal);
        Assert.Equal("Skipped \"GG\": still typing", h.Texts[1]);
    }

    [Fact]
    public void A_press_while_a_run_is_queued_is_skipped_as_still_typing()
    {
        using var h = new EngineHarness(Queue);

        h.Press();
        h.Press();

        Assert.Equal(1, h.Scheduler.StartCount);
        Assert.Equal(1, h.Scheduler.Pending);
        Assert.Equal(["Skipped \"GG\": still typing"], h.Texts);

        h.Scheduler.RunAll();

        Assert.StartsWith("Typed \"GG\"", h.Texts[0], StringComparison.Ordinal);
    }

    [Fact]
    public void A_scheduler_refusal_clears_busy_at_once()
    {
        using var h = new EngineHarness(Refuse);

        h.Press();

        Assert.Equal(["Skipped \"GG\": typing isn't ready yet"], h.Texts);
        Assert.False(h.Engine.IsTyping);
        Assert.Contains(1207, h.Logger.EventIds);

        h.Scheduler.Mode = Immediate;
        h.Press();

        Assert.StartsWith("Typed \"GG\"", h.Texts[0], StringComparison.Ordinal);
    }

    [Fact]
    public void A_status_handler_that_throws_on_claim_does_not_leave_busy_set()
    {
        using var h = new EngineHarness();
        h.Engine.Changed += (_, run) =>
        {
            if (run is not null)
            {
                throw new InvalidOperationException("A subscriber's bug.");
            }
        };

        h.Press();
        h.Press();

        Assert.False(h.Engine.IsTyping);
        Assert.All(h.Texts, t => Assert.StartsWith("Typed \"GG\"", t, StringComparison.Ordinal));
        Assert.Equal(2, h.Texts.Count);
        Assert.Equal(2, h.Logger.EventIds.Count(id => id == 1211));
    }

    [Fact]
    public void A_status_handler_that_throws_on_release_still_records_the_outcome()
    {
        using var h = new EngineHarness();
        h.Engine.Changed += (_, run) =>
        {
            if (run is null)
            {
                throw new InvalidOperationException("A subscriber's bug.");
            }
        };

        h.Press();
        h.Press();

        Assert.False(h.Engine.IsTyping);
        Assert.Equal(2, h.Texts.Count);
        Assert.All(h.Texts, t => Assert.StartsWith("Typed \"GG\"", t, StringComparison.Ordinal));
        Assert.Contains(1211, h.Logger.EventIds);
    }

    [Theory]
    [MemberData(nameof(EarlyExits))]
    public void Every_early_exit_leaves_the_next_press_working(string exit)
    {
        using var h = new EngineHarness();
        var other = TestChats.Chat("GG", TestChats.F14, Channel.Party);
        var untypeable = TestChats.Chat("Olé", TestChats.F15);
        h.Use(null, h.Chat, other, untypeable);

        switch (exit)
        {
            case "chat off":
                h.Use(null, h.Chat.WithEnabled(false));
                h.Press();
                h.Use(null, h.Chat);
                break;
            case "Party key":
                h.Press(other);
                break;
            case "not in front":
                h.Foreground.Current = TestWindows.Notepad;
                h.Press();
                h.Foreground.Current = TestWindows.Game;
                break;
            case "busy":
                h.Scheduler.Mode = Queue;
                h.Press();
                h.Press();
                h.Scheduler.RunAll();
                h.Scheduler.Mode = Immediate;
                break;
            case "refusal":
                h.Scheduler.Mode = Refuse;
                h.Press();
                h.Scheduler.Mode = Immediate;
                break;
            case "untypeable":
                h.Press(untypeable);
                break;
            case "suspend failure":
                h.Hotkeys.SuspendResult = false;
                h.Press();
                h.Hotkeys.SuspendResult = true;
                break;
            case "keys held":
                h.Keyboard.Press(VirtualKeys.LeftShift);
                h.Press();
                h.Keyboard.Release(VirtualKeys.LeftShift);
                break;
            case "focus loss":
                h.Injector.BeforeSend = i => SwitchAwayOnce(h, i);
                h.Press();
                h.Injector.BeforeSend = null;
                h.Foreground.SwitchTo(TestWindows.Game);
                break;
            case "injector exception":
                h.Injector.InsertAll();
                h.Injector.Throw(new InvalidOperationException("SendInput failed."));
                h.Press();
                break;
            case "injector exception on batch 0":
                h.Injector.Throw(new InvalidOperationException("SendInput failed."));
                h.Press();
                break;
            case "layout exception":
                h.Layouts.ThrowOnLayoutFor = true;
                h.Press();
                h.Layouts.ThrowOnLayoutFor = false;
                break;
            case "handler throws on claim":
                h.Engine.Changed += (_, run) => ThrowIf(run is not null);
                h.Press();
                break;
            case "handler throws on release":
                h.Engine.Changed += (_, run) => ThrowIf(run is null);
                h.Press();
                break;
            case "cancelled while queued":
                h.Scheduler.Mode = Queue;
                h.Press();
                h.Foreground.SwitchTo(TestWindows.Notepad);
                h.Scheduler.RunAll();
                h.Foreground.SwitchTo(TestWindows.Game);
                h.Scheduler.Mode = Immediate;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(exit), exit, null);
        }

        Assert.False(h.Engine.IsTyping);
        Assert.True(h.EverySuspendIsResumed(), "Every SuspendColliding is followed by a ResumeSuspended.");

        h.Press();

        Assert.StartsWith("Typed \"GG\"", h.Texts[0], StringComparison.Ordinal);
        Assert.False(h.Engine.IsTyping);
        Assert.True(h.EverySuspendIsResumed(), "Every SuspendColliding is followed by a ResumeSuspended.");
    }

    // Untypeable, suspension and settle

    [Fact]
    public void An_untypeable_message_sends_zero_keys_and_names_the_characters()
    {
        using var h = new EngineHarness();
        var chat = TestChats.Chat("Olé", TestChats.F14);
        h.Use(null, chat);

        h.Press(chat);

        var entry = Assert.Single(h.Activity.Entries);
        Assert.Equal(ActivityKind.Skipped, entry.Kind);
        Assert.Equal("Your keyboard layout (US) can't type 'é', so \"Olé\" wasn't typed", entry.Text);
        Assert.Empty(h.Injector.Calls);
        Assert.Empty(h.Hotkeys.SuspendedSets);
        Assert.Contains(1203, h.Logger.EventIds);
    }

    [Fact]
    public void SuspendColliding_comes_before_the_first_Send()
    {
        using var h = new EngineHarness();

        h.Press();

        var suspend = h.Log.IndexOf("SuspendColliding");
        Assert.True(suspend >= 0);
        Assert.True(suspend < h.Log.IndexOf("Send("));
    }

    [Fact]
    public void SuspendColliding_gets_every_key_the_script_presses()
    {
        using var h = new EngineHarness();

        h.Press();

        var suspended = Assert.Single(h.Hotkeys.SuspendedSets);
        Assert.Equal(h.ScriptFor().KeysPressed.Order(), suspended.Order());
        Assert.Contains(VirtualKeys.Escape, suspended);
        Assert.Contains(VirtualKeys.T, suspended);
    }

    [Fact]
    public void A_SuspendColliding_failure_sends_zero_keys()
    {
        using var h = new EngineHarness();
        h.Hotkeys.SuspendResult = false;

        h.Press();

        Assert.Equal(["Skipped \"GG\": couldn't pause conflicting keys"], h.Texts);
        Assert.Empty(h.Injector.Calls);
        Assert.Contains(1204, h.Logger.EventIds);
    }

    [Fact]
    public void A_timed_out_suspend_is_undone_by_the_resume_that_follows()
    {
        using var h = new EngineHarness();
        h.Hotkeys.SuspendResult = false;

        h.Press();

        Assert.Equal(["SuspendColliding", "ResumeSuspended"], h.Log.Only("SuspendColliding", "ResumeSuspended", "Send("));
    }

    [Theory]
    [MemberData(nameof(RunEndings))]
    public void ResumeSuspended_is_called_in_finally(string ending)
    {
        using var h = new EngineHarness();
        var untypeable = TestChats.Chat("Olé", TestChats.F14);
        h.Use(null, h.Chat, untypeable);
        switch (ending)
        {
            case "success":
                h.Press();
                break;
            case "untypeable":
                h.Press(untypeable);
                break;
            case "suspend failure":
                h.Hotkeys.SuspendResult = false;
                h.Press();
                break;
            case "exception":
                h.Layouts.ThrowOnLayoutFor = true;
                h.Press();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(ending), ending, null);
        }

        Assert.Equal(1, h.Hotkeys.ResumeCount);
        Assert.Equal("ResumeSuspended", h.Log.Entries[^1]);
    }

    [Fact]
    public void The_engine_settles_150_ms_before_resuming_hotkeys()
    {
        using var h = new EngineHarness();

        h.Press();

        var settle = h.Log.IndexOf("Wait(150)");
        Assert.True(settle > h.Log.LastIndexOf("Send("));
        Assert.True(settle < h.Log.IndexOf("ResumeSuspended"));
        Assert.True(PausedAfterLastSend(h) >= TypingLimits.Settle, "The hotkeys came back before the settle had passed.");
    }

    [Fact]
    public void The_engine_settles_150_ms_even_after_focus_loss()
    {
        using var h = new EngineHarness();
        h.Injector.BeforeSend = i => SwitchAwayOnce(h, i);

        h.Press();

        Assert.StartsWith("Stopped \"GG\": the window in front changed", h.Texts[0], StringComparison.Ordinal);
        var settle = h.Log.IndexOf("Wait(150)");
        Assert.True(settle >= 0);
        Assert.True(settle < h.Log.IndexOf("ResumeSuspended"));
        Assert.Contains(TypingLimits.Settle, h.Delay.Requested);

        // The run's token is cancelled by now, so a settle that heeded it would return at once without waiting.
        Assert.True(PausedAfterLastSend(h) >= TypingLimits.Settle, "The hotkeys came back before the settle had passed.");
    }

    [Fact]
    public void A_run_that_sent_nothing_does_not_settle()
    {
        using var h = new EngineHarness();
        h.Keyboard.Press(VirtualKeys.LeftShift);

        h.Press();

        Assert.Equal(["Skipped \"GG\": Shift, Ctrl, Alt, Windows or its own key was still held"], h.Texts);
        Assert.DoesNotContain("Wait(150)", h.Log.Entries);
        Assert.Empty(h.Injector.Calls);
    }

    [Fact]
    public void An_injector_exception_on_the_chat_key_is_reported_as_stopped_and_settles()
    {
        using var h = new EngineHarness();
        h.Injector.Throw(new InvalidOperationException("SendInput failed."));

        h.Press();

        var entry = Assert.Single(h.Activity.Entries);
        Assert.Equal(ActivityKind.Stopped, entry.Kind);
        Assert.Equal("Stopped \"GG\": something went wrong (see the log) (chat may be open)", entry.Text);
        Assert.Contains("Wait(150)", h.Log.Entries);
        Assert.True(PausedAfterLastSend(h) >= TypingLimits.Settle, "The hotkeys came back before the settle had passed.");
    }

    [Fact]
    public void A_run_cancelled_while_queued_skips_layout_and_suspend()
    {
        using var h = new EngineHarness(Queue);

        h.Press();
        h.Foreground.SwitchTo(TestWindows.Notepad);
        h.Scheduler.RunNext();

        Assert.Equal(["Skipped \"GG\": the window in front changed"], h.Texts);
        Assert.Empty(h.Layouts.ThreadIds);
        Assert.Empty(h.Hotkeys.SuspendedSets);
        Assert.Equal(1, h.Hotkeys.ResumeCount);
        Assert.Empty(h.Injector.Calls);
    }

    // Focus, timing and lifecycle

    [Fact]
    public void A_focus_change_away_from_the_target_cancels_the_run()
    {
        using var h = new EngineHarness();
        h.Injector.BeforeSend = i => SwitchAwayOnce(h, i);

        h.Press();

        var entry = Assert.Single(h.Activity.Entries);
        Assert.Equal(ActivityKind.Stopped, entry.Kind);
        Assert.Equal("Stopped \"GG\": the window in front changed (chat left open)", entry.Text);
        Assert.Single(h.Injector.Calls);
    }

    [Fact]
    public void A_focus_change_event_for_the_same_window_does_not_cancel()
    {
        using var h = new EngineHarness();
        h.Injector.BeforeSend = i =>
        {
            if (i == 0)
            {
                h.Foreground.SwitchTo(TestWindows.Game with { Title = "Rocket League (paused)" });
            }
        };

        h.Press();

        Assert.StartsWith("Typed \"GG\"", Assert.Single(h.Texts), StringComparison.Ordinal);
    }

    [Fact]
    public void The_typed_entry_reports_the_time_from_the_press()
    {
        // The press is 15 ms old when it's handled, and chat takes 25 ms to open: Enter goes in 40 ms after the press.
        using var h = new EngineHarness();
        var press = h.PressOf();
        h.Time.Advance(TimeSpan.FromMilliseconds(15));

        h.Hotkeys.Press(press);

        Assert.Equal(["Typed \"GG\" in 0.04 s"], h.Texts);
        Assert.Contains(1201, h.Logger.EventIds);
    }

    [Fact]
    public void Typing_status_changes_on_claim_and_release()
    {
        using var h = new EngineHarness();
        List<TypingRun?> changes = [];
        h.Engine.Changed += (_, run) => changes.Add(run);
        TypingRun? duringRun = null;
        h.Delay.DuringWait = _ => duringRun ??= h.Engine.Current;

        h.Press();

        var expected = new TypingRun(h.Chat.Id, "GG", Channel.All);
        Assert.Equal([expected, null], changes);
        Assert.Equal(expected, duringRun);
        Assert.False(h.Engine.IsTyping);
    }

    [Fact]
    public void The_outcome_is_recorded_before_busy_clears()
    {
        using var h = new EngineHarness();
        bool? typingWhenRecorded = null;
        h.Activity.Recorded += (_, _) =>
        {
            if (typingWhenRecorded is null)
            {
                typingWhenRecorded = h.Engine.IsTyping;

                // IsTyping reads the run's handle, not busy: a second press is what shows busy is still held.
                h.Press();
            }
        };

        h.Press();

        Assert.True(typingWhenRecorded);
        Assert.Equal(1, h.Scheduler.StartCount);
        Assert.Equal(2, h.Texts.Count);
        Assert.Equal("Skipped \"GG\": still typing", h.Texts[0]);
        Assert.StartsWith("Typed \"GG\"", h.Texts[1], StringComparison.Ordinal);
        Assert.False(h.Engine.IsTyping);
    }

    [Theory]
    [MemberData(nameof(ReleaseSteps))]
    public void A_press_while_a_run_is_being_released_is_skipped_as_still_typing(string step)
    {
        // Queued, as on the real typing thread, which is still busy releasing the first run.
        using var h = new EngineHarness(Queue);
        var pressedAgain = false;
        AtReleaseStep(h, step, () =>
        {
            if (!pressedAgain)
            {
                pressedAgain = true;
                h.Press();
            }
        });

        // Subscribed after the step's handler, so it sees the status as any later subscriber would.
        List<TypingRun?> changes = [];
        h.Engine.Changed += (_, run) => changes.Add(run);

        h.Press();
        h.Scheduler.RunAll();

        Assert.True(pressedAgain);
        Assert.Equal(1, h.Scheduler.StartCount);
        Assert.Equal(0, h.Scheduler.Pending);
        Assert.Equal(2, h.Texts.Count);
        Assert.Contains("Skipped \"GG\": still typing", h.Texts);
        Assert.Single(h.Texts, t => t.StartsWith("Typed \"GG\"", StringComparison.Ordinal));
        Assert.Equal([new TypingRun(h.Chat.Id, "GG", Channel.All), null], changes);
        Assert.False(h.Engine.IsTyping);
    }

    [Theory]
    [MemberData(nameof(IdleAtEachReleaseStep))]
    public void A_run_is_idle_once_its_outcome_is_recorded_and_before_its_status_clears(string step, bool idleExpected)
    {
        using var h = new EngineHarness();
        bool? idle = null;
        AtReleaseStep(h, step, () => idle ??= h.Engine.CancelAndWait(TimeSpan.Zero));

        h.Press();

        Assert.Equal(idleExpected, idle);
        Assert.StartsWith("Typed \"GG\"", Assert.Single(h.Texts), StringComparison.Ordinal);
    }

    [Fact]
    public void CancelAndWait_stops_a_run_and_releases_its_keys()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var h = new EngineHarness(Queue);
        h.Delay.BlockUntilCancelled = true;
        h.Press();
        Exception? failure = null;
        var typingThread = new Thread(() =>
        {
            try
            {
                h.Scheduler.RunNext();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        })
        {
            IsBackground = true,
            Name = "Test typing thread",
        };

        typingThread.Start();
        Assert.True(h.Delay.InWait.Wait(TimeSpan.FromSeconds(10), cancellationToken), "The run never reached its wait.");
        var stopped = h.Engine.CancelAndWait(TimeSpan.FromSeconds(10));
        Assert.True(typingThread.Join(TimeSpan.FromSeconds(10)), "The typing thread didn't finish.");

        Assert.Null(failure);
        Assert.True(stopped);
        Assert.False(h.Engine.IsTyping);
        Assert.Empty(h.Injector.DownKeys);
        Assert.EndsWith("RL Quick Chat is closing", Assert.Single(h.Texts), StringComparison.Ordinal);

        // Cancelled as closing, the run still settles in full before the hotkeys come back.
        Assert.True(PausedAfterLastSend(h) >= TypingLimits.Settle, "The hotkeys came back before the settle had passed.");
    }

    [Fact]
    public void ShutdownTimeout_covers_the_longest_Esc_and_settle()
    {
        var longest = TimeSpan.FromMilliseconds(TypingSettings.HighestMs) + TypingLimits.ModifierReleaseTimeout + TypingLimits.Settle;

        Assert.True(QuickChatEngine.ShutdownTimeout >= longest);
        Assert.Equal(TimeSpan.FromMilliseconds(2400), QuickChatEngine.ShutdownTimeout);
    }

    [Fact]
    public void A_run_claimed_while_stopping_sends_nothing()
    {
        using var h = new EngineHarness();
        h.Scheduler.BeforeAccept = h.Engine.CancelTyping;

        h.Press();

        Assert.Empty(h.Injector.Calls);
        Assert.Equal(["Skipped \"GG\": RL Quick Chat is closing"], h.Texts);
        Assert.False(h.Engine.IsTyping);
    }

    [Fact]
    public void A_stop_after_a_press_is_checked_but_before_it_is_claimed_sends_nothing()
    {
        // The press has passed its stopping check when CancelTyping runs, and CancelTyping finds no run to cancel, so
        // only the claim's own check of the stop can end the run.
        using var h = new EngineHarness();
        h.Foreground.CurrentRead = h.Engine.CancelTyping;

        h.Press();

        Assert.Equal(1, h.Scheduler.StartCount);
        Assert.Empty(h.Injector.Calls);
        Assert.Empty(h.Hotkeys.SuspendedSets);
        Assert.Equal(["Skipped \"GG\": RL Quick Chat is closing"], h.Texts);
        Assert.False(h.Engine.IsTyping);
    }

    [Fact]
    public void Starting_queues_a_warm_up_that_sends_no_keys()
    {
        using var h = new EngineHarness(Queue, start: false);

        h.Engine.Start();

        Assert.Equal(1, h.Scheduler.Pending);
        Assert.Equal(0, h.Injector.WarmUpCount);

        h.Scheduler.RunAll();

        Assert.Equal(1, h.Injector.WarmUpCount);
        Assert.Empty(h.Injector.Calls);
        Assert.Empty(h.Activity.Entries);
        Assert.False(h.Engine.IsTyping);
        Assert.Equal([TestWindows.Game.ThreadId], h.Layouts.ThreadIds);
        Assert.Contains(1208, h.Logger.EventIds);
    }

    [Fact]
    public void Starting_twice_queues_one_warm_up()
    {
        using var h = new EngineHarness(Queue, start: false);

        h.Engine.Start();
        h.Engine.Start();

        Assert.Equal(1, h.Scheduler.StartCount);
        Assert.Equal(1, h.Scheduler.Pending);
    }

    [Fact]
    public void Disposing_stops_handling_presses()
    {
        using var h = new EngineHarness();

        h.Engine.Dispose();
        h.Press();

        Assert.Equal(0, h.Scheduler.StartCount);
        Assert.Empty(h.Activity.Entries);
        Assert.Empty(h.Injector.Calls);
    }

    [Fact]
    public void Disposing_twice_is_harmless()
    {
        using var h = new EngineHarness();

        h.Engine.Dispose();
        h.Engine.Dispose();

        Assert.True(h.Engine.CancelAndWait(TimeSpan.Zero));
    }

    /// <summary>
    /// Runs <paramref name="action"/> at one step of the run's release, on the typing thread: as the hotkeys come back,
    /// as the outcome is recorded, or as the status clears to nothing being typed.
    /// </summary>
    private static void AtReleaseStep(EngineHarness h, string step, Action action)
    {
        switch (step)
        {
            case "hotkeys resumed":
                h.Hotkeys.AfterResume = action;
                break;
            case "outcome recorded":
                h.Activity.Recorded += (_, _) => action();
                break;
            case "status cleared":
                h.Engine.Changed += (_, run) =>
                {
                    if (run is null)
                    {
                        action();
                    }
                };
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(step), step, null);
        }
    }

    /// <summary>How long the hotkeys stayed paused after the last key went in, by the fake clock.</summary>
    private static TimeSpan PausedAfterLastSend(EngineHarness h) =>
        h.Time.GetElapsedTime(h.Injector.Calls[^1].Timestamp, Assert.Single(h.Hotkeys.ResumeTimestamps));

    private static void SwitchAwayOnce(EngineHarness h, int call)
    {
        if (call == 0)
        {
            h.Foreground.SwitchTo(TestWindows.Notepad);
        }
    }

    private static void ThrowIf(bool condition)
    {
        if (condition)
        {
            throw new InvalidOperationException("A subscriber's bug.");
        }
    }
}
