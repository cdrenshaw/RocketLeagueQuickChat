using System.Collections.Immutable;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// Writes the events of one text batch, character by character, refusing a character once the batch, with the releases
/// and Enter that must close it, would pass <see cref="TypingLimits.MaxEventsPerBatch"/>.
/// </summary>
internal sealed class BatchWriter
{
    private readonly bool fastTyping;
    private readonly PhysicalKey shiftKey;
    private readonly List<KeyEvent> events = [];
    private readonly HeldKeys held = new();
    private bool shiftDown;
    private ushort previousKey;

    /// <summary>With <paramref name="end"/>, the batch starts with End down and End up.</summary>
    public BatchWriter(bool fastTyping, PhysicalKey shift, PhysicalKey? end)
    {
        this.fastTyping = fastTyping;
        shiftKey = shift;
        if (end is { } endKey)
        {
            events.Add(KeyEvent.Down(endKey, KeySendMode.VirtualKey));
            events.Add(KeyEvent.Up(endKey, KeySendMode.VirtualKey));
        }
    }

    /// <summary>
    /// Adds one character typed with <paramref name="key"/>, with Shift down when <paramref name="needShift"/>. False,
    /// changing nothing, when it doesn't fit; <paramref name="isLast"/> reserves room for Enter.
    /// </summary>
    public bool TryAdd(PhysicalKey key, bool needShift, bool isLast)
    {
        Span<KeyEvent> buffer = stackalloc KeyEvent[4];
        var count = 0;

        // The previous character used this key, whatever its Shift state ("GG", "aA", "1!", two spaces): release it
        // first, or Windows may merge the repeated key-down into the last one and a character is lost.
        if (fastTyping && previousKey == key.VirtualKey)
        {
            buffer[count++] = KeyEvent.Up(key, KeySendMode.ScanCode);
        }

        if (needShift != shiftDown)
        {
            buffer[count++] = needShift
                ? KeyEvent.Down(shiftKey, KeySendMode.ScanCode)
                : KeyEvent.Up(shiftKey, KeySendMode.ScanCode);
        }

        // With fast typing, a key that's held but wasn't the previous character is pressed again and stays down.
        buffer[count++] = KeyEvent.Down(key, KeySendMode.ScanCode);
        if (!fastTyping)
        {
            buffer[count++] = KeyEvent.Up(key, KeySendMode.ScanCode);
        }

        var pending = buffer[..count];
        var closing = held.CountAfter(pending) + (isLast ? 2 : 0);
        if (events.Count + pending.Length + closing > TypingLimits.MaxEventsPerBatch)
        {
            return false;
        }

        foreach (var keyEvent in pending)
        {
            events.Add(keyEvent);
        }

        held.Apply(pending);
        shiftDown = needShift;
        previousKey = key.VirtualKey;
        return true;
    }

    /// <summary>Releases every held key, latest press first, then presses <paramref name="enter"/> if given.</summary>
    public ImmutableArray<KeyEvent> Close(PhysicalKey? enter)
    {
        events.AddRange(held.ReleaseAll());
        if (enter is { } enterKey)
        {
            events.Add(KeyEvent.Down(enterKey, KeySendMode.VirtualKey));
            events.Add(KeyEvent.Up(enterKey, KeySendMode.VirtualKey));
        }

        return [.. events];
    }
}
