using System.Collections.Concurrent;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using Windows.Win32;
using static RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support.TestBindings;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests;

/// <summary>The engine and the adapter's two threads together, from a press to the keys. Nothing is injected.</summary>
public sealed class EngineOnRealThreadsTests
{
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(5);
    private static readonly KeyChord G = new((ushort)'G');

    [Fact]
    public void A_key_the_message_types_is_no_hotkey_while_it_goes_in_and_one_again_after()
    {
        using var test = new TestEngine(TestEngine.Chat("GG go!", F13, 0), TestEngine.Chat("gag", G, 1));
        var held = new ConcurrentQueue<KeyChord[]>();
        test.Injector.OnSend = _ => held.Enqueue([.. test.Input.Registrar.Held.Values]);

        test.Input.Press(test.Input.Registrar.IdOf(F13));

        Assert.True(SpinWait.SpinUntil(() => test.Activity.Latest is not null, Generous));
        Assert.Equal(ActivityKind.Typed, test.Activity.Latest!.Kind);
        Assert.Equal(2, held.Count);
        Assert.All(held, chords => Assert.Equal([F13], chords));
        Assert.True(SpinWait.SpinUntil(() => test.Input.Loop.Status.Registered == 2, Generous));
    }

    // The press is given up after a second. If the key were a hotkey again while it's still down, Windows would take its next
    // repeat for a new press, and the app would type the message once it's let go.
    [Fact]
    public async Task A_trigger_held_too_long_types_nothing_and_works_again_once_its_let_go()
    {
        using var test = new TestEngine(TestEngine.Chat("gag", G, 0));
        var sends = 0;
        test.Injector.OnSend = _ => Interlocked.Increment(ref sends);
        test.Input.Keyboard.Press(G.Key);

        test.Input.Press(test.Input.Registrar.IdOf(G));
        Assert.True(SpinWait.SpinUntil(() => test.Input.Loop.Status.Registered == 0, Generous));
        var polls = test.Input.Keyboard.Polls;
        Assert.True(SpinWait.SpinUntil(() => test.Input.Keyboard.Polls > polls, Generous));
        test.Input.Time.Advance(TypingLimits.ModifierReleaseTimeout);
        Assert.True(SpinWait.SpinUntil(() => test.Activity.Latest is not null, Generous));
        await test.Input.SettleAsync();
        Assert.Equal(ActivityKind.Skipped, test.Activity.Latest!.Kind);
        Assert.Empty(test.Input.Registrar.Held);

        test.Input.Keyboard.Release(G.Key);
        Assert.True(SpinWait.SpinUntil(() => test.Input.Loop.Status.Registered == 1, Generous));
        Assert.Equal(0, Volatile.Read(ref sends));
        test.Input.Press(test.Input.Registrar.IdOf(G));
        Assert.True(SpinWait.SpinUntil(() => test.Activity.Latest?.Kind == ActivityKind.Typed, Generous));
    }

    // Windows seems to send some repeats of the held trigger as presses of their own once the message is typed (ADR 0005).
    [Fact]
    public async Task A_message_is_typed_once_however_long_its_button_is_held()
    {
        using var test = new TestEngine(TestEngine.Chat("gg", F13, 0));
        var id = test.Input.Registrar.IdOf(F13);
        var sends = 0;
        test.Injector.OnSend = _ => Interlocked.Increment(ref sends);
        test.Input.Keyboard.Press(F13.Key);

        test.Input.Press(id);
        Assert.True(SpinWait.SpinUntil(() => test.Activity.Latest is not null, Generous));
        var once = Volatile.Read(ref sends);
        var typed = test.Activity.Latest;
        Assert.Equal(ActivityKind.Typed, typed!.Kind);
        for (var i = 0; i < 4; i++)
        {
            test.Input.Press(id);
            await test.Input.SettleAsync();
        }

        Assert.Equal(once, Volatile.Read(ref sends));
        Assert.Same(typed, test.Activity.Latest);

        test.Input.Keyboard.Release(F13.Key);
        test.Input.Tick();
        await test.Input.SettleAsync();
        test.Input.Keyboard.Press(F13.Key);
        test.Input.Press(id);
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref sends) == 2 * once, Generous));
    }

    // Some of the batch may have gone to the other window, so nothing more is typed, and Enter least of all.
    [Fact]
    public void Leaving_the_game_and_coming_back_while_a_batch_goes_in_stops_the_message()
    {
        using var test = new TestEngine(
            TestEngine.Chat("The quick brown fox jumps over the lazy dog, then again, and again, and once more!", F13, 0),
            TestEngine.Chat("gg", F14, 1));
        var loop = test.Input.Loop;
        loop.Pressed += (_, press) =>
        {
            if (press.Chord == F14)
            {
                loop.NoteWindowEvent(PInvoke.EVENT_SYSTEM_FOREGROUND, FakeWindows.Browser);
            }
        };
        var sends = 0;
        var enters = 0;
        test.Injector.OnSend = events =>
        {
            enters += events.Count(e => e is { Key.VirtualKey: VirtualKeys.Enter, IsKeyUp: false });
            if (++sends == 2)
            {
                // The second press stands for the moment Windows delivers both window changes.
                test.Input.Changes.Clear();
                test.Input.Press(test.Input.Registrar.IdOf(F14));
                Assert.True(SpinWait.SpinUntil(() => test.Input.Changes.Count == 2, Generous));
            }
        };

        test.Input.Press(test.Input.Registrar.IdOf(F13));

        Assert.True(SpinWait.SpinUntil(() => test.Activity.Entries.Any(e => e.Kind == ActivityKind.Stopped), Generous));
        Assert.DoesNotContain(test.Activity.Entries, e => e.Kind == ActivityKind.Typed);
        Assert.Equal(0, enters);
    }

    [Fact]
    public void Saving_and_switching_windows_while_typing_never_makes_a_typed_key_a_hotkey()
    {
        var greeting = TestEngine.Chat("GG go! great game", F13, 0);
        var onG = TestEngine.Chat("gag", G, 1);
        var onF14 = TestEngine.Chat("gag", F14, 1);
        var test = new TestEngine(greeting, onG);
        var sends = 0;
        var collisions = 0;
        test.Injector.OnSend = events =>
        {
            sends++;
            var keys = events.Select(e => e.Key.VirtualKey).ToHashSet();
            collisions += test.Input.Registrar.Held.Values.Count(chord => keys.Contains(chord.Key));
        };

        // The test presses, another thread saves, and the window in front comes and goes.
        var isOver = false;
        var saving = new Thread(() =>
        {
            for (var i = 0; !Volatile.Read(ref isOver); i++)
            {
                test.Publish(greeting, i % 2 == 0 ? onF14 : onG);
                Thread.Sleep(i % 10 == 0 ? 1 : 0);
            }
        });
        saving.Start();
        var start = Stopwatch.GetTimestamp();
        for (var i = 1; Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(1.5); i++)
        {
            test.Input.Windows.Foreground = i % 100 < 10 ? FakeWindows.Browser : FakeWindows.Game;
            test.Input.Tick();
            foreach (var id in test.Input.Registrar.Held.Where(h => h.Value == F13).Select(h => h.Key))
            {
                test.Input.Press(id);
            }

            Thread.Sleep(2);
        }

        Volatile.Write(ref isOver, true);
        saving.Join();
        test.Dispose();

        Assert.True(sends > 0);
        Assert.Equal(0, collisions);
        Assert.Empty(test.Input.Registrar.Held);
        Assert.DoesNotContain(test.Input.Logger.EventIds, id => id is 4003 or 4005 or 4006 or 4007 or 4010 or 4011);
    }
}
