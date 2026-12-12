using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Typing;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>The only code that injects input: one SendInput call for each <see cref="Send"/> (ADR 0005).</summary>
public sealed class SendInputInjector : IKeyInjector
{
    /// <summary>"RLQC" in dwExtraInfo, so a program that watches input can tell whose keys these are.</summary>
    internal const nuint Marker = 0x524C5143;

    private readonly ILogger<SendInputInjector> logger;
    private readonly InsertInputs insert;

    public SendInputInjector(ILogger<SendInputInjector> logger)
        : this(logger, InsertThroughWindows)
    {
    }

    internal SendInputInjector(ILogger<SendInputInjector> logger, InsertInputs insert)
    {
        this.logger = logger;
        this.insert = insert;
    }

    /// <summary>SendInput, behind a seam so tests never inject anything. Returns how many went in.</summary>
    internal delegate uint InsertInputs(ReadOnlySpan<INPUT> inputs);

    public int Send(ReadOnlySpan<KeyEvent> events)
    {
        if (events.IsEmpty || events.Length > TypingLimits.MaxEventsPerSend)
        {
            throw new ArgumentException($"One call sends 1 to {TypingLimits.MaxEventsPerSend} key events, not {events.Length}.", nameof(events));
        }

        // Every event is mapped, and so checked, before any goes in.
        Span<INPUT> inputs = stackalloc INPUT[TypingLimits.MaxEventsPerSend];
        for (var i = 0; i < events.Length; i++)
        {
            inputs[i] = ToInput(events[i]);
        }

        var inserted = (int)insert(inputs[..events.Length]);
        if (inserted < events.Length)
        {
            var errorCode = Marshal.GetLastPInvokeError();
            var count = events.Length;
            TypingAdapterLog.PartialInsert(logger, inserted, count, errorCode);
        }

        return inserted;
    }

    /// <summary>Maps an event and calls SendInput with none, so both are ready and nothing is injected.</summary>
    public void WarmUp()
    {
        _ = ToInput(KeyEvent.Up(default, KeySendMode.VirtualKey));
        _ = insert([]);
    }

    /// <summary>
    /// The two ways of <see cref="KeySendMode"/>. Text never needs an extended key, and only plain scan codes are proven in
    /// the game, so the contract refuses one.
    /// </summary>
    private static INPUT ToInput(KeyEvent keyEvent)
    {
        var key = keyEvent.Key;
        var isScanCode = keyEvent.Mode == KeySendMode.ScanCode;
        if (isScanCode && key.IsExtended)
        {
            throw new ArgumentException($"An extended key can't be sent by scan code: {keyEvent}.", nameof(keyEvent));
        }

        KEYBD_EVENT_FLAGS flags = 0;
        if (isScanCode)
        {
            flags |= KEYBD_EVENT_FLAGS.KEYEVENTF_SCANCODE;
        }

        if (key.IsExtended)
        {
            flags |= KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY;
        }

        if (keyEvent.IsKeyUp)
        {
            flags |= KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;
        }

        var input = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
        input.Anonymous.ki = new KEYBDINPUT
        {
            wVk = isScanCode ? 0 : (VIRTUAL_KEY)key.VirtualKey,
            wScan = key.ScanCode,
            dwFlags = flags,
            time = 0,
            dwExtraInfo = Marker,
        };
        return input;
    }

    private static unsafe uint InsertThroughWindows(ReadOnlySpan<INPUT> inputs) => PInvoke.SendInput(inputs, sizeof(INPUT));
}
