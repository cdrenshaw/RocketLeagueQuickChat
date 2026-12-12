using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Typing;

/// <summary>What would go to SendInput, checked without calling it.</summary>
public sealed class SendInputInjectorTests
{
    private static readonly PhysicalKey A = new(0x41, 0x1E, IsExtended: false);
    private static readonly PhysicalKey RightControl = new(VirtualKeys.RightControl, 0x1D, IsExtended: true);

    private readonly List<INPUT[]> calls = [];
    private readonly ListLogger<SendInputInjector> logger = new();
    private readonly SendInputInjector injector;
    private uint? inserted;

    public SendInputInjectorTests() =>
        injector = new SendInputInjector(logger, inputs =>
        {
            calls.Add(inputs.ToArray());
            Marshal.SetLastPInvokeError(5);
            return inserted ?? (uint)inputs.Length;
        });

    [Fact]
    public void The_structure_has_the_size_Windows_expects() =>
        Assert.Equal(Environment.Is64BitProcess ? 40 : 28, Unsafe.SizeOf<INPUT>());

    [Fact]
    public void A_character_goes_by_scan_code_alone()
    {
        Assert.Equal(2, injector.Send([KeyEvent.Down(A, KeySendMode.ScanCode), KeyEvent.Up(A, KeySendMode.ScanCode)]));

        Assert.Equal(
            [(0, 0x1E, KEYBD_EVENT_FLAGS.KEYEVENTF_SCANCODE), (0, 0x1E, KEYBD_EVENT_FLAGS.KEYEVENTF_SCANCODE | KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP)],
            Assert.Single(calls).Select(Fields));
    }

    [Fact]
    public void A_key_sent_by_virtual_key_keeps_its_scan_code_and_extended_marker()
    {
        _ = injector.Send([KeyEvent.Down(RightControl, KeySendMode.VirtualKey), KeyEvent.Up(RightControl, KeySendMode.VirtualKey), KeyEvent.Down(A, KeySendMode.VirtualKey)]);

        Assert.Equal(
            [
                (VirtualKeys.RightControl, 0x1D, KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY),
                (VirtualKeys.RightControl, 0x1D, KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY | KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP),
                (0x41, 0x1E, (KEYBD_EVENT_FLAGS)0),
            ],
            Assert.Single(calls).Select(Fields));
    }

    [Fact]
    public void Every_event_is_a_keyboard_event_marked_as_ours_with_no_time_of_its_own()
    {
        _ = injector.Send([KeyEvent.Down(A, KeySendMode.ScanCode)]);

        var input = Assert.Single(Assert.Single(calls));
        Assert.Equal(INPUT_TYPE.INPUT_KEYBOARD, input.type);
        Assert.Equal((nuint)0x524C5143, input.Anonymous.ki.dwExtraInfo);
        Assert.Equal(0u, input.Anonymous.ki.time);
    }

    [Fact]
    public void The_largest_batch_is_one_call()
    {
        var events = Enumerable.Repeat(KeyEvent.Down(A, KeySendMode.ScanCode), TypingLimits.MaxEventsPerSend).ToArray();

        Assert.Equal(TypingLimits.MaxEventsPerSend, injector.Send(events));

        Assert.Equal(TypingLimits.MaxEventsPerSend, Assert.Single(calls).Length);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void Nothing_too_much_and_extended_scan_codes_are_refused_before_anything_is_sent()
    {
        _ = Assert.Throws<ArgumentException>(() => injector.Send([]));
        _ = Assert.Throws<ArgumentException>(() => injector.Send(new KeyEvent[TypingLimits.MaxEventsPerSend + 1]));
        _ = Assert.Throws<ArgumentException>(() => injector.Send([KeyEvent.Down(A, KeySendMode.ScanCode), KeyEvent.Down(RightControl, KeySendMode.ScanCode)]));

        Assert.Empty(calls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_partial_insert_is_returned_and_logged(int count)
    {
        inserted = (uint)count;

        Assert.Equal(count, injector.Send([KeyEvent.Down(A, KeySendMode.ScanCode), KeyEvent.Up(A, KeySendMode.ScanCode)]));

        var entry = Assert.Single(logger.Entries);
        Assert.Equal((4101, LogLevel.Warning), (entry.EventId.Id, entry.Level));
        Assert.Equal($"Windows took {count} of 2 key events (error 5)", entry.Message);
    }

    [Fact]
    public void Warming_up_sends_no_events()
    {
        injector.WarmUp();

        Assert.Empty(Assert.Single(calls));
        Assert.Empty(logger.Entries);
    }

    private static (int VirtualKey, int ScanCode, KEYBD_EVENT_FLAGS Flags) Fields(INPUT input) =>
        ((int)input.Anonymous.ki.wVk, input.Anonymous.ki.wScan, input.Anonymous.ki.dwFlags);
}
