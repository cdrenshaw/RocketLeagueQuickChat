using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// The real input thread, window and message queue, over a fake desktop and fake hotkeys. Windows' own messages (a press,
/// a tick) are posted by the test. Everything the loop raises is recorded as it happens.
/// </summary>
internal sealed class TestLoop : IDisposable
{
    private readonly ManualResetEventSlim released = new(initialState: true);

    public TestLoop()
    {
        Loop = new InputMessageLoop(Time, Logger, Registrar, Windows, Windows, Keyboard, () => CapsLockOn, followWindowEvents: false);
        Loop.Pressed += (_, press) =>
        {
            Presses.Enqueue(press);
            released.Wait(TestContext.Current.CancellationToken);
        };
        Loop.RegistrationFailed += (_, failure) => Failures.Enqueue(failure);
        Loop.StatusChanged += (_, status) => Statuses.Enqueue(status);
        Loop.Changed += (_, window) => Changes.Enqueue(window);
    }

    public FakeTimeProvider Time { get; } = new();

    public FakeWindows Windows { get; } = new();

    public FakeHotkeyRegistrar Registrar { get; } = new();

    public FakeKeyboard Keyboard { get; } = new();

    public ListLogger<InputMessageLoop> Logger { get; } = new();

    public InputMessageLoop Loop { get; }

    /// <summary>What the next press finds.</summary>
    public volatile bool CapsLockOn;

    /// <summary>How many presses were dropped because their chord was no longer registered.</summary>
    public int DroppedPresses => Logger.EventIds.Count(id => id == 4013);

    public ConcurrentQueue<HotkeyPress> Presses { get; } = new();

    public ConcurrentQueue<RegistrationFailure> Failures { get; } = new();

    public ConcurrentQueue<HotkeyStatus> Statuses { get; } = new();

    public ConcurrentQueue<ForegroundWindow> Changes { get; } = new();

    /// <summary>A loop that's started, with the game in front and these bindings registered.</summary>
    public static TestLoop StartArmed(params HotkeyBinding[] bindings)
    {
        var test = new TestLoop();
        test.Windows.Foreground = FakeWindows.Game;
        test.Loop.SetArmingInputs(TestBindings.InGame);
        test.Loop.SetBindings(bindings);
        test.Loop.Start();
        Assert.Equal(bindings.Length, test.Loop.Status.Registered);
        return test;
    }

    /// <summary>
    /// What Windows posts when a registered chord is pressed, except that this goes to the end of the queue. Windows puts a
    /// real press at the front.
    /// </summary>
    public void Press(int id) => Post(PInvoke.WM_HOTKEY, (nuint)id);

    /// <summary>What the once-a-second timer posts.</summary>
    public void Tick() => Post(PInvoke.WM_TIMER, 1);

    public void Post(uint message, nuint value) =>
        Assert.True(PInvoke.PostMessage(new HWND(Loop.Window), message, value, default));

    /// <summary>
    /// Waits until everything posted and queued so far has been handled. The loop may run a command before a message that was
    /// posted earlier, so a probe alone isn't enough: a press of an id nobody has goes to the end of the posted messages
    /// first, and the log shows when it was dropped.
    /// </summary>
    public async Task SettleAsync()
    {
        var dropped = DroppedPresses;
        Press(0);
        Assert.True(SpinWait.SpinUntil(() => DroppedPresses > dropped, TimeSpan.FromSeconds(5)));
        var cancellation = TestContext.Current.CancellationToken;
        _ = await Loop.ProbeAsync(new(0xFF), cancellation).WaitAsync(TimeSpan.FromSeconds(5), cancellation);
    }

    /// <summary>Holds the input thread inside a press's handler until the result is disposed.</summary>
    public IDisposable Block(int id)
    {
        released.Reset();
        var count = Presses.Count;
        Press(id);
        Assert.True(SpinWait.SpinUntil(() => Presses.Count > count, TimeSpan.FromSeconds(5)));
        return new Release(released);
    }

    public void Dispose()
    {
        released.Set();
        Loop.Dispose();
        released.Dispose();
    }

    private sealed class Release(ManualResetEventSlim released) : IDisposable
    {
        public void Dispose() => released.Set();
    }
}
