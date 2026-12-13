using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Typing;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;
using Windows.Win32;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests;

/// <summary>
/// What only real key presses, or real changes of the window in front, can prove. Keys go only into a window of the test's
/// own, after the person running it clicks there. Close the game and every chat app first.
/// </summary>
[Collection(DesktopTests.Collection)]
public sealed class DesktopTypingTests : IDisposable
{
    private const string LongMessage = "THE QUICK BROWN FOX JUMPS OVER THE LAZY DOG, then 0123456789 times again! What a save? Nice one: (good) game.";

    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(5);
    private static readonly KeyChord F24 = new(VirtualKeys.F24);

    private readonly InputTestWindow window;
    private readonly GuardedInjector injector;

    public DesktopTypingTests()
    {
        if (DesktopTests.Mode != DesktopTests.TypingMode)
        {
            throw new InvalidOperationException("Only a TypingFact may be in this class.");
        }

        window = new InputTestWindow("A");
        injector = new GuardedInjector(window);
    }

    public void Dispose()
    {
        try
        {
            injector.Dispose();
        }
        finally
        {
            window.Dispose();
        }
    }

    // Windows documents GetKeyState as following the calling thread's own key messages, and the input thread gets none. One
    // run shows each thread it could be read on beside the window's own thread, which does get them.
    [TypingFact]
    public void A_press_carries_Caps_Lock_as_it_is_when_the_key_goes_down()
    {
        window.WaitForClick();
        using var loop = StartLoop(TestBindings.Bind(1, F24));
        var presses = new BlockingCollection<HotkeyPress>();
        loop.Pressed += (_, press) => presses.Add(press);
        var trigger = KeyOf(F24.Key);

        List<(bool InputThread, bool NewThread, bool Window)> seen = [];
        for (var i = 0; i < 4; i++)
        {
            injector.Tap(trigger);
            Assert.True(presses.TryTake(out var press, Generous));

            // Other tests post WM_HOTKEY themselves. Only a real key shows that Windows' own carries a usable time, and typing
            // refuses a press that's too old.
            Assert.InRange(TimeProvider.System.GetElapsedTime(press.Timestamp), TimeSpan.Zero, TypingLimits.MaxStartDelay);
            var capsLockOn = window.CapsLockOn;
            seen.Add((press.CapsLockOn, CapsLockOnANewThread(), capsLockOn));
            injector.TapCapsLock();
            Assert.True(SpinWait.SpinUntil(() => window.CapsLockOn != capsLockOn, Generous));
        }

        foreach (var (inputThread, newThread, ownThread) in seen)
        {
            TestContext.Current.TestOutputHelper?.WriteLine($"Caps Lock on: input thread {inputThread}, new thread {newThread}, window {ownThread}");
        }

        Assert.All(seen, s => Assert.Equal(s.Window, s.InputThread));
    }

    [TypingFact]
    public void A_held_trigger_fires_once()
    {
        window.WaitForClick();
        using var loop = StartLoop(TestBindings.Bind(1, F24));
        var presses = new BlockingCollection<HotkeyPress>();
        loop.Pressed += (_, press) => presses.Add(press);
        var trigger = KeyOf(F24.Key);

        for (var i = 0; i < 5; i++)
        {
            _ = injector.Send([KeyEvent.Down(trigger, KeySendMode.VirtualKey)]);
        }

        _ = injector.Send([KeyEvent.Up(trigger, KeySendMode.VirtualKey)]);
        Assert.True(presses.TryTake(out _, Generous));
        Assert.False(presses.TryTake(out _, TimeSpan.FromMilliseconds(200)));

        injector.Tap(trigger);
        Assert.True(presses.TryTake(out _, Generous));
    }

    // The output says how many repeats Windows sent as presses, MOD_NOREPEAT or not. It seems to once other keys have gone in.
    [TypingFact]
    public void A_held_trigger_fires_once_though_other_keys_are_typed_meanwhile()
    {
        window.WaitForClick();
        var logger = new ListLogger<InputMessageLoop>();
        using var loop = StartLoop(logger, TestBindings.Bind(1, F24));
        var presses = new BlockingCollection<HotkeyPress>();
        loop.Pressed += (_, press) => presses.Add(press);
        var trigger = KeyOf(F24.Key);
        _ = injector.Send([KeyEvent.Down(trigger, KeySendMode.VirtualKey)]);
        Assert.True(presses.TryTake(out _, Generous));

        for (var i = 0; i < 5; i++)
        {
            injector.Tap(KeyOf(VirtualKeys.T));
            _ = injector.Send([KeyEvent.Down(trigger, KeySendMode.VirtualKey)]);
        }

        Assert.False(presses.TryTake(out _, TimeSpan.FromMilliseconds(200)));
        var ignored = logger.EventIds.Count(id => id == 4016);
        TestContext.Current.TestOutputHelper?.WriteLine($"Repeats that Windows sent as presses: {ignored} of 5");

        _ = injector.Send([KeyEvent.Up(trigger, KeySendMode.VirtualKey)]);
        Thread.Sleep(200);
        injector.Tap(trigger);
        Assert.True(presses.TryTake(out _, Generous));
    }

    [TypingFact]
    public void A_long_message_arrives_letter_for_letter_in_both_modes()
    {
        foreach (var pressesOnly in (bool[])[true, false])
        {
            AssertTypes(LongMessage, TypingSettings.Default.WithPressesOnly(pressesOnly));
        }
    }

    [TypingFact]
    public void A_message_arrives_letter_for_letter_with_Caps_Lock_the_other_way()
    {
        window.WaitForClick();
        var before = window.CapsLockOn;
        injector.TapCapsLock();
        Assert.True(SpinWait.SpinUntil(() => window.CapsLockOn != before, Generous));

        AssertTypes(LongMessage, TypingSettings.Default);
    }

    // GetAsyncKeyState may still show our own Shift just after it was released, and the executor would take it for the player's.
    [TypingFact]
    public void A_shifted_run_across_batches_with_no_pause_isnt_taken_for_a_held_modifier()
    {
        var settings = TypingSettings.Create(chatOpenWaitMs: 0, batchPauseMs: 0, pressesOnly: false).Value;
        window.WaitForClick();

        // Letters that need Shift: with Caps Lock on, those are the small ones.
        var shifted = string.Concat((window.CapsLockOn ? "abcd" : "ABCD").Select(letter => new string(letter, 20)));
        for (var i = 0; i < 25; i++)
        {
            AssertTypes(shifted, settings);
        }
    }

    [TypingFact]
    public void End_by_virtual_key_moves_the_caret_to_the_end()
    {
        var layout = new Win32KeyboardLayoutMapper().LayoutFor(window.ThreadId);
        var a = KeyOf(VirtualKeys.A);
        window.WaitForClick();
        injector.Tap(a);
        injector.Tap(a);
        Assert.Equal(Cased("aa"), window.TextOnceItIs(Cased("aa")));
        window.PutCaretAtStart();

        injector.Tap(layout.MapVirtualKey(VirtualKeys.End));
        injector.Tap(KeyOf(VirtualKeys.T));

        Assert.Equal(Cased("aat"), window.TextOnceItIs(Cased("aat")));
    }

    [TypingFact]
    public void A_suspended_key_types_and_comes_back_as_a_hotkey()
    {
        window.WaitForClick();
        using var loop = StartLoop(TestBindings.Bind(1, new KeyChord(VirtualKeys.A)));
        var presses = new BlockingCollection<HotkeyPress>();
        loop.Pressed += (_, press) => presses.Add(press);
        var a = KeyOf(VirtualKeys.A);

        Assert.True(loop.SuspendColliding(new HashSet<ushort> { VirtualKeys.A }, TypingLimits.SuspendConfirmTimeout));
        injector.Tap(a);
        Assert.Equal(Cased("a"), window.TextOnceItIs(Cased("a")));
        Assert.Empty(presses);

        loop.ResumeSuspended();
        Assert.True(SpinWait.SpinUntil(() => loop.Status.Registered == 1, Generous));
        injector.Tap(a);
        Assert.True(presses.TryTake(out _, Generous));
        Assert.Equal(Cased("a"), window.Text);
    }

    // What happens when the player holds a trigger that the message types: the press fires, the key is suspended, typing gives
    // up waiting for it, and it comes back still held. Windows would take its next repeat for a new press.
    [TypingFact]
    public async Task A_key_held_while_its_hotkey_comes_back_fires_only_when_pressed_again()
    {
        window.WaitForClick();
        using var loop = StartLoop(TestBindings.Bind(1, new KeyChord(VirtualKeys.A)));
        var presses = new BlockingCollection<HotkeyPress>();
        loop.Pressed += (_, press) => presses.Add(press);
        var a = KeyOf(VirtualKeys.A);
        _ = injector.Send([KeyEvent.Down(a, KeySendMode.VirtualKey)]);
        Assert.True(presses.TryTake(out _, Generous));
        Assert.True(loop.SuspendColliding(new HashSet<ushort> { VirtualKeys.A }, TypingLimits.SuspendConfirmTimeout));
        loop.ResumeSuspended();

        // Commands run in order, so once this is answered, the key has been resumed.
        _ = await loop.ProbeAsync(F24, TestContext.Current.CancellationToken);

        // Every repeat is typed, so none of them was the hotkey's.
        for (var i = 1; i <= 5; i++)
        {
            _ = injector.Send([KeyEvent.Down(a, KeySendMode.VirtualKey)]);
            Assert.True(SpinWait.SpinUntil(() => window.Text.Length == i, Generous));
        }

        Assert.Empty(presses);
        _ = injector.Send([KeyEvent.Up(a, KeySendMode.VirtualKey)]);
        Assert.True(SpinWait.SpinUntil(() => loop.Status.Registered == 1, Generous));
        injector.Tap(a);
        Assert.True(presses.TryTake(out _, Generous));
        Assert.Equal(5, window.Text.Length);
    }

    // Presses no key. The loop checks the window in front once a second anyway, so only a fast answer proves the events.
    [TypingFact]
    public void A_window_change_is_seen_long_before_the_next_tick()
    {
        // The second window opens over the first, so it comes after the click.
        window.WaitForClick();
        using var second = new InputTestWindow("B");
        using var loop = StartLoop();
        Assert.True(SpinWait.SpinUntil(() => loop.Current.Handle == window.Handle, Generous));

        for (var i = 0; i < 6; i++)
        {
            var next = i % 2 == 0 ? second : window;
            var start = Stopwatch.GetTimestamp();
            next.Activate();

            Assert.True(SpinWait.SpinUntil(() => loop.Current.Handle == next.Handle, TimeSpan.FromMilliseconds(250)));
            TestContext.Current.TestOutputHelper?.WriteLine($"Seen after {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F1} ms");
        }
    }

    [TypingFact]
    public void Warming_up_types_nothing()
    {
        window.WaitForClick();

        injector.WarmUp();

        Thread.Sleep(100);
        Assert.Equal("", window.Text);
    }

    private static bool CapsLockOnANewThread()
    {
        var isOn = false;
        var thread = new Thread(() => isOn = (PInvoke.GetKeyState(VirtualKeys.CapsLock) & 1) != 0);
        thread.Start();
        thread.Join();
        return isOn;
    }

    private static InputMessageLoop StartLoop(params HotkeyBinding[] bindings) =>
        StartLoop(NullLogger<InputMessageLoop>.Instance, bindings);

    private static InputMessageLoop StartLoop(ILogger<InputMessageLoop> logger, params HotkeyBinding[] bindings)
    {
        var loop = new InputMessageLoop(TimeProvider.System, logger);
        loop.SetArmingInputs(TestBindings.Everywhere);
        loop.SetBindings(bindings);
        loop.Start();
        Assert.Equal(bindings.Length, loop.Status.Registered);
        return loop;
    }

    private PhysicalKey KeyOf(ushort virtualKey) => new Win32KeyboardLayoutMapper().LayoutFor(window.ThreadId).MapVirtualKey(virtualKey);

    /// <summary>What unshifted letter keys type while Caps Lock is as it is.</summary>
    private string Cased(string letters) => window.CapsLockOn ? letters.ToUpperInvariant() : letters;

    /// <summary>Runs the app's own script through the app's own executor into an empty box. The chat key's letter comes first.</summary>
    private void AssertTypes(string message, TypingSettings settings)
    {
        window.WaitForClick();
        var capsLockOn = window.CapsLockOn;
        var built = TypingScriptBuilder.Build(message, VirtualKeys.T, new Win32KeyboardLayoutMapper().LayoutFor(window.ThreadId), capsLockOn, settings);
        Assert.SkipUnless(built.CanType, "This PC's keyboard layout can't type the test message.");
        using var delay = new HighResolutionDelay(NullLogger<HighResolutionDelay>.Instance);
        var monitor = new TestWindowMonitor(window);
        var executor = new TypingScriptExecutor(
            injector, new Win32KeyboardState(), monitor, delay, TimeProvider.System, NullLogger<TypingScriptExecutor>.Instance);
        var press = new HotkeyPress(Guid.NewGuid(), F24, capsLockOn, TimeProvider.System.GetTimestamp());

        var result = executor.Execute(built.Script, monitor.Current, press, TestContext.Current.CancellationToken);

        Assert.Equal(TypingStop.Completed, result.Stop);
        var expected = Cased("t") + message + "\r\n";
        Assert.Equal(expected, window.TextOnceItIs(expected));
    }
}
