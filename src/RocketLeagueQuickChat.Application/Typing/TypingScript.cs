using System.Collections.Frozen;
using System.Collections.Immutable;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// Everything one quick chat sends, in batches: the chat key alone, then the text and Enter. The constructor checks the
/// rules ADR 0005 sets for what the game accepts, before any key is sent.
/// </summary>
public sealed class TypingScript
{
    /// <summary>
    /// Checks every rule below; a broken one throws <see cref="InvalidOperationException"/> (a builder bug, caught by the
    /// engine before any key is sent). The check replays each batch with its own set of held keys, independent of the
    /// builder's.
    /// <list type="number">
    /// <item>At least 2 batches.</item>
    /// <item>Batch 0 is <see cref="KeyBatchKind.ChatKey"/> with no wait, exactly one key down and up by virtual-key code.
    /// Every other batch is <see cref="KeyBatchKind.Text"/>.</item>
    /// <item>Every batch has 1 to <see cref="TypingLimits.MaxEventsPerBatch"/> events.</item>
    /// <item>No batch releases a key that isn't down, and no batch ends with a key down.</item>
    /// <item>Every text batch after the first starts with End down and up by virtual-key code. End appears nowhere else.</item>
    /// <item>Enter (by virtual key, or scan code 0x1C) appears only as the last two events of the last batch, down then up
    /// by virtual-key code. Only the last batch, and always the last, has <see cref="KeyBatch.EndsWithEnter"/>.</item>
    /// <item>No Caps Lock and no Esc event, by virtual key or by scan code.</item>
    /// <item>No scan-code event is extended.</item>
    /// <item>Every text batch presses at least one character: a scan-code key-down that isn't Shift.</item>
    /// <item>No wait is negative.</item>
    /// </list>
    /// </summary>
    internal TypingScript(ImmutableArray<KeyBatch> batches, PhysicalKey escapeKey, TimeSpan chatOpenWait)
    {
        Validate(batches);

        Batches = batches;
        EscapeKey = escapeKey;
        ChatOpenWait = chatOpenWait;
        KeysPressed = batches
            .SelectMany(b => b.Events)
            .Select(e => e.Key.VirtualKey)
            .Append(escapeKey.VirtualKey)
            .ToFrozenSet();
        EventCount = batches.Sum(b => b.Events.Length);
        EstimatedDuration = TypingEstimate.For(this);
    }

    public ImmutableArray<KeyBatch> Batches { get; }

    /// <summary>Esc on the game's layout. Sent only by the executor, to close a chat box an aborted run left open.</summary>
    public PhysicalKey EscapeKey { get; }

    public TimeSpan ChatOpenWait { get; }

    /// <summary>The virtual-key code of every key the script presses, plus Esc: the hotkeys to pause while it runs.</summary>
    public IReadOnlySet<ushort> KeysPressed { get; }

    public int EventCount { get; }

    public int TextBatchCount => Batches.Length - 1;

    /// <summary>How long typing should take, from <see cref="TypingEstimate"/>.</summary>
    public TimeSpan EstimatedDuration { get; }

    private static void Validate(ImmutableArray<KeyBatch> batches)
    {
        if (batches.IsDefault || batches.Length < 2)
        {
            throw Broken("it needs the chat key batch and at least one text batch");
        }

        for (var i = 0; i < batches.Length; i++)
        {
            var batch = batches[i] ?? throw Broken($"batch {i} is missing");
            var isLast = i == batches.Length - 1;
            ValidateShape(batch, i, isLast);
            ValidateEvents(batch, i, isLast);
        }
    }

    private static void ValidateShape(KeyBatch batch, int index, bool isLast)
    {
        var events = batch.Events;
        if (events.IsDefault || events.Length is < 1 or > TypingLimits.MaxEventsPerBatch)
        {
            throw Broken($"batch {index} has {(events.IsDefault ? 0 : events.Length)} events, not 1 to {TypingLimits.MaxEventsPerBatch}");
        }

        if (batch.WaitBefore < TimeSpan.Zero)
        {
            throw Broken($"batch {index} has a negative wait");
        }

        if (batch.EndsWithEnter != isLast)
        {
            throw Broken(isLast ? "the last batch doesn't end with Enter" : $"batch {index} ends with Enter but isn't the last");
        }

        if (index == 0)
        {
            var key = events[0].Key;
            if (batch.Kind != KeyBatchKind.ChatKey
                || batch.WaitBefore != TimeSpan.Zero
                || events.Length != 2
                || events[0] != KeyEvent.Down(key, KeySendMode.VirtualKey)
                || events[1] != KeyEvent.Up(key, KeySendMode.VirtualKey))
            {
                throw Broken("batch 0 isn't the chat key alone, down and up by virtual-key code, with no wait");
            }
        }
        else if (batch.Kind != KeyBatchKind.Text)
        {
            throw Broken($"batch {index} isn't text");
        }

        if (index >= 2
            && (events.Length < 2 || !IsEnd(events[0]) || events[0].IsKeyUp || !IsEnd(events[1]) || !events[1].IsKeyUp))
        {
            throw Broken($"text batch {index} doesn't start with End down and up");
        }

        if (isLast && !EndsWithEnterByVirtualKey(events))
        {
            throw Broken("the last batch doesn't end with Enter down and up by virtual-key code");
        }
    }

    private static bool EndsWithEnterByVirtualKey(ImmutableArray<KeyEvent> events) =>
        events.Length >= 2
        && events[^2].Key.VirtualKey == VirtualKeys.Enter
        && events[^2] == KeyEvent.Down(events[^2].Key, KeySendMode.VirtualKey)
        && events[^1] == KeyEvent.Up(events[^2].Key, KeySendMode.VirtualKey);

    private static void ValidateEvents(KeyBatch batch, int index, bool isLast)
    {
        var events = batch.Events;
        var held = new HashSet<(KeySendMode Mode, ushort Code)>();
        var pressesCharacter = false;
        for (var j = 0; j < events.Length; j++)
        {
            var keyEvent = events[j];
            if (IsCapsLock(keyEvent) || IsEscape(keyEvent))
            {
                throw Broken($"batch {index} presses Caps Lock or Esc");
            }

            if (keyEvent.Mode == KeySendMode.ScanCode && keyEvent.Key.IsExtended)
            {
                throw Broken($"batch {index} sends an extended key by scan code");
            }

            if (IsEnd(keyEvent) && (index < 2 || j >= 2))
            {
                throw Broken($"batch {index} presses End somewhere other than its start");
            }

            if (IsEnter(keyEvent) && (!isLast || j < events.Length - 2))
            {
                throw Broken($"batch {index} presses Enter before the end of the script");
            }

            var id = (keyEvent.Mode, keyEvent.Mode == KeySendMode.ScanCode ? keyEvent.Key.ScanCode : keyEvent.Key.VirtualKey);
            if (keyEvent.IsKeyUp)
            {
                if (!held.Remove(id))
                {
                    throw Broken($"batch {index} releases a key that isn't down");
                }
            }
            else
            {
                held.Add(id);
                pressesCharacter |= keyEvent.Mode == KeySendMode.ScanCode && keyEvent.Key.VirtualKey != VirtualKeys.LeftShift;
            }
        }

        if (held.Count > 0)
        {
            throw Broken($"batch {index} ends with a key down");
        }

        if (index > 0 && !pressesCharacter)
        {
            throw Broken($"text batch {index} presses no character");
        }
    }

    private static bool IsEnd(KeyEvent e) => e.Mode == KeySendMode.VirtualKey && e.Key.VirtualKey == VirtualKeys.End;

    private static bool IsEnter(KeyEvent e) => e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey == VirtualKeys.Enter
        : e.Key.ScanCode == TypingKeys.EnterScanCode;

    private static bool IsCapsLock(KeyEvent e) => e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey == VirtualKeys.CapsLock
        : e.Key.ScanCode == TypingKeys.CapsLockScanCode;

    private static bool IsEscape(KeyEvent e) => e.Mode == KeySendMode.VirtualKey
        ? e.Key.VirtualKey == VirtualKeys.Escape
        : e.Key.ScanCode == TypingKeys.EscapeScanCode;

    private static InvalidOperationException Broken(string reason) => new($"The typing script breaks a rule: {reason}.");
}
