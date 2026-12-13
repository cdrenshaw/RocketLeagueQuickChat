using System.Collections.Concurrent;
using System.Diagnostics;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using static RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support.TestBindings;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Input;

/// <summary>
/// The thread, the queue and the events, with a real message-only window and a fake desktop. Except for the last, they need
/// no desktop session, so CI runs them.
/// </summary>
public sealed class InputMessageLoopTests
{
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(5);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Before_it_starts_nothing_waits_and_nothing_is_registered()
    {
        using var test = new TestLoop();

        Assert.True(test.Loop.SuspendForCaptureAsync(Cancellation).IsCompletedSuccessfully);
        Assert.True(test.Loop.ResumeAfterCaptureAsync(Cancellation).IsCompletedSuccessfully);
        Assert.Equal(TaskStatus.RanToCompletion, test.Loop.ProbeAsync(F13, Cancellation).Status);
        Assert.True(test.Loop.SuspendColliding(new HashSet<ushort> { F13.Key }, Generous));
        test.Loop.ResumeSuspended();

        Assert.Same(HotkeyStatus.Initial, test.Loop.Status);
        Assert.Same(ForegroundWindow.None, test.Loop.Current);
        Assert.Empty(test.Registrar.Log);
    }

    [Fact]
    public void Start_returns_with_everything_queued_so_far_applied()
    {
        using var test = new TestLoop();
        test.Windows.Foreground = FakeWindows.Game;
        test.Loop.SetBindings([Bind(1, F13)]);
        test.Loop.SetArmingInputs(InGame);

        test.Loop.Start();

        Assert.Equal((ArmingVerdict.Armed, 1), (test.Loop.Status.Verdict, test.Loop.Status.Registered));
        Assert.True(test.Loop.Current.IsGame);
        Assert.Same(test.Loop.Current, test.Loop.LastOtherWindow);
        Assert.NotEqual(0, test.Loop.Window);
    }

    [Fact]
    public void Bindings_changed_after_the_call_change_nothing()
    {
        using var test = new TestLoop();
        List<HotkeyBinding> bindings = [Bind(1, F13)];
        test.Loop.SetArmingInputs(Everywhere);
        test.Loop.SetBindings(bindings);
        bindings.Clear();

        test.Loop.Start();

        Assert.Equal(1, test.Loop.Status.Registered);
    }

    [Fact]
    public async Task Hotkeys_are_only_ever_touched_on_the_input_thread()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Loop.SetBindings([Bind(1, F14)]);
        _ = await test.Loop.ProbeAsync(CtrlF13, Cancellation);
        test.Loop.Stop();

        Assert.DoesNotContain(Environment.CurrentManagedThreadId, test.Registrar.Threads);
        Assert.Single(test.Registrar.Threads);
    }

    // A run typing into the window the player left is cancelled before its hotkeys are touched.
    [Fact]
    public async Task Leaving_the_game_is_raised_before_the_hotkeys_go_and_the_new_status_after()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Statuses.Clear();
        var heldWhenRaised = -1;
        test.Loop.Changed += (_, _) => heldWhenRaised = test.Registrar.Held.Count;

        test.Windows.Foreground = FakeWindows.Browser;
        test.Tick();
        await test.SettleAsync();

        Assert.Equal(1, heldWhenRaised);
        var raised = Assert.Single(test.Statuses);
        Assert.Equal((ArmingVerdict.GameNotInFront, 0), (raised.Verdict, raised.Registered));
        Assert.Same(test.Loop.Status, raised);
    }

    [Fact]
    public async Task Changed_is_raised_with_both_windows_set_and_its_handlers_cant_keep_the_keys()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        var id = test.Registrar.IdOf(F13);
        (nint Current, nint Other) seen = default;
        test.Loop.Changed += (_, _) =>
        {
            seen = (test.Loop.Current.Handle, test.Loop.LastOtherWindow.Handle);
            throw new InvalidOperationException("A handler's bug.");
        };

        test.Windows.Foreground = FakeWindows.Browser;
        test.Press(id);
        await test.SettleAsync();

        Assert.Equal((FakeWindows.Browser, FakeWindows.Browser), seen);
        Assert.Empty(test.Registrar.Held);
        Assert.Equal([4007], test.Logger.EventIds.Where(e => e is >= 4005 and <= 4007));
    }

    [Fact]
    public async Task A_question_asked_while_the_keys_are_being_let_go_is_still_answered()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        Task<ProbeResult>? late = null;
        test.Registrar.OnUnregister = () => late = test.Loop.ProbeAsync(F14, Cancellation);

        test.Loop.Stop();

        Assert.Equal(ProbeResult.Free, await late!.WaitAsync(Generous, Cancellation));
        Assert.Equal(["+1 F13", "-1"], test.Registrar.Log);
    }

    [Fact]
    public void The_thread_is_made_for_it_and_never_pumps_messages_inside_a_lock()
    {
        using var test = new TestLoop();
        Thread? thread = null;
        test.Loop.Changed += (_, _) => thread = Thread.CurrentThread;
        test.Windows.Foreground = FakeWindows.Game;

        test.Loop.Start();

        Assert.Equal(("RLQC.Input", true, ApartmentState.MTA), (thread!.Name, thread.IsBackground, thread.GetApartmentState()));
        Assert.Equal(ThreadPriority.AboveNormal, thread.Priority);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_press_carries_its_quick_chat_its_chord_Caps_Lock_and_the_time(bool capsLockOn)
    {
        using var test = TestLoop.StartArmed(Bind(1, F13), Bind(2, CtrlF13));
        test.Time.Advance(TimeSpan.FromMinutes(1));
        test.CapsLockOn = capsLockOn;

        test.Press(test.Registrar.IdOf(CtrlF13));
        await test.SettleAsync();

        var press = Assert.Single(test.Presses);
        Assert.Equal((Bind(2, CtrlF13), capsLockOn), (new HotkeyBinding(press.ChatId, press.Chord), press.CapsLockOn));
        Assert.InRange(test.Time.GetElapsedTime(press.Timestamp), TimeSpan.Zero, Generous);
    }

    // The test's clock stands still, so all the age there is comes from the time in Windows' queue.
    [Fact]
    public async Task A_press_that_had_to_wait_is_as_old_as_its_wait()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        using (test.Block(test.Registrar.IdOf(F13)))
        {
            test.Press(test.Registrar.IdOf(F13));
            await Task.Delay(TimeSpan.FromMilliseconds(600), Cancellation);
        }

        await test.SettleAsync();

        var age = test.Time.GetElapsedTime(test.Presses.Last().Timestamp);
        Assert.InRange(age, TypingLimits.MaxStartDelay, Generous);
    }

    [Fact]
    public async Task A_press_still_queued_when_its_chord_moves_to_another_quick_chat_is_dropped()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13), Bind(9, F14));
        var oldId = test.Registrar.IdOf(F13);
        using (test.Block(test.Registrar.IdOf(F14)))
        {
            test.Loop.SetBindings([Bind(2, F13)]);
            test.Press(oldId);
        }

        Assert.True(SpinWait.SpinUntil(() => test.DroppedPresses == 1, Generous));
        test.Press(test.Registrar.IdOf(F13));
        await test.SettleAsync();

        Assert.Equal([Bind(9, F14).ChatId, Bind(2, F13).ChatId], test.Presses.Select(p => p.ChatId));
    }

    [Fact]
    public async Task A_press_that_beats_the_window_change_is_judged_by_the_new_window()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        var id = test.Registrar.IdOf(F13);
        test.Windows.Foreground = FakeWindows.Browser;

        test.Press(id);
        await test.SettleAsync();

        Assert.Empty(test.Presses);
        Assert.Equal((ArmingVerdict.GameNotInFront, 0), (test.Loop.Status.Verdict, test.Loop.Status.Registered));
        Assert.Equal(FakeWindows.Browser, test.Loop.Current.Handle);
    }

    // The run from before is cancelled, not the one this press starts.
    [Fact]
    public async Task A_press_after_coming_back_comes_after_the_news_of_leaving()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13), Bind(2, F14));
        ConcurrentQueue<string> order = new();
        test.Loop.Changed += (_, window) => order.Enqueue(window.Handle == 0 ? "gone" : "back");
        test.Loop.Pressed += (_, press) =>
        {
            order.Enqueue(press.Chord == F13 ? "first" : "second");
            if (press.Chord == F13)
            {
                test.Loop.NoteWindowEvent(PInvoke.EVENT_SYSTEM_FOREGROUND, FakeWindows.Browser);
            }
        };

        using (test.Block(test.Registrar.IdOf(F13)))
        {
            test.Press(test.Registrar.IdOf(F14));
        }

        await test.SettleAsync();

        Assert.Equal(["first", "gone", "back", "second"], order);
    }

    [Fact]
    public async Task The_window_in_front_is_followed_and_the_last_other_one_kept()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Changes.Clear();

        foreach (var window in (nint[])[FakeWindows.Browser, FakeWindows.Own, 0, FakeWindows.Game])
        {
            test.Windows.Foreground = window;
            test.Tick();
            Assert.True(SpinWait.SpinUntil(() => test.Loop.Current.Handle == window, Generous));
            Assert.Equal(window is FakeWindows.Own or 0 ? FakeWindows.Browser : window, test.Loop.LastOtherWindow.Handle);
        }

        await test.SettleAsync();
        Assert.Equal([FakeWindows.Browser, FakeWindows.Own, 0, FakeWindows.Game], test.Changes.Select(c => c.Handle));
        Assert.Equal(1, test.Loop.Status.Registered);
    }

    // The player gets from the game to RL Quick Chat through one of these, and "Use this window" has to mean the game.
    [Theory]
    [InlineData("explorer.exe")]
    [InlineData("Explorer.EXE")]
    [InlineData("StartMenuExperienceHost.exe")]
    [InlineData("SearchHost.exe")]
    [InlineData("SearchApp.exe")]
    [InlineData("ShellExperienceHost.exe")]
    [InlineData("ShellHost.exe")]
    [InlineData("LockApp.exe")]
    public async Task Windows_own_switcher_taskbar_and_Start_are_never_the_last_other_window(string shell)
    {
        const nint Shell = 40;
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Windows[Shell] = new(4, 400, shell, "Task Switching");
        test.Changes.Clear();

        foreach (var window in (nint[])[Shell, FakeWindows.Own])
        {
            test.Windows.Foreground = window;
            test.Tick();
            await test.SettleAsync();
        }

        Assert.Equal([Shell, FakeWindows.Own], test.Changes.Select(c => c.Handle));
        Assert.Equal(FakeWindows.Game, test.Loop.LastOtherWindow.Handle);
        Assert.Empty(test.Registrar.Held);
    }

    // Kept minimized, it would never read as the game, whatever the settings.
    [Fact]
    public async Task The_game_is_still_the_last_other_window_as_it_was_before_it_was_minimized()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));

        test.Windows[FakeWindows.Game] = test.Windows[FakeWindows.Game] with { IsMinimized = true };
        test.Tick();
        await test.SettleAsync();
        Assert.True(test.Loop.Current.IsMinimized);
        Assert.Empty(test.Registrar.Held);

        test.Windows.Foreground = FakeWindows.Own;
        test.Tick();
        await test.SettleAsync();
        Assert.Equal((FakeWindows.Game, true), (test.Loop.LastOtherWindow.Handle, test.Loop.LastOtherWindow.IsGame));
    }

    // Both window changes can be waiting by the time the thread looks, and then it finds the same window as before. The
    // keys typed meanwhile went to the other one.
    [Fact]
    public async Task A_window_that_left_the_front_and_came_back_is_reported_gone_first()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Changes.Clear();
        test.Statuses.Clear();
        test.Loop.Pressed += (_, _) =>
        {
            test.Loop.NoteWindowEvent(PInvoke.EVENT_SYSTEM_FOREGROUND, FakeWindows.Browser);
            test.Loop.NoteWindowEvent(PInvoke.EVENT_SYSTEM_FOREGROUND, FakeWindows.Game);
        };

        test.Press(test.Registrar.IdOf(F13));
        await test.SettleAsync();

        // The next look has nothing to report.
        test.Tick();
        await test.SettleAsync();

        Assert.Equal([0, FakeWindows.Game], test.Changes.Select(c => c.Handle));
        Assert.Equal(FakeWindows.Game, test.Loop.LastOtherWindow.Handle);
        Assert.Empty(test.Statuses);
        Assert.Equal(1, test.Registrar.IdOf(F13));
    }

    // Called as Windows does it: on the input thread, with nothing to say which loop it's for. Waiting for the tick each
    // time would take about ten seconds.
    [Fact]
    public unsafe void A_window_event_wakes_the_loop_every_time()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Changes.Clear();
        delegate* unmanaged[Stdcall]<HWINEVENTHOOK, uint, HWND, int, int, uint, uint, void> callback = &InputMessageLoop.OnWinEvent;
        test.Loop.Pressed += (_, _) => callback(default, PInvoke.EVENT_SYSTEM_FOREGROUND, new HWND(FakeWindows.Browser), 0, 0, 0, 0);

        var start = Stopwatch.GetTimestamp();
        for (var i = 1; i <= 10; i++)
        {
            test.Press(test.Registrar.IdOf(F13));
            Assert.True(SpinWait.SpinUntil(() => test.Changes.Count == 2 * i, Generous));
        }

        Assert.InRange(Stopwatch.GetElapsedTime(start), TimeSpan.Zero, Generous);
    }

    [Theory]
    [InlineData(PInvoke.EVENT_SYSTEM_FOREGROUND, (long)FakeWindows.Game)]
    [InlineData(PInvoke.EVENT_SYSTEM_MINIMIZEEND, (long)FakeWindows.Browser)]
    public async Task A_window_event_that_changes_nothing_raises_nothing(uint winEvent, long window)
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Changes.Clear();
        test.Loop.Pressed += (_, _) => test.Loop.NoteWindowEvent(winEvent, (nint)window);

        test.Press(test.Registrar.IdOf(F13));
        await test.SettleAsync();

        Assert.Empty(test.Changes);
    }

    [Fact]
    public async Task A_tick_that_finds_nothing_new_raises_nothing()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Changes.Clear();
        test.Statuses.Clear();

        test.Tick();
        await test.SettleAsync();

        Assert.Empty(test.Changes);
        Assert.Empty(test.Statuses);
        Assert.Equal(1, test.Windows.Snapshots);
    }

    [Fact]
    public void The_window_in_front_is_checked_again_within_seconds_with_no_event_at_all()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));

        test.Windows.Foreground = FakeWindows.Browser;

        Assert.True(SpinWait.SpinUntil(() => test.Loop.Status.Registered == 0, Generous));
    }

    [Fact]
    public async Task New_detection_settings_judge_both_windows_again()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Windows.Foreground = FakeWindows.Own;
        test.Tick();
        await test.SettleAsync();
        test.Changes.Clear();

        test.Loop.SetGameDetection(GameDetection.Create("browser.exe", "").Value);
        await test.SettleAsync();

        Assert.False(test.Loop.LastOtherWindow.IsGame);
        Assert.Equal(FakeWindows.Own, Assert.Single(test.Changes).Handle);
    }

    [Fact]
    public async Task New_detection_settings_arm_at_once()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Windows.Foreground = FakeWindows.Browser;
        test.Tick();

        test.Loop.SetGameDetection(GameDetection.Create("browser.exe", "").Value);
        await test.SettleAsync();

        Assert.Equal((ArmingVerdict.Armed, 1), (test.Loop.Status.Verdict, test.Loop.Status.Registered));

        // And they stay: the next look uses them too.
        test.Tick();
        await test.SettleAsync();
        Assert.Equal((ArmingVerdict.Armed, 1), (test.Loop.Status.Verdict, test.Loop.Status.Registered));
    }

    [Fact]
    public async Task A_refused_chord_is_raised_after_the_status_that_holds_it()
    {
        using var test = new TestLoop();
        HotkeyStatus? seen = null;
        test.Loop.RegistrationFailed += (_, _) => seen = test.Loop.Status;
        test.Registrar.HoldElsewhere(F13);
        test.Loop.SetArmingInputs(Everywhere);
        test.Loop.SetBindings([Bind(1, F13), Bind(2, F14)]);

        test.Loop.Start();
        test.Tick();
        await test.SettleAsync();

        Assert.Equal(new RegistrationFailure(Bind(1, F13), 1409), Assert.Single(test.Failures));
        Assert.Equal((ArmingVerdict.ListeningEverywhere, 1), (seen!.Verdict, seen.Registered));
        Assert.Equal([Bind(1, F13)], seen.Failed);
    }

    [Fact]
    public async Task Our_own_window_in_front_frees_the_keys_and_keeps_the_verdict()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Loop.SetArmingInputs(Everywhere);

        test.Windows.Foreground = FakeWindows.Own;
        test.Tick();
        await test.SettleAsync();
        Assert.Equal((ArmingVerdict.ListeningEverywhere, 0), (test.Loop.Status.Verdict, test.Loop.Status.Registered));

        test.Windows.Foreground = FakeWindows.Browser;
        test.Tick();
        await test.SettleAsync();
        Assert.Equal((ArmingVerdict.ListeningEverywhere, 1), (test.Loop.Status.Verdict, test.Loop.Status.Registered));
    }

    [Fact]
    public async Task Choosing_a_key_pauses_the_hotkeys_until_its_done()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));

        await test.Loop.SuspendForCaptureAsync(Cancellation);
        Assert.Equal((ArmingVerdict.CapturingKey, 0), (test.Loop.Status.Verdict, test.Loop.Status.Registered));

        await test.Loop.ResumeAfterCaptureAsync(Cancellation);
        Assert.Equal(1, test.Loop.Status.Registered);
    }

    [Fact]
    public async Task Cancelling_a_wait_cancels_nothing_else()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        // Held, so the answer can't come before the wait for it starts.
        using (test.Block(test.Registrar.IdOf(F13)))
        {
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => test.Loop.ProbeAsync(F14, cancelled.Token).WaitAsync(Generous, Cancellation));
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => test.Loop.SuspendForCaptureAsync(cancelled.Token).WaitAsync(Generous, Cancellation));
        }

        await test.SettleAsync();

        Assert.Equal(ArmingVerdict.CapturingKey, test.Loop.Status.Verdict);
    }

    [Fact]
    public async Task What_waits_for_an_answer_never_goes_on_on_the_input_thread()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        Task<string?> next;
        using (test.Block(test.Registrar.IdOf(F13)))
        {
            next = test.Loop.ProbeAsync(F14, Cancellation).ContinueWith(
                _ => Thread.CurrentThread.Name, Cancellation, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        Assert.NotEqual("RLQC.Input", await next.WaitAsync(Generous, Cancellation));
    }

    [Fact]
    public async Task A_probe_tells_another_apps_chord_from_a_free_one_and_our_own()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Registrar.HoldElsewhere(F14);

        Assert.Equal(ProbeResult.InUse, await test.Loop.ProbeAsync(F14, Cancellation));
        Assert.Equal(ProbeResult.Free, await test.Loop.ProbeAsync(CtrlF13, Cancellation));
        Assert.Equal(ProbeResult.Free, await test.Loop.ProbeAsync(F13, Cancellation));
        Assert.Equal([F13], test.Registrar.Held.Values);
    }

    [Fact]
    public async Task Suspending_returns_once_the_chords_are_gone()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13), Bind(2, CtrlF13), Bind(3, F14));

        Assert.True(test.Loop.SuspendColliding(new HashSet<ushort> { F13.Key }, Generous));
        Assert.Equal([F14], test.Registrar.Held.Values);

        test.Loop.ResumeSuspended();
        await test.SettleAsync();
        Assert.Equal(3, test.Loop.Status.Registered);
    }

    // At the usual pace, one look a second, every round after the first would take about a second. Only the fastest counts, so
    // a busy PC can't fail this.
    [Fact]
    public async Task A_held_key_is_a_hotkey_again_soon_after_its_let_go()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        List<TimeSpan> waits = [];
        for (var i = 0; i < 5; i++)
        {
            test.Keyboard.Press(F13.Key);
            Assert.True(test.Loop.SuspendColliding(new HashSet<ushort> { F13.Key }, Generous));
            test.Loop.ResumeSuspended();
            await test.SettleAsync();
            Assert.Equal(0, test.Loop.Status.Registered);

            var released = Stopwatch.GetTimestamp();
            test.Keyboard.Release(F13.Key);
            Assert.True(SpinWait.SpinUntil(() => test.Loop.Status.Registered == 1, Generous));
            waits.Add(Stopwatch.GetElapsedTime(released));
        }

        Assert.True(waits.Skip(1).Min() < TimeSpan.FromMilliseconds(500));
        Assert.Equal(5, test.Logger.EventIds.Count(id => id == 4015));
    }

    // As above: only the fastest counts, and at the usual pace every round after the first would take about a second.
    [Fact]
    public async Task A_held_key_can_be_pressed_again_soon_after_its_let_go()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        var id = test.Registrar.IdOf(F13);
        List<TimeSpan> waits = [];
        for (var i = 1; i <= 5; i++)
        {
            test.Keyboard.Press(F13.Key);
            test.Press(id);
            test.Press(id);
            await test.SettleAsync();
            Assert.Equal(i, test.Presses.Count);

            var released = Stopwatch.GetTimestamp();
            test.Keyboard.Release(F13.Key);
            Assert.True(SpinWait.SpinUntil(() => !test.Keyboard.LastAnswer, Generous));
            waits.Add(Stopwatch.GetElapsedTime(released));
        }

        Assert.True(waits.Skip(1).Min() < TimeSpan.FromMilliseconds(500));
        Assert.Equal(5, test.Logger.EventIds.Count(e => e == 4016));
    }

    [Fact]
    public void The_tick_slows_down_again_once_no_key_is_waited_for()
    {
        using var test = new TestLoop();
        test.Keyboard.Press(F13.Key);
        test.Windows.Foreground = FakeWindows.Game;
        test.Loop.SetArmingInputs(InGame);
        test.Loop.SetBindings([Bind(1, F13)]);
        test.Loop.Start();
        test.Keyboard.Release(F13.Key);
        Assert.True(SpinWait.SpinUntil(() => test.Loop.Status.Registered == 1, Generous));

        var looks = 0;
        test.Windows.OnRead = () => Interlocked.Increment(ref looks);
        Thread.Sleep(500);

        // None at the usual pace, or one that was due anyway. At the faster one, about 16.
        Assert.InRange(Volatile.Read(ref looks), 0, 5);
    }

    [Fact]
    public void Suspending_says_no_when_Windows_wont_let_a_chord_go()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13), Bind(2, F14));
        var keys = new HashSet<ushort> { F13.Key };
        test.Registrar.UnregisterError = 5;
        Assert.False(test.Loop.SuspendColliding(keys, Generous));

        test.Registrar.UnregisterError = 0;
        Assert.True(test.Loop.SuspendColliding(keys, Generous));
    }

    [Fact]
    public async Task A_suspension_that_times_out_is_undone_by_resuming()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13), Bind(2, F14));
        var keys = new HashSet<ushort> { F13.Key };
        using (test.Block(test.Registrar.IdOf(F14)))
        {
            Assert.False(test.Loop.SuspendColliding(keys, TimeSpan.FromMilliseconds(20)));
            keys.Clear();
            test.Loop.ResumeSuspended();
        }

        await test.SettleAsync();

        // The late answer still suspended the key, in its turn, and the resume after it brought the key back.
        Assert.Equal(["+1 F13", "+2 F14", "-1", "+3 F13"], test.Registrar.Log.Take(4));
        Assert.Equal(2, test.Loop.Status.Registered);
        Assert.DoesNotContain(4006, test.Logger.EventIds);
    }

    [Fact]
    public async Task A_handler_may_call_straight_back_in()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Loop.Pressed += (_, _) =>
        {
            test.Loop.SetBindings([Bind(2, F14)]);
            test.Loop.SetGameDetection(GameDetection.Default);
        };

        test.Press(test.Registrar.IdOf(F13));
        await test.SettleAsync();
        await test.SettleAsync();

        Assert.Equal([F14], test.Registrar.Held.Values);
    }

    [Fact]
    public async Task A_handler_that_throws_stops_neither_the_others_nor_the_thread()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        var later = 0;
        test.Loop.Pressed += (_, _) => throw new InvalidOperationException("A handler's bug.");
        test.Loop.Pressed += (_, _) => later++;

        test.Press(test.Registrar.IdOf(F13));
        test.Press(test.Registrar.IdOf(F13));
        await test.SettleAsync();

        Assert.Equal(2, later);
        Assert.Equal(2, test.Logger.EventIds.Count(id => id == 4007));
    }

    [Fact]
    public async Task A_question_that_fails_reaches_the_asker_and_the_thread_goes_on()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Registrar.OnRegister = () => throw new InvalidOperationException("The registrar's bug.");

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => test.Loop.ProbeAsync(F14, Cancellation).WaitAsync(Generous, Cancellation));

        test.Registrar.OnRegister = null;
        Assert.Equal(ProbeResult.Free, await test.Loop.ProbeAsync(F14, Cancellation));
        Assert.Contains(4006, test.Logger.EventIds);
    }

    [Fact]
    public async Task A_press_that_fails_is_logged_and_the_thread_goes_on()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        var id = test.Registrar.IdOf(F13);
        test.Windows.OnRead = () =>
        {
            test.Windows.OnRead = null;
            throw new InvalidOperationException("The reader's bug.");
        };

        test.Press(id);

        // 4006 if the tick happened to look first.
        Assert.True(SpinWait.SpinUntil(() => test.Logger.EventIds.Any(e => e is 4005 or 4006), Generous));
        test.Press(id);
        await test.SettleAsync();

        Assert.NotEmpty(test.Presses);
    }

    // Windows keeps at most 10,000 posted messages for a thread.
    [Fact]
    public async Task Any_number_of_commands_needs_one_wake_message()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        using (test.Block(test.Registrar.IdOf(F13)))
        {
            for (var i = 0; i < 20_000; i++)
            {
                test.Loop.SetArmingInputs(i % 2 == 0 ? InGame with { IsEnabled = false } : InGame);
            }

            test.Loop.SetBindings([Bind(2, F14)]);
        }

        await test.SettleAsync();

        Assert.Equal([F14], test.Registrar.Held.Values);
        Assert.DoesNotContain(4010, test.Logger.EventIds);
    }

    // Windows takes 10,000 posted messages for a thread. These do nothing, so only the tick can have run the command.
    [Fact]
    public void A_wake_message_Windows_refuses_is_made_up_for_by_the_next_tick()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        using (test.Block(test.Registrar.IdOf(F13)))
        {
            while (PInvoke.PostMessage(new HWND(test.Loop.Window), PInvoke.WM_APP, default, default))
            {
            }

            test.Loop.SetBindings([Bind(2, F14)]);
        }

        Assert.Contains(4010, test.Logger.EventIds);
        Assert.True(SpinWait.SpinUntil(() => test.Registrar.Held.Values.SequenceEqual([F14]), Generous));
    }

    // A window event wakes the loop too. A failure while it looks must not use that wake up, with the stop waiting behind it.
    [Fact]
    public void A_failure_after_a_window_event_doesnt_keep_the_loop_from_stopping()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Registrar.OnRegister = () => throw new InvalidOperationException("The registrar's bug.");
        test.Loop.Pressed += (_, _) => test.Loop.NoteWindowEvent(PInvoke.EVENT_SYSTEM_MINIMIZEEND, FakeWindows.Game);
        test.Loop.SetBindings([Bind(1, F13), Bind(2, F14)]);
        test.Press(test.Registrar.IdOf(F13));
        Assert.True(SpinWait.SpinUntil(() => test.Logger.EventIds.Count(id => id == 4006) >= 2, Generous));

        test.Loop.Stop();

        Assert.Empty(test.Registrar.Held);
        Assert.DoesNotContain(4003, test.Logger.EventIds);
    }

    [Fact]
    public async Task A_message_to_close_the_hidden_window_is_ignored()
    {
        const uint close = 0x0010;
        using var test = TestLoop.StartArmed(Bind(1, F13));

        test.Post(close, 0);
        await test.SettleAsync();
        test.Press(test.Registrar.IdOf(F13));
        await test.SettleAsync();

        Assert.Single(test.Presses);
    }

    [Fact]
    public void A_message_queue_that_ends_raises_the_status()
    {
        const uint quit = 0x0012;
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Statuses.Clear();

        test.Post(quit, 0);

        Assert.True(SpinWait.SpinUntil(() => !test.Statuses.IsEmpty, Generous));
        Assert.Same(HotkeyStatus.Initial, Assert.Single(test.Statuses));
        Assert.Same(HotkeyStatus.Initial, test.Loop.Status);
        Assert.Empty(test.Registrar.Held);
        Assert.Contains(4004, test.Logger.EventIds);
    }

    [Fact]
    public async Task Stopping_lets_every_hotkey_go_without_an_event()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13), Bind(2, F14));
        test.Statuses.Clear();
        test.Changes.Clear();

        test.Loop.Stop();
        test.Loop.Stop();

        Assert.Empty(test.Registrar.Held);
        Assert.Same(HotkeyStatus.Initial, test.Loop.Status);
        Assert.Empty(test.Statuses);
        Assert.Empty(test.Changes);
        Assert.Equal(0, test.Loop.Window);

        var calls = test.Registrar.Log.Count;
        test.Loop.SetBindings([Bind(3, CtrlF13)]);
        test.Loop.ResumeSuspended();
        Assert.Equal(ProbeResult.Free, await test.Loop.ProbeAsync(F13, Cancellation).WaitAsync(Generous, Cancellation));
        await test.Loop.SuspendForCaptureAsync(Cancellation).WaitAsync(Generous, Cancellation);
        Assert.True(test.Loop.SuspendColliding(new HashSet<ushort> { F13.Key }, Generous));
        Assert.Equal(calls, test.Registrar.Log.Count);
        Assert.True(test.Loop.IsInFront(test.Loop.Current));
        _ = Assert.Throws<InvalidOperationException>(test.Loop.Start);
    }

    [Fact]
    public async Task Whatever_was_asked_before_the_stop_is_answered()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        Task stop;
        Task<ProbeResult> probe;
        Task capture;
        using (test.Block(test.Registrar.IdOf(F13)))
        {
            stop = Task.Run(test.Loop.Stop, Cancellation);
            probe = test.Loop.ProbeAsync(F14, Cancellation);
            capture = test.Loop.SuspendForCaptureAsync(Cancellation);
        }

        await Task.WhenAll(stop, probe, capture).WaitAsync(Generous, Cancellation);

        Assert.Equal(ProbeResult.Free, await probe);
        Assert.Empty(test.Registrar.Held);
    }

    [Fact]
    public void A_handler_may_stop_the_loop()
    {
        using var test = TestLoop.StartArmed(Bind(1, F13));
        test.Loop.Pressed += (_, _) => test.Loop.Stop();

        test.Press(test.Registrar.IdOf(F13));

        Assert.True(SpinWait.SpinUntil(() => test.Loop.Window == 0, Generous));
        Assert.DoesNotContain(4003, test.Logger.EventIds);
    }

    [Fact]
    public void Stopping_before_starting_does_nothing()
    {
        using var test = new TestLoop();

        test.Loop.Stop();
        test.Loop.Start();

        Assert.NotEqual(0, test.Loop.Window);
    }

    [Fact]
    public async Task A_start_that_fails_is_thrown_and_leaves_nobody_waiting()
    {
        using var test = new TestLoop();
        var failure = new InvalidOperationException("The reader's bug.");
        test.Windows.OnRead = () => throw failure;
        test.Loop.SetArmingInputs(Everywhere);
        test.Loop.SetBindings([Bind(1, F13)]);

        var start = Task.Run(test.Loop.Start, Cancellation);

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => start.WaitAsync(Generous, Cancellation)));
        Assert.Equal(ProbeResult.Free, await test.Loop.ProbeAsync(F14, Cancellation).WaitAsync(Generous, Cancellation));
        Assert.True(test.Loop.SuspendColliding(new HashSet<ushort> { F13.Key }, Generous));
        test.Loop.Stop();
        Assert.Same(HotkeyStatus.Initial, test.Loop.Status);
        Assert.Empty(test.Registrar.Log);
    }

    [Fact]
    public void Two_loops_keep_to_their_own_threads()
    {
        using var first = TestLoop.StartArmed(Bind(1, F13));
        using var second = TestLoop.StartArmed(Bind(1, F13));

        first.Loop.Stop();

        Assert.Equal(1, second.Loop.Status.Registered);
        Assert.False(first.Registrar.Threads.Overlaps(second.Registrar.Threads));
    }

    // The whole thing on the real desktop, with no chord to register, so it takes nothing from anyone.
    [DesktopFact]
    public void The_real_loop_finds_the_window_in_front_and_stops()
    {
        var logger = new ListLogger<InputMessageLoop>();
        using var loop = new InputMessageLoop(TimeProvider.System, logger);

        loop.Start();

        Assert.True(SpinWait.SpinUntil(() => loop.Current.Handle == (nint)PInvoke.GetForegroundWindow(), Generous));
        loop.Stop();

        // Its first verdict, "setup not finished", is news: until then the loop wasn't running.
        Assert.Equal([4012, 4001, 4002], logger.EventIds);
    }
}
