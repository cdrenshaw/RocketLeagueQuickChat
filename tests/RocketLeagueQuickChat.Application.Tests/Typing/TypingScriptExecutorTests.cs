using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Typing;

/// <summary>
/// The executor against fakes, with scripts from the real builder. "GG go!" is the chat key then one text batch of 17
/// events ending with Enter. <see cref="ThreeBatches"/> is the chat key then text batches of 56 and 6 events; with Fast
/// typing off, 56 a's make the chat key then 56, 56 and 6 events. Call indexes count every Send, releases and Esc
/// included.
/// </summary>
public class TypingScriptExecutorTests
{
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz";
    private const string Probe = "GG go!";

    private static readonly TimeSpan OneMs = TimeSpan.FromMilliseconds(1);

    public static TheoryData<string> AbortCauses =>
    [
        "keys held",
        "press too old",
        "focus lost",
        "modifier pressed",
        "stalled",
        "input blocked",
        "partial insert",
        "partial insert before Enter",
        "cancelled",
        "injector exception",
        "injector exception in the last batch",
    ];

    public static TheoryData<string> CausesBeforeTheChatKey => ["press too old", "keys held", "focus lost", "input blocked on the chat key"];

    // Normal runs and phase A

    [Fact]
    public void A_clean_run_sends_every_batch_in_order_and_completes()
    {
        using var h = new ExecutorHarness();
        var script = h.Script(new string('a', 56), fast: false);

        var result = h.Execute(script);

        var calls = h.Injector.Calls;
        Assert.Equal(4, calls.Count);
        for (var i = 0; i < calls.Count; i++)
        {
            Assert.Equal(script.Batches[i].Events, calls[i].Events);
        }

        Assert.Equal(TypingStop.Completed, result.Stop);
        Assert.Equal(script.EventCount, result.EventsSent);
        Assert.True(result.MayHaveSentKeys);
        Assert.Equal(EscapeOutcome.NotNeeded, result.Escape);
        Assert.Empty(h.Injector.DownKeys);
    }

    [Fact]
    public void Each_wait_comes_before_its_batch()
    {
        using var h = new ExecutorHarness();

        h.Execute(h.Script(new string('a', 56), fast: false));

        Assert.Equal(
            ["Send(2)", "Wait(25)", "Send(56)", "Wait(10)", "Send(56)", "Wait(10)", "Send(6)"],
            h.Log.Only("Wait(", "Send("));
    }

    [Fact]
    public void Typing_starts_at_once_when_no_key_is_held()
    {
        using var h = new ExecutorHarness();
        var start = h.Time.GetTimestamp();

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.Completed, result.Stop);
        Assert.Equal(TimeSpan.Zero, h.Since(start, h.Injector.Calls[0]));
        Assert.True(h.Log.IndexOf("Send(") < h.Log.IndexOf("Wait("), "No wait may come before the chat key.");
    }

    [Fact]
    public void Typing_waits_for_held_modifiers_to_come_up()
    {
        using var h = new ExecutorHarness();
        h.Keyboard.HoldUntil(VirtualKeys.LeftControl, TimeSpan.FromMilliseconds(20));
        var start = h.Time.GetTimestamp();

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.Completed, result.Stop);
        Assert.True(h.Since(start, h.Injector.Calls[0]) >= TimeSpan.FromMilliseconds(20));
        Assert.Equal(Enumerable.Repeat(OneMs, 20), h.Delay.Requested.Take(20));
        Assert.Equal(TimeSpan.FromMilliseconds(25), h.Delay.Requested[20]);
    }

    [Fact]
    public void The_trigger_key_may_still_be_held_when_the_message_does_not_type_it()
    {
        using var h = new ExecutorHarness();
        h.Keyboard.Press(VirtualKeys.F13);
        var start = h.Time.GetTimestamp();

        var result = h.Execute(h.Script(Probe), h.Press(TestChats.F13));

        Assert.Equal(TypingStop.Completed, result.Stop);
        Assert.Equal(TimeSpan.Zero, h.Since(start, h.Injector.Calls[0]));
    }

    [Fact]
    public void A_trigger_key_the_message_types_must_come_up_before_typing()
    {
        using var h = new ExecutorHarness();
        const ushort g = 'G';
        h.Keyboard.HoldUntil(g, TimeSpan.FromMilliseconds(30));
        var start = h.Time.GetTimestamp();

        var result = h.Execute(h.Script(Probe), h.Press(new KeyChord(g)));

        Assert.Equal(TypingStop.Completed, result.Stop);
        Assert.True(h.Since(start, h.Injector.Calls[0]) >= TimeSpan.FromMilliseconds(30));
    }

    [Fact]
    public void A_trigger_key_the_message_types_held_for_1000_ms_sends_zero_events()
    {
        using var h = new ExecutorHarness();
        const ushort g = 'G';
        h.Keyboard.Press(g);

        var result = h.Execute(h.Script(Probe), h.Press(new KeyChord(g)));

        Assert.Equal(TypingStop.KeysHeld, result.Stop);
        Assert.Empty(h.Injector.Calls);
        Assert.Equal(0, result.EventsSent);
        Assert.False(result.MayHaveSentKeys);
        Assert.Equal(EscapeOutcome.NotNeeded, result.Escape);
        Assert.Contains(1101, h.Logger.EventIds);
    }

    [Fact]
    public void A_modifier_held_for_1000_ms_sends_zero_events()
    {
        using var h = new ExecutorHarness();
        h.Keyboard.Press(VirtualKeys.RightShift);

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.KeysHeld, result.Stop);
        Assert.Empty(h.Injector.Calls);
        Assert.False(result.MayHaveSentKeys);
        Assert.Equal(Enumerable.Repeat(OneMs, 1000), h.Delay.Requested);
    }

    [Fact]
    public void A_window_change_before_the_first_batch_sends_zero_events()
    {
        using var h = new ExecutorHarness();
        h.Foreground.SwitchLiveOnly(TestWindows.Notepad);

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.FocusLost, result.Stop);
        Assert.Empty(h.Injector.Calls);
        Assert.False(result.MayHaveSentKeys);
        Assert.Equal(EscapeOutcome.NotNeeded, result.Escape);
    }

    [Fact]
    public void A_press_older_than_the_limit_types_nothing()
    {
        using var h = new ExecutorHarness();
        var press = h.Press();
        h.Time.Advance(TimeSpan.FromMilliseconds(451));

        var result = h.Execute(h.Script(Probe), press);

        Assert.Equal(TypingStop.Stalled, result.Stop);
        Assert.Empty(h.Injector.Calls);
        Assert.False(result.MayHaveSentKeys);
        Assert.Contains(1109, h.Logger.EventIds);
    }

    [Fact]
    public void A_press_at_the_limit_still_types()
    {
        using var h = new ExecutorHarness();
        var press = h.Press();
        h.Time.Advance(TypingLimits.MaxStartDelay);

        var result = h.Execute(h.Script(Probe), press);

        Assert.Equal(TimeSpan.FromMilliseconds(450), TypingLimits.MaxStartDelay);
        Assert.Equal(TypingStop.Completed, result.Stop);
    }

    [Fact]
    public void The_press_age_is_checked_before_the_wait_for_held_keys()
    {
        using var h = new ExecutorHarness();
        var press = h.Press();
        h.Time.Advance(TimeSpan.FromMilliseconds(400));
        h.Keyboard.HoldUntil(VirtualKeys.LeftShift, TimeSpan.FromMilliseconds(300));

        var result = h.Execute(h.Script(Probe), press);

        // ADR 0005: the press was young enough when the app could start on it, so the wait for Shift doesn't count.
        Assert.Equal(TypingStop.Completed, result.Stop);
        Assert.True(h.Since(press.Timestamp, h.Injector.Calls[0]) > TypingLimits.MaxStartDelay);
        Assert.DoesNotContain(1109, h.Logger.EventIds);
    }

    [Fact]
    public void A_run_cancelled_before_it_starts_sends_nothing()
    {
        using var h = new ExecutorHarness();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = h.ExecuteCancellable(h.Script(Probe), cancellation.Token);

        Assert.Equal(TypingStop.Cancelled, result.Stop);
        Assert.Empty(h.Injector.Calls);
        Assert.Equal(0, h.Keyboard.Polls);
    }

    // Live foreground

    [Fact]
    public void Phase_A_and_every_batch_use_the_live_foreground_check()
    {
        using var h = new ExecutorHarness();

        h.Execute(ThreeBatches(h));

        Assert.Equal(
            ["IsInFront", "IsInFront", "Send(2)", "IsInFront", "Send(56)", "IsInFront", "Send(6)"],
            h.Log.Only("IsInFront", "Send("));
    }

    [Fact]
    public void A_focus_change_not_yet_reported_by_the_monitor_still_stops_typing()
    {
        using var h = new ExecutorHarness();
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                h.Foreground.SwitchLiveOnly(TestWindows.Notepad);
            }
        };

        var result = h.Execute(ThreeBatches(h));

        Assert.Equal(TypingStop.FocusLost, result.Stop);
        Assert.Same(TestWindows.Game, h.Foreground.Current);
        Assert.Equal(2, h.Injector.Calls.Count);
    }

    // Aborts and releases

    [Fact]
    public void Focus_loss_releases_everything_with_no_Enter_and_no_Esc()
    {
        using var h = new ExecutorHarness();
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                h.Foreground.SwitchTo(TestWindows.Notepad);
            }
        };

        var result = h.Execute(ThreeBatches(h));

        Assert.Equal(TypingStop.FocusLost, result.Stop);
        Assert.Equal(EscapeOutcome.LeftOpen, result.Escape);
        Assert.Equal(2, h.Injector.Calls.Count);
        Assert.Empty(h.Injector.DownKeys);
        Assert.DoesNotContain(h.Injector.Calls, c => c.InsertedEvents.Any(IsEnterDown));
        Assert.DoesNotContain(h.Injector.Calls, c => c.Events.Any(IsEscape));
    }

    [Fact]
    public void After_focus_loss_only_key_ups_are_sent()
    {
        using var h = new ExecutorHarness();
        h.Injector.InsertAll();
        h.Injector.InsertOnly(8);
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                h.Foreground.SwitchTo(TestWindows.Notepad);
            }
        };

        var result = h.Execute(h.Script(Probe));

        var after = h.Injector.Calls.Skip(2).ToList();
        Assert.NotEmpty(after);
        Assert.All(after, c => Assert.All(c.Events, e => Assert.True(e.IsKeyUp, $"{e} after focus loss")));
        Assert.Equal(EscapeOutcome.LeftOpen, result.Escape);
        Assert.Empty(h.Injector.DownKeys);
    }

    [Fact]
    public void Cancellation_stops_before_the_next_batch()
    {
        using var h = new ExecutorHarness();
        using var cancellation = new CancellationTokenSource();
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                cancellation.Cancel();
            }
        };

        var result = h.ExecuteCancellable(h.Script(new string('a', 29), fast: false, batchPauseMs: 0), cancellation.Token);

        Assert.Equal(TypingStop.Cancelled, result.Stop);
        Assert.Equal(["Send(2)", "Send(56)", "Send(2)"], h.Log.Only("Send("));
        Assert.Equal(EscapeOutcome.Sent, result.Escape);
        Assert.Equal(EscapePress(h), h.Injector.Calls[2].Events);
    }

    [Fact]
    public void Cancellation_during_a_wait_stops_at_once()
    {
        using var h = new ExecutorHarness();
        using var cancellation = new CancellationTokenSource();
        h.Delay.DuringWait = d =>
        {
            if (d == TimeSpan.FromMilliseconds(10))
            {
                cancellation.Cancel();
            }
        };
        var start = h.Time.GetTimestamp();

        var result = h.ExecuteCancellable(ThreeBatches(h), cancellation.Token);

        Assert.Equal(TypingStop.Cancelled, result.Stop);
        Assert.Equal(["Send(2)", "Send(56)", "Send(2)"], h.Log.Only("Send("));
        Assert.Equal(TimeSpan.FromMilliseconds(25), h.Time.GetElapsedTime(start));
    }

    [Fact]
    public void A_cancel_between_the_checks_and_Send_lets_that_batch_go_then_releases()
    {
        using var h = new ExecutorHarness();
        using var cancellation = new CancellationTokenSource();
        var script = ThreeBatches(h);
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                cancellation.Cancel();
            }
        };

        var result = h.ExecuteCancellable(script, cancellation.Token);

        Assert.Equal(TypingStop.Cancelled, result.Stop);
        Assert.Equal(script.Batches[1].Events.Length, h.Injector.Calls[1].Inserted);
        Assert.DoesNotContain("Send(6)", h.Log.Entries);
        Assert.Empty(h.Injector.DownKeys);
        Assert.Equal(EscapeOutcome.Sent, result.Escape);
    }

    [Theory]
    [InlineData(VirtualKeys.LeftShift)]
    [InlineData(VirtualKeys.RightShift)]
    [InlineData(VirtualKeys.LeftControl)]
    [InlineData(VirtualKeys.RightControl)]
    [InlineData(VirtualKeys.LeftAlt)]
    [InlineData(VirtualKeys.RightAlt)]
    [InlineData(VirtualKeys.LeftWindows)]
    [InlineData(VirtualKeys.RightWindows)]
    public void A_modifier_pressed_mid_message_aborts_before_the_next_batch(ushort modifier)
    {
        using var h = new ExecutorHarness();
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                h.Keyboard.Press(modifier);
            }
        };

        var result = h.Execute(ThreeBatches(h));

        Assert.Equal(TypingStop.ModifierPressed, result.Stop);
        Assert.Equal(["Send(2)", "Send(56)"], h.Log.Only("Send("));
    }

    [Fact]
    public void Holding_Ctrl_at_an_abort_sends_Esc_only_after_Ctrl_is_released()
    {
        using var h = new ExecutorHarness();
        long heldAt = 0;
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                heldAt = h.Time.GetTimestamp();
                h.Keyboard.HoldUntil(VirtualKeys.LeftControl, TimeSpan.FromMilliseconds(40));
            }
        };

        var result = h.Execute(ThreeBatches(h));

        Assert.Equal(TypingStop.ModifierPressed, result.Stop);
        Assert.Equal(EscapeOutcome.Sent, result.Escape);
        var escape = h.Injector.Calls[^1];
        Assert.Equal(EscapePress(h), escape.Events);
        Assert.True(h.Since(heldAt, escape) >= TimeSpan.FromMilliseconds(40));
    }

    [Fact]
    public void A_modifier_that_never_comes_up_means_no_Esc()
    {
        using var h = new ExecutorHarness();
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                h.Keyboard.Press(VirtualKeys.LeftControl);
            }
        };

        var result = h.Execute(ThreeBatches(h));

        Assert.Equal(TypingStop.ModifierPressed, result.Stop);
        Assert.Equal(EscapeOutcome.LeftOpen, result.Escape);
        Assert.DoesNotContain(h.Injector.Calls, c => c.Events.Any(IsEscape));
    }

    [Fact]
    public void InputBlocked_after_chat_opened_releases_and_reports_chat_left_open()
    {
        using var h = new ExecutorHarness();
        h.Injector.InsertAll();
        h.Injector.InsertAll();
        h.Injector.InsertOnly(0);

        var result = h.Execute(ThreeBatches(h));

        Assert.Equal(TypingStop.InputBlocked, result.Stop);
        Assert.Equal(EscapeOutcome.LeftOpen, result.Escape);
        Assert.Equal(3, h.Injector.Calls.Count);
        Assert.DoesNotContain(h.Injector.Calls, c => c.Events.Any(IsEscape));
        Assert.Empty(h.Injector.DownKeys);
    }

    [Fact]
    public void InputBlocked_on_the_chat_key_needs_no_Esc()
    {
        using var h = new ExecutorHarness();
        h.Injector.InsertOnly(0);

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.InputBlocked, result.Stop);
        Assert.Equal(EscapeOutcome.NotNeeded, result.Escape);
        Assert.False(result.MayHaveSentKeys);
        Assert.Single(h.Injector.Calls);
    }

    [Fact]
    public void A_partial_insert_releases_what_its_prefix_left_down_in_reverse_order()
    {
        // ↓Shift ↓G ↑G ↓G ↑Shift ↓Space ↓G ↓O went in: G, Space and O are down, pressed in that order.
        using var h = new ExecutorHarness();
        h.Injector.InsertAll();
        h.Injector.InsertOnly(8);

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.PartialInsert, result.Stop);
        Assert.Equal(10, result.EventsSent);
        Assert.Equal([Up(h, 'o'), Up(h, ' '), Up(h, 'g')], h.Injector.Calls[2].Events);
        Assert.Empty(h.Injector.DownKeys);
        Assert.Equal(EscapeOutcome.Sent, result.Escape);
    }

    [Fact]
    public void A_partial_insert_that_includes_Enter_counts_as_typed_without_Esc()
    {
        // 16 of 17: Enter's key-down went in, its key-up didn't.
        using var h = new ExecutorHarness();
        h.Injector.InsertAll();
        h.Injector.InsertOnly(16);

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.Completed, result.Stop);
        Assert.Equal(EscapeOutcome.NotNeeded, result.Escape);
        Assert.NotEqual(0, result.CompletedTimestamp);
        Assert.Equal([KeyEvent.Up(h.Layout.MapVirtualKey(VirtualKeys.Enter), KeySendMode.VirtualKey)], h.Injector.Calls[2].Events);
        Assert.Equal(3, h.Injector.Calls.Count);
        Assert.Empty(h.Injector.DownKeys);
    }

    [Fact]
    public void An_injector_exception_still_releases_every_key_the_batch_pressed()
    {
        using var h = new ExecutorHarness();
        var script = ThreeBatches(h);
        h.Injector.InsertAll();
        h.Injector.Throw(new InvalidOperationException("SendInput failed."), applied: 20);

        var result = h.Execute(script);

        Assert.Equal(TypingStop.Failed, result.Stop);
        Assert.True(result.MayHaveSentKeys);
        var pressed = script.Batches[1].Events.Where(e => !e.IsKeyUp).Select(e => (e.Key, e.Mode)).ToHashSet();
        var released = h.Injector.Calls[2].Events;
        Assert.All(released, e => Assert.True(e.IsKeyUp));
        Assert.True(pressed.SetEquals(released.Select(e => (e.Key, e.Mode))), "Every key the batch pressed is released, once.");
        Assert.Equal(pressed.Count, released.Count);
        Assert.Empty(h.Injector.DownKeys);
        Assert.Contains(1104, h.Logger.EventIds);
    }

    [Fact]
    public void An_injector_exception_on_the_chat_key_may_have_sent_keys_and_leaves_chat_maybe_open()
    {
        using var h = new ExecutorHarness();
        h.Injector.Throw(new InvalidOperationException("SendInput failed."));

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.Failed, result.Stop);
        Assert.True(result.MayHaveSentKeys);
        Assert.Equal(0, result.EventsSent);
        Assert.Equal(EscapeOutcome.MayBeOpen, result.Escape);
        Assert.Equal([KeyEvent.Up(h.Layout.MapVirtualKey(VirtualKeys.T), KeySendMode.VirtualKey)], h.Injector.Calls[1].Events);
        Assert.DoesNotContain(h.Injector.Calls, c => c.Events.Any(IsEscape));
    }

    [Fact]
    public void An_injector_exception_in_the_last_batch_sends_only_key_ups()
    {
        using var h = new ExecutorHarness();
        h.Injector.InsertAll();
        h.Injector.Throw(new InvalidOperationException("SendInput failed."), applied: 9);

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.Failed, result.Stop);
        Assert.Equal(EscapeOutcome.MayBeOpen, result.Escape);
        var after = h.Injector.Calls.Skip(2).ToList();
        Assert.NotEmpty(after);
        Assert.All(after, c => Assert.All(c.Events, e => Assert.True(e.IsKeyUp, $"{e} after the failure")));
        Assert.Contains(after, c => c.Events.Contains(KeyEvent.Up(h.Layout.MapVirtualKey(VirtualKeys.Enter), KeySendMode.VirtualKey)));
        Assert.DoesNotContain(h.Injector.Calls, c => c.InsertedEvents.Any(IsEnterDown));
        Assert.DoesNotContain(after, c => c.Events.Any(IsEscape));
        Assert.Empty(h.Injector.DownKeys);
    }

    [Fact]
    public void An_injector_exception_in_a_middle_batch_closes_chat_with_Esc()
    {
        using var h = new ExecutorHarness();
        h.Injector.InsertAll();
        h.Injector.InsertAll();
        h.Injector.Throw(new InvalidOperationException("SendInput failed."), applied: 5);

        var result = h.Execute(h.Script(new string('a', 56), fast: false));

        Assert.Equal(TypingStop.Failed, result.Stop);
        Assert.Equal(EscapeOutcome.Sent, result.Escape);
        Assert.Equal(EscapePress(h), h.Injector.Calls[^1].Events);
        Assert.Empty(h.Injector.DownKeys);
    }

    [Fact]
    public void A_short_release_is_retried_once()
    {
        using var h = new ExecutorHarness();
        h.Injector.InsertAll();
        h.Injector.InsertOnly(8);
        h.Injector.InsertOnly(1);

        var result = h.Execute(h.Script(Probe));

        var calls = h.Injector.Calls;
        Assert.Equal([Up(h, 'o'), Up(h, ' '), Up(h, 'g')], calls[2].Events);
        Assert.Equal(1, calls[2].Inserted);
        Assert.Equal([Up(h, ' '), Up(h, 'g')], calls[3].Events);
        Assert.Equal(EscapePress(h), calls[4].Events);
        Assert.Equal(5, calls.Count);
        Assert.Empty(h.Injector.DownKeys);
        Assert.Equal(TypingStop.PartialInsert, result.Stop);
    }

    [Fact]
    public void Release_failure_is_logged_not_thrown()
    {
        using var h = new ExecutorHarness();
        h.Injector.InsertAll();
        h.Injector.InsertOnly(8);
        h.Injector.Throw(new InvalidOperationException("SendInput failed."));

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.PartialInsert, result.Stop);
        var entry = Assert.Single(h.Logger.Entries, e => e.EventId.Id == 1105);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    // Stalls

    [Fact]
    public void A_wait_overshooting_by_more_than_250_ms_stops_as_stalled()
    {
        using var h = new ExecutorHarness();
        h.Delay.Overshoots.Enqueue(TimeSpan.FromMilliseconds(251));

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.Stalled, result.Stop);
        Assert.Equal(["Send(2)", "Send(2)"], h.Log.Only("Send("));
        Assert.Equal(EscapePress(h), h.Injector.Calls[1].Events);
        Assert.Contains(1108, h.Logger.EventIds);
    }

    [Fact]
    public void A_wait_overshooting_by_exactly_250_ms_is_allowed()
    {
        using var h = new ExecutorHarness();
        h.Delay.Overshoots.Enqueue(TypingLimits.StallLimit);

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TimeSpan.FromMilliseconds(250), TypingLimits.StallLimit);
        Assert.Equal(TypingStop.Completed, result.Stop);
    }

    [Fact]
    public void A_stall_with_a_zero_batch_pause_is_detected()
    {
        using var h = new ExecutorHarness();
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                h.Time.Advance(TimeSpan.FromMilliseconds(251));
            }
        };

        var result = h.Execute(h.Script(Alphabet + "123", batchPauseMs: 0));

        Assert.Equal(TypingStop.Stalled, result.Stop);
        Assert.DoesNotContain("Send(6)", h.Log.Entries);
        Assert.DoesNotContain("Wait(0)", h.Log.Entries);
    }

    [Fact]
    public void A_stall_inside_a_send_is_detected_before_the_next_batch()
    {
        using var h = new ExecutorHarness();
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                h.Time.Advance(TimeSpan.FromMilliseconds(300));
            }
        };

        var result = h.Execute(ThreeBatches(h));

        Assert.Equal(TypingStop.Stalled, result.Stop);
        Assert.DoesNotContain("Send(6)", h.Log.Entries);
        Assert.Equal(EscapeOutcome.Sent, result.Escape);
    }

    // Esc

    [Fact]
    public void Esc_after_an_early_abort_waits_out_the_rest_of_the_chat_open_wait()
    {
        using var h = new ExecutorHarness();
        using var cancellation = new CancellationTokenSource();
        var chatOpenWait = TimeSpan.FromMilliseconds(100);
        h.Delay.DuringWait = _ => cancellation.Cancel();

        var result = h.ExecuteCancellable(h.Script(Probe, chatOpenWaitMs: 100), cancellation.Token);

        Assert.Equal(TypingStop.Cancelled, result.Stop);
        Assert.Equal(EscapeOutcome.Sent, result.Escape);
        Assert.Equal([chatOpenWait, chatOpenWait], h.Delay.Requested);
        var calls = h.Injector.Calls;
        Assert.Equal(EscapePress(h), calls[1].Events);
        Assert.True(h.Since(calls[0].Timestamp, calls[1]) >= chatOpenWait);
    }

    [Theory]
    [MemberData(nameof(CausesBeforeTheChatKey))]
    public void No_Esc_when_the_chat_key_never_went_in(string cause)
    {
        using var h = new ExecutorHarness();
        var press = h.Press();
        switch (cause)
        {
            case "press too old":
                h.Time.Advance(TimeSpan.FromMilliseconds(451));
                break;
            case "keys held":
                h.Keyboard.Press(VirtualKeys.LeftAlt);
                break;
            case "focus lost":
                h.Foreground.SwitchTo(TestWindows.Notepad);
                break;
            case "input blocked on the chat key":
                h.Injector.InsertOnly(0);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(cause), cause, null);
        }

        var result = h.Execute(h.Script(Probe), press);

        Assert.NotEqual(TypingStop.Completed, result.Stop);
        Assert.Equal(EscapeOutcome.NotNeeded, result.Escape);
        Assert.DoesNotContain(h.Injector.Calls, c => c.Events.Any(IsEscape));
    }

    [Fact]
    public void No_Esc_when_the_target_is_no_longer_in_front_and_chat_is_reported_left_open()
    {
        using var h = new ExecutorHarness();
        h.Injector.BeforeSend = i =>
        {
            if (i == 1)
            {
                h.Foreground.SwitchTo(TestWindows.Notepad);
            }
        };

        var result = h.Execute(ThreeBatches(h));

        Assert.Equal(EscapeOutcome.LeftOpen, result.Escape);
        Assert.DoesNotContain(h.Injector.Calls, c => c.Events.Any(IsEscape));
        Assert.Contains(h.Logger.Entries, e => e.EventId.Id == 1107 && e.Message.EndsWith("window changed", StringComparison.Ordinal));
    }

    [Fact]
    public void Esc_goes_by_virtual_key()
    {
        using var h = new ExecutorHarness();
        using var cancellation = new CancellationTokenSource();
        h.Delay.DuringWait = _ => cancellation.Cancel();

        var result = h.ExecuteCancellable(h.Script(Probe), cancellation.Token);

        Assert.Equal(EscapeOutcome.Sent, result.Escape);
        var escape = new PhysicalKey(VirtualKeys.Escape, 0x01, false);
        Assert.Equal([KeyEvent.Down(escape, KeySendMode.VirtualKey), KeyEvent.Up(escape, KeySendMode.VirtualKey)], h.Injector.Calls[^1].Events);
    }

    [Fact]
    public void A_partly_inserted_Esc_is_released()
    {
        using var h = new ExecutorHarness();
        using var cancellation = new CancellationTokenSource();
        h.Delay.DuringWait = _ => cancellation.Cancel();
        h.Injector.InsertAll();
        h.Injector.InsertOnly(1);

        var result = h.ExecuteCancellable(h.Script(Probe), cancellation.Token);

        Assert.Equal(EscapeOutcome.Sent, result.Escape);
        var calls = h.Injector.Calls;
        Assert.Equal(EscapePress(h), calls[1].Events);
        Assert.Equal([KeyEvent.Up(h.Escape, KeySendMode.VirtualKey)], calls[2].Events);
        Assert.Empty(h.Injector.DownKeys);
    }

    [Fact]
    public void A_refused_Esc_reports_chat_left_open()
    {
        using var h = new ExecutorHarness();
        using var cancellation = new CancellationTokenSource();
        h.Delay.DuringWait = _ => cancellation.Cancel();
        h.Injector.InsertAll();
        h.Injector.InsertOnly(0);

        var result = h.ExecuteCancellable(h.Script(Probe), cancellation.Token);

        Assert.Equal(EscapeOutcome.LeftOpen, result.Escape);
        Assert.Contains(h.Logger.Entries, e => e.EventId.Id == 1107 && e.Message.EndsWith("Esc refused", StringComparison.Ordinal));
    }

    // Never-rules and results

    [Theory]
    [MemberData(nameof(AbortCauses))]
    public void No_Enter_key_down_is_sent_after_an_abort(string cause)
    {
        using var h = new ExecutorHarness();

        var result = Abort(h, cause);

        Assert.NotEqual(TypingStop.Completed, result.Stop);
        Assert.DoesNotContain(h.Injector.Calls, c => c.InsertedEvents.Any(IsEnterDown));
    }

    [Theory]
    [MemberData(nameof(AbortCauses))]
    public void No_key_is_left_down_after_any_abort(string cause)
    {
        using var h = new ExecutorHarness();

        var result = Abort(h, cause);

        Assert.NotEqual(TypingStop.Completed, result.Stop);
        Assert.Empty(h.Injector.DownKeys);
    }

    [Fact]
    public void A_completed_run_reports_when_Enter_went_in()
    {
        using var h = new ExecutorHarness();
        h.Injector.BeforeSend = _ => h.Time.Advance(OneMs);

        var result = h.Execute(h.Script(Probe));

        Assert.Equal(TypingStop.Completed, result.Stop);
        Assert.Equal(h.Injector.Calls[^1].Timestamp, result.CompletedTimestamp);
    }

    [Fact]
    public void Warm_up_sends_no_keys()
    {
        using var h = new ExecutorHarness();

        h.Executor.WarmUp();

        Assert.Equal(1, h.Injector.WarmUpCount);
        Assert.Empty(h.Injector.Calls);
        Assert.Equal([OneMs], h.Delay.Requested);
    }

    /// <summary>The chat key, then text batches of 56 and 6 events, with Fast typing on.</summary>
    private static TypingScript ThreeBatches(ExecutorHarness h) => h.Script(Alphabet + "123");

    private static KeyEvent[] EscapePress(ExecutorHarness h) =>
        [KeyEvent.Down(h.Escape, KeySendMode.VirtualKey), KeyEvent.Up(h.Escape, KeySendMode.VirtualKey)];

    private static KeyEvent Up(ExecutorHarness h, char character) =>
        KeyEvent.Up(h.Layout.MapCharacter(character)!.Value.Key, KeySendMode.ScanCode);

    private static bool IsEnterDown(KeyEvent e) => !e.IsKeyUp && (e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey == VirtualKeys.Enter
        : e.Key.ScanCode == 0x1C);

    private static bool IsEscape(KeyEvent e) => e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey == VirtualKeys.Escape
        : e.Key.ScanCode == 0x01;

    /// <summary>Sets up <paramref name="cause"/> and runs a script into it; every cause stops the run.</summary>
    private static TypingResult Abort(ExecutorHarness h, string cause)
    {
        var threeBatches = ThreeBatches(h);
        var probe = h.Script(Probe);
        using var cancellation = new CancellationTokenSource();
        switch (cause)
        {
            case "keys held":
                h.Keyboard.Press(VirtualKeys.LeftShift);
                return h.Execute(threeBatches);
            case "press too old":
                var press = h.Press();
                h.Time.Advance(TimeSpan.FromMilliseconds(451));
                return h.Execute(threeBatches, press);
            case "focus lost":
                h.Injector.BeforeSend = i => SwitchAway(h, i);
                return h.Execute(threeBatches);
            case "modifier pressed":
                h.Injector.BeforeSend = i => PressAlt(h, i);
                return h.Execute(threeBatches);
            case "stalled":
                h.Injector.BeforeSend = i => Stall(h, i);
                return h.Execute(threeBatches);
            case "input blocked":
                h.Injector.InsertAll();
                h.Injector.InsertOnly(0);
                return h.Execute(threeBatches);
            case "partial insert":
                // With Fast typing, the first 30 events of the batch leave keys down.
                h.Injector.InsertAll();
                h.Injector.InsertOnly(30);
                return h.Execute(threeBatches);
            case "partial insert before Enter":
                h.Injector.InsertAll();
                h.Injector.InsertOnly(15);
                return h.Execute(probe);
            case "cancelled":
                h.Delay.DuringWait = d => CancelOnBatchPause(cancellation, d);
                return h.ExecuteCancellable(threeBatches, cancellation.Token);
            case "injector exception":
                h.Injector.InsertAll();
                h.Injector.Throw(new InvalidOperationException("SendInput failed."), applied: 20);
                return h.Execute(threeBatches);
            case "injector exception in the last batch":
                h.Injector.InsertAll();
                h.Injector.Throw(new InvalidOperationException("SendInput failed."), applied: 9);
                return h.Execute(probe);
            default:
                throw new ArgumentOutOfRangeException(nameof(cause), cause, null);
        }
    }

    private static void SwitchAway(ExecutorHarness h, int call)
    {
        if (call == 1)
        {
            h.Foreground.SwitchTo(TestWindows.Notepad);
        }
    }

    private static void PressAlt(ExecutorHarness h, int call)
    {
        if (call == 1)
        {
            h.Keyboard.Press(VirtualKeys.LeftAlt);
        }
    }

    private static void Stall(ExecutorHarness h, int call)
    {
        if (call == 1)
        {
            h.Time.Advance(TimeSpan.FromMilliseconds(300));
        }
    }

    private static void CancelOnBatchPause(CancellationTokenSource cancellation, TimeSpan duration)
    {
        if (duration == TimeSpan.FromMilliseconds(10))
        {
            cancellation.Cancel();
        }
    }
}
