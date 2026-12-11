using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Tests.TestSupport;

/// <summary>
/// The real builder and executor, wired to fakes that share one fake clock and one call log. The game is in front, no key
/// is held, and every Send takes every event unless a test plans otherwise.
/// </summary>
internal sealed class ExecutorHarness : IDisposable
{
    public ExecutorHarness()
    {
        Injector = new FakeKeyInjector(Time, Log);
        Keyboard = new FakeKeyboardState(Time);
        Foreground = new FakeForegroundMonitor(Log) { Current = TestWindows.Game };
        Delay = new FakePreciseDelay(Time, Log);
        Executor = new TypingScriptExecutor(Injector, Keyboard, Foreground, Delay, Time, Logger);
    }

    public FakeTimeProvider Time { get; } = new();

    public CallLog Log { get; } = new();

    public FakeKeyLayout Layout { get; } = new();

    public FakeKeyInjector Injector { get; }

    public FakeKeyboardState Keyboard { get; }

    public FakeForegroundMonitor Foreground { get; }

    public FakePreciseDelay Delay { get; }

    public ListLogger<TypingScriptExecutor> Logger { get; } = new();

    public TypingScriptExecutor Executor { get; }

    public static ForegroundWindow Target => TestWindows.Game;

    /// <summary>Esc as <see cref="FakeKeyLayout"/> maps it.</summary>
    public PhysicalKey Escape => Layout.MapVirtualKey(VirtualKeys.Escape);

    /// <summary>A script built by the real builder, with T as the chat key.</summary>
    public TypingScript Script(string message, bool fast = true, int chatOpenWaitMs = 25, int batchPauseMs = 10, bool capsLockOn = false)
    {
        var settings = TypingSettings.Create(chatOpenWaitMs, batchPauseMs, fast).Value;
        var built = TypingScriptBuilder.Build(message, VirtualKeys.T, Layout, capsLockOn, settings);
        return built.Script ?? throw new InvalidOperationException($"\"{message}\" can't be typed on the fake layout.");
    }

    /// <summary>A press made now, by F13 unless <paramref name="trigger"/> says otherwise.</summary>
    public HotkeyPress Press(KeyChord? trigger = null, bool capsLockOn = false) =>
        new(Guid.NewGuid(), trigger ?? TestChats.F13, capsLockOn, Time.GetTimestamp());

    /// <summary>Types <paramref name="script"/> into the game, uncancelled, for a press made now unless one is given.</summary>
    public TypingResult Execute(TypingScript script, HotkeyPress? press = null) =>
        Executor.Execute(script, Target, press ?? Press(), CancellationToken.None);

    /// <summary>Types <paramref name="script"/> into the game for a press made now, until <paramref name="cancellationToken"/> is cancelled.</summary>
    public TypingResult ExecuteCancellable(TypingScript script, CancellationToken cancellationToken) =>
        Executor.Execute(script, Target, Press(), cancellationToken);

    /// <summary>The time from <paramref name="start"/> to a call's Send, on the fake clock.</summary>
    public TimeSpan Since(long start, FakeKeyInjector.SentCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        return Time.GetElapsedTime(start, call.Timestamp);
    }

    public void Dispose() => Delay.Dispose();
}
