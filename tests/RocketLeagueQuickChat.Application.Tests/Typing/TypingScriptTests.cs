using System.Collections.Immutable;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Typing;

/// <summary>
/// The script's own check of ADR 0005's rules, through its internal constructor. Each broken script differs from a valid
/// one in a single rule.
/// </summary>
public class TypingScriptTests
{
    private static readonly PhysicalKey T = new(VirtualKeys.T, 0x14, false);
    private static readonly PhysicalKey End = new(0x23, 0x4F, false);
    private static readonly PhysicalKey Enter = new(VirtualKeys.Enter, 0x1C, false);
    private static readonly PhysicalKey EnterByScanCode = new(0, 0x1C, false);
    private static readonly PhysicalKey Escape = new(VirtualKeys.Escape, 0x01, false);
    private static readonly PhysicalKey EscapeByScanCode = new(0, 0x01, false);
    private static readonly PhysicalKey CapsLock = new(VirtualKeys.CapsLock, 0x3A, false);
    private static readonly PhysicalKey CapsLockByScanCode = new(0, 0x3A, false);
    private static readonly PhysicalKey Shift = new(VirtualKeys.LeftShift, 0x2A, false);
    private static readonly PhysicalKey A = new(0x41, 0x1E, false);
    private static readonly PhysicalKey B = new(0x42, 0x30, false);
    private static readonly TimeSpan ChatOpenWait = TimeSpan.FromMilliseconds(25);
    private static readonly TimeSpan BatchPause = TimeSpan.FromMilliseconds(10);

    public static TheoryData<string> BrokenRules =>
    [
        "one batch only",
        "batch 0 is text",
        "batch 0 has a wait",
        "batch 0 holds more than the chat key",
        "batch 0 sends the chat key by scan code",
        "batch 0 is End",
        "a later batch is the chat key",
        "a batch of 0 events",
        "a batch of 57 events",
        "a batch that ends with a key down",
        "a batch that releases a key that isn't down",
        "a later text batch without End",
        "End in the first text batch",
        "End again later in a batch",
        "Enter by virtual key before the end",
        "Enter by scan code before the end",
        "Enter by scan code at the end",
        "EndsWithEnter on another batch",
        "no Enter at the end",
        "the last batch is not flagged EndsWithEnter",
        "Caps Lock by virtual key",
        "Caps Lock by scan code",
        "Esc by virtual key",
        "Esc by scan code",
        "an extended key by scan code",
        "a text batch with no character",
        "a later text batch with only End",
        "a negative wait",
    ];

    [Fact]
    public void A_valid_script_is_accepted()
    {
        var script = new TypingScript(Valid(), Escape, ChatOpenWait);

        Assert.Equal(3, script.Batches.Length);
        Assert.Equal(2, script.TextBatchCount);
        Assert.Equal(10, script.EventCount);
        Assert.Equal(Escape, script.EscapeKey);
        Assert.Equal(ChatOpenWait, script.ChatOpenWait);
        Assert.Equal(
            [Enter.VirtualKey, Escape.VirtualKey, End.VirtualKey, A.VirtualKey, B.VirtualKey, T.VirtualKey],
            script.KeysPressed.Order());

        // A batch of exactly 56 events is allowed.
        KeyEvent[] full = [.. Enumerable.Range(0, 28).SelectMany(_ => PressAndRelease(A))];
        Assert.Equal(56, new TypingScript([ChatBatch(), FirstText(full), ValidLast()], Escape, ChatOpenWait).Batches[1].Events.Length);
    }

    [Theory]
    [MemberData(nameof(BrokenRules))]
    public void A_script_that_breaks_a_rule_is_refused(string rule) =>
        Assert.Throws<InvalidOperationException>(() => new TypingScript(Breaking(rule), Escape, ChatOpenWait));

    private static ImmutableArray<KeyBatch> Breaking(string rule) => rule switch
    {
        // A lone batch that meets every other rule, so only the two-batch minimum refuses it.
        "one batch only" => [new KeyBatch(KeyBatchKind.ChatKey, TimeSpan.Zero, [VkDown(Enter), VkUp(Enter)], true)],
        "batch 0 is text" => [new KeyBatch(KeyBatchKind.Text, TimeSpan.Zero, [VkDown(T), VkUp(T)], false), ValidFirst(), ValidLast()],
        "batch 0 has a wait" =>
            [new KeyBatch(KeyBatchKind.ChatKey, TimeSpan.FromMilliseconds(5), [VkDown(T), VkUp(T)], false), ValidFirst(), ValidLast()],
        "batch 0 holds more than the chat key" =>
            [new KeyBatch(KeyBatchKind.ChatKey, TimeSpan.Zero, [VkDown(T), VkUp(T), ScanDown(A), ScanUp(A)], false), ValidFirst(), ValidLast()],
        "batch 0 sends the chat key by scan code" =>
            [new KeyBatch(KeyBatchKind.ChatKey, TimeSpan.Zero, [ScanDown(T), ScanUp(T)], false), ValidFirst(), ValidLast()],
        "batch 0 is End" => [new KeyBatch(KeyBatchKind.ChatKey, TimeSpan.Zero, [VkDown(End), VkUp(End)], false), ValidFirst(), ValidLast()],
        "a later batch is the chat key" =>
            [ChatBatch(), new KeyBatch(KeyBatchKind.ChatKey, ChatOpenWait, [ScanDown(A), ScanUp(A)], false), ValidLast()],
        "a batch of 0 events" => [ChatBatch(), FirstText(), ValidLast()],
        "a batch of 57 events" => [ChatBatch(), FirstText(FiftySevenEvents()), ValidLast()],
        "a batch that ends with a key down" => [ChatBatch(), FirstText(ScanDown(A), ScanUp(A), ScanDown(B)), ValidLast()],
        "a batch that releases a key that isn't down" => [ChatBatch(), FirstText(ScanDown(A), ScanUp(A), ScanUp(B)), ValidLast()],
        "a later text batch without End" => [ChatBatch(), ValidFirst(), LastText(ScanDown(B), ScanUp(B), VkDown(Enter), VkUp(Enter))],
        "End in the first text batch" => [ChatBatch(), FirstText(VkDown(End), VkUp(End), ScanDown(A), ScanUp(A)), ValidLast()],
        "End again later in a batch" =>
            [ChatBatch(), ValidFirst(), LastText(VkDown(End), VkUp(End), ScanDown(B), ScanUp(B), VkDown(End), VkUp(End), VkDown(Enter), VkUp(Enter))],
        "Enter by virtual key before the end" => [ChatBatch(), FirstText(ScanDown(A), ScanUp(A), VkDown(Enter), VkUp(Enter)), ValidLast()],
        "Enter by scan code before the end" =>
            [ChatBatch(), FirstText(ScanDown(A), ScanUp(A), ScanDown(EnterByScanCode), ScanUp(EnterByScanCode)), ValidLast()],
        "Enter by scan code at the end" =>
            [ChatBatch(), ValidFirst(), LastText(VkDown(End), VkUp(End), ScanDown(B), ScanUp(B), ScanDown(EnterByScanCode), ScanUp(EnterByScanCode))],
        "EndsWithEnter on another batch" => [ChatBatch(), Text(ChatOpenWait, true, ScanDown(A), ScanUp(A)), ValidLast()],
        "no Enter at the end" => [ChatBatch(), ValidFirst(), Text(BatchPause, false, VkDown(End), VkUp(End), ScanDown(B), ScanUp(B))],
        "the last batch is not flagged EndsWithEnter" =>
            [ChatBatch(), ValidFirst(), Text(BatchPause, false, VkDown(End), VkUp(End), ScanDown(B), ScanUp(B), VkDown(Enter), VkUp(Enter))],
        "Caps Lock by virtual key" => [ChatBatch(), FirstText(ScanDown(A), ScanUp(A), VkDown(CapsLock), VkUp(CapsLock)), ValidLast()],
        "Caps Lock by scan code" =>
            [ChatBatch(), FirstText(ScanDown(A), ScanUp(A), ScanDown(CapsLockByScanCode), ScanUp(CapsLockByScanCode)), ValidLast()],
        "Esc by virtual key" => [ChatBatch(), FirstText(ScanDown(A), ScanUp(A), VkDown(Escape), VkUp(Escape)), ValidLast()],
        "Esc by scan code" =>
            [ChatBatch(), FirstText(ScanDown(A), ScanUp(A), ScanDown(EscapeByScanCode), ScanUp(EscapeByScanCode)), ValidLast()],
        "an extended key by scan code" =>
            [ChatBatch(), FirstText(ScanDown(A with { IsExtended = true }), ScanUp(A with { IsExtended = true })), ValidLast()],
        "a text batch with no character" => [ChatBatch(), FirstText(ScanDown(Shift), ScanUp(Shift)), ValidLast()],
        "a later text batch with only End" => [ChatBatch(), ValidFirst(), Text(BatchPause, false, VkDown(End), VkUp(End)), ValidLast()],
        "a negative wait" => [ChatBatch(), Text(TimeSpan.FromMilliseconds(-1), false, ScanDown(A), ScanUp(A)), ValidLast()],
        _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, null),
    };

    private static ImmutableArray<KeyBatch> Valid() => [ChatBatch(), ValidFirst(), ValidLast()];

    private static KeyBatch ChatBatch() => new(KeyBatchKind.ChatKey, TimeSpan.Zero, [VkDown(T), VkUp(T)], false);

    private static KeyBatch ValidFirst() => FirstText(ScanDown(A), ScanUp(A));

    private static KeyBatch ValidLast() => LastText(VkDown(End), VkUp(End), ScanDown(B), ScanUp(B), VkDown(Enter), VkUp(Enter));

    private static KeyBatch FirstText(params KeyEvent[] events) => Text(ChatOpenWait, false, events);

    private static KeyBatch LastText(params KeyEvent[] events) => Text(BatchPause, true, events);

    private static KeyBatch Text(TimeSpan wait, bool endsWithEnter, params KeyEvent[] events) =>
        new(KeyBatchKind.Text, wait, [.. events], endsWithEnter);

    // 27 presses and releases, then a key pressed twice and released once: balanced, but one event too many.
    private static KeyEvent[] FiftySevenEvents() =>
        [.. Enumerable.Range(0, 27).SelectMany(_ => PressAndRelease(A)), ScanDown(B), ScanDown(B), ScanUp(B)];

    private static KeyEvent[] PressAndRelease(PhysicalKey key) => [ScanDown(key), ScanUp(key)];

    private static KeyEvent VkDown(PhysicalKey key) => KeyEvent.Down(key, KeySendMode.VirtualKey);

    private static KeyEvent VkUp(PhysicalKey key) => KeyEvent.Up(key, KeySendMode.VirtualKey);

    private static KeyEvent ScanDown(PhysicalKey key) => KeyEvent.Down(key, KeySendMode.ScanCode);

    private static KeyEvent ScanUp(PhysicalKey key) => KeyEvent.Up(key, KeySendMode.ScanCode);
}
