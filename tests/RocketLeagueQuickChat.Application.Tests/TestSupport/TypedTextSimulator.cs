using System.Collections.Immutable;
using System.Text;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.TestSupport;

/// <summary>
/// Replays a script the way the game's chat box would read it on <see cref="FakeKeyLayout"/>, and returns the text typed.
/// It keeps its own set of down keys, by mode and code, independent of the builder's. It fails the test on anything the
/// game or Windows would get wrong: a key-down straight after a key-down of the same key (Windows merges the two), a
/// release of a key that isn't down, a key down at the end of a batch, End anywhere but the start of a later text batch,
/// End or Enter while Shift is down, any Caps Lock or Esc event, and Enter anywhere but the end of the script.
/// </summary>
internal static class TypedTextSimulator
{
    private const ushort EndVirtualKey = 0x23;

    public static string Type(TypingScript script, bool capsLockOn)
    {
        ArgumentNullException.ThrowIfNull(script);

        var text = new StringBuilder();
        var down = new HashSet<(KeySendMode Mode, ushort Code)>();
        var batches = script.Batches;
        for (var b = 0; b < batches.Length; b++)
        {
            var events = batches[b].Events;
            var isLaterText = batches[b].Kind == KeyBatchKind.Text && b >= 2;
            var isLastBatch = b == batches.Length - 1;
            if (isLaterText && !StartsWithEnd(events))
            {
                Assert.Fail($"Text batch {b} doesn't start with End down and up.");
            }

            for (var i = 0; i < events.Length; i++)
            {
                var keyEvent = events[i];
                var where = $"batch {b}, event {i} ({keyEvent})";
                if (IsCapsLock(keyEvent) || IsEscape(keyEvent))
                {
                    Assert.Fail($"Caps Lock or Esc at {where}.");
                }

                if (IsEnd(keyEvent) && (!isLaterText || i >= 2))
                {
                    Assert.Fail($"End at {where}.");
                }

                if (IsEnter(keyEvent) && (!isLastBatch || i < events.Length - 2))
                {
                    Assert.Fail($"Enter before the end of the script at {where}.");
                }

                if ((IsEnd(keyEvent) || IsEnter(keyEvent)) && IsShiftDown(down))
                {
                    Assert.Fail($"End or Enter while Shift is down at {where}.");
                }

                var id = Id(keyEvent);
                if (keyEvent.IsKeyUp)
                {
                    if (!down.Remove(id))
                    {
                        Assert.Fail($"Release of a key that isn't down at {where}.");
                    }

                    continue;
                }

                if (i > 0 && !events[i - 1].IsKeyUp && Id(events[i - 1]) == id)
                {
                    Assert.Fail($"Two key-downs of one key in a row, which Windows merges, at {where}.");
                }

                down.Add(id);
                if (keyEvent.Mode == KeySendMode.ScanCode && !IsShift(keyEvent) && !IsEnter(keyEvent))
                {
                    var typed = FakeKeyLayout.CharFor(keyEvent.Key.ScanCode, IsShiftDown(down), capsLockOn);
                    if (typed is null)
                    {
                        Assert.Fail($"No character on the key at {where}.");
                    }

                    text.Append(typed.Value);
                }
            }

            if (down.Count > 0)
            {
                Assert.Fail($"Batch {b} ends with {down.Count} key(s) down.");
            }
        }

        var last = batches[^1].Events;
        if (last.Length < 2 || !IsEnter(last[^2]) || last[^2].IsKeyUp || !IsEnter(last[^1]) || !last[^1].IsKeyUp)
        {
            Assert.Fail("The script doesn't end with Enter down and up.");
        }

        return text.ToString();
    }

    private static (KeySendMode Mode, ushort Code) Id(KeyEvent e) =>
        (e.Mode, e.Mode == KeySendMode.ScanCode ? e.Key.ScanCode : e.Key.VirtualKey);

    private static bool StartsWithEnd(ImmutableArray<KeyEvent> events) =>
        events.Length >= 2 && IsEnd(events[0]) && !events[0].IsKeyUp && IsEnd(events[1]) && events[1].IsKeyUp;

    private static bool IsEnd(KeyEvent e) => e.Mode == KeySendMode.VirtualKey && e.Key.VirtualKey == EndVirtualKey;

    private static bool IsEnter(KeyEvent e) => e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey == VirtualKeys.Enter
        : e.Key.ScanCode == 0x1C;

    private static bool IsCapsLock(KeyEvent e) => e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey == VirtualKeys.CapsLock
        : e.Key.ScanCode == 0x3A;

    private static bool IsEscape(KeyEvent e) => e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey == VirtualKeys.Escape
        : e.Key.ScanCode == 0x01;

    private static bool IsShift(KeyEvent e) => e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey is VirtualKeys.Shift or VirtualKeys.LeftShift or VirtualKeys.RightShift
        : e.Key.ScanCode is FakeKeyLayout.LeftShiftScanCode or 0x36;

    private static bool IsShiftDown(HashSet<(KeySendMode Mode, ushort Code)> down) =>
        down.Contains((KeySendMode.ScanCode, FakeKeyLayout.LeftShiftScanCode))
        || down.Contains((KeySendMode.ScanCode, 0x36))
        || down.Contains((KeySendMode.VirtualKey, VirtualKeys.Shift))
        || down.Contains((KeySendMode.VirtualKey, VirtualKeys.LeftShift))
        || down.Contains((KeySendMode.VirtualKey, VirtualKeys.RightShift));
}
