using Microsoft.Extensions.Logging.Abstractions;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// The real injector, which presses a key only while the test window is in front, checked right before every call. However a
/// test ends, disposing it releases every key that is still down and puts Caps Lock back, whatever window is in front then.
/// If Windows refuses to put Caps Lock back, the test fails and says so.
/// </summary>
internal sealed class GuardedInjector(InputTestWindow window) : IKeyInjector, IDisposable
{
    private static readonly PhysicalKey CapsLock = new(VirtualKeys.CapsLock, 0x3A, IsExtended: false);

    private readonly SendInputInjector inner = new(NullLogger<SendInputInjector>.Instance);
    private readonly Win32KeyboardState keyboard = new();
    private readonly HashSet<KeyEvent> pressed = [];
    private int capsLockPresses;

    public int Send(ReadOnlySpan<KeyEvent> events)
    {
        // Key-ups always go: a key left down is worse than a key-up another window ignores.
        var pressesAny = false;
        foreach (var keyEvent in events)
        {
            pressesAny |= !keyEvent.IsKeyUp;
        }

        if (pressesAny && !window.IsInFront)
        {
            throw new InvalidOperationException("The test window isn't in front any more, so no key was pressed.");
        }

        foreach (var keyEvent in events)
        {
            if (!keyEvent.IsKeyUp)
            {
                _ = pressed.Add(keyEvent);
            }
        }

        return inner.Send(events);
    }

    public void WarmUp() => inner.WarmUp();

    /// <summary>One whole press of a key, by virtual-key code.</summary>
    public void Tap(PhysicalKey key) =>
        Assert.Equal(2, Send([KeyEvent.Down(key, KeySendMode.VirtualKey), KeyEvent.Up(key, KeySendMode.VirtualKey)]));

    /// <summary>The player's Caps Lock, changed for a moment: <see cref="Dispose"/> changes it back after an odd number.</summary>
    public void TapCapsLock()
    {
        var sent = Send([KeyEvent.Down(CapsLock, KeySendMode.VirtualKey), KeyEvent.Up(CapsLock, KeySendMode.VirtualKey)]);
        capsLockPresses += sent > 0 ? 1 : 0;
        Assert.Equal(2, sent);
    }

    public void Dispose()
    {
        foreach (var down in pressed)
        {
            // Shift went by scan code, so its identity is the side-specific key, which is what the state is read by.
            if (keyboard.IsDown(down.Key.VirtualKey))
            {
                _ = inner.Send([KeyEvent.Up(down.Key, down.Mode)]);
            }
        }

        if (capsLockPresses % 2 != 0)
        {
            var sent = inner.Send([KeyEvent.Down(CapsLock, KeySendMode.VirtualKey), KeyEvent.Up(CapsLock, KeySendMode.VirtualKey)]);
            Assert.True(sent == 2, "Windows refused the key press that puts Caps Lock back. Check Caps Lock yourself.");
        }
    }
}
