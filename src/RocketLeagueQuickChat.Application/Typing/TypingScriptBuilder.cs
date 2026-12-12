using System.Collections.Immutable;
using System.Globalization;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// Turns a message into the batches ADR 0005 describes: the chat key alone, then the text in batches of at most
/// <see cref="TypingLimits.MaxEventsPerBatch"/> events, each after the first starting with End, and Enter once at the end.
/// </summary>
public static class TypingScriptBuilder
{
    /// <summary>
    /// The script that types <paramref name="message"/> into the chat <paramref name="chatKey"/> opens, on
    /// <paramref name="layout"/>, with Caps Lock as <paramref name="capsLockOn"/> says. When any character can't be typed,
    /// the result names them and has no script.
    /// </summary>
    public static TypingScriptResult Build(string message, ushort chatKey, IKeyLayout layout, bool capsLockOn, TypingSettings settings)
    {
        ArgumentException.ThrowIfNullOrEmpty(message);
        ArgumentOutOfRangeException.ThrowIfZero(chatKey);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(settings);

        var characters = new (PhysicalKey Key, bool Shift)[message.Length];
        List<char> untypeable = [];
        for (var i = 0; i < message.Length; i++)
        {
            var c = message[i];

            // Never asked of the layout: a layout maps '\r' to Enter and '\x1b' to Esc, and exactly one Enter must not
            // rest on another layer's rule.
            if (IsNeverTypeable(c)
                || layout.MapCharacter(c) is not { } mapping
                || mapping.Key.IsExtended
                || mapping.Key.ScanCode == 0)
            {
                if (!untypeable.Contains(c))
                {
                    untypeable.Add(c);
                }

                continue;
            }

            characters[i] = (mapping.Key, mapping.Shift ^ (capsLockOn && mapping.CapsLockFlipsShift));
        }

        if (untypeable.Count > 0)
        {
            return TypingScriptResult.Untypeable(untypeable);
        }

        var chat = layout.MapVirtualKey(chatKey);
        var end = layout.MapVirtualKey(VirtualKeys.End);
        var enter = layout.MapVirtualKey(VirtualKeys.Enter);
        var escape = layout.MapVirtualKey(VirtualKeys.Escape);
        var shift = layout.MapVirtualKey(VirtualKeys.LeftShift);
        var chatOpenWait = TimeSpan.FromMilliseconds(settings.ChatOpenWaitMs);
        var batchPause = TimeSpan.FromMilliseconds(settings.BatchPauseMs);

        var batches = ImmutableArray.CreateBuilder<KeyBatch>();
        batches.Add(new KeyBatch(
            KeyBatchKind.ChatKey,
            TimeSpan.Zero,
            [KeyEvent.Down(chat, KeySendMode.VirtualKey), KeyEvent.Up(chat, KeySendMode.VirtualKey)],
            endsWithEnter: false));

        // The first text batch has no End: the caret is already at the end of the empty chat box.
        var writer = new BatchWriter(settings.PressesOnly, shift, end: null);
        var wait = chatOpenWait;
        for (var i = 0; i < characters.Length; i++)
        {
            var (key, needShift) = characters[i];
            var isLast = i == characters.Length - 1;
            if (writer.TryAdd(key, needShift, isLast))
            {
                continue;
            }

            batches.Add(new KeyBatch(KeyBatchKind.Text, wait, writer.Close(enter: null), endsWithEnter: false));
            wait = batchPause;
            writer = new BatchWriter(settings.PressesOnly, shift, end);
            if (!writer.TryAdd(key, needShift, isLast))
            {
                throw new InvalidOperationException("A character didn't fit in an empty batch.");
            }
        }

        // Enter appears only here, once, after every key is released.
        batches.Add(new KeyBatch(KeyBatchKind.Text, wait, writer.Close(enter), endsWithEnter: true));
        return TypingScriptResult.Typeable(new TypingScript(batches.ToImmutable(), escape, chatOpenWait));
    }

    /// <summary>
    /// What the editor shows while the player types: the characters this layout can't type, or how long typing takes.
    /// The text is tidied exactly as a saved quick chat is. Surrogates and invisible characters are left out: the message
    /// rules report those beside the box.
    /// </summary>
    public static TypingPreview Preview(string message, IKeyLayout layout, TypingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(settings);

        var text = string.Concat(QuickChat.TidyMessage(message).Where(c => !IsNeverTypeable(c)));
        if (text.Length == 0)
        {
            return TypingPreview.None;
        }

        // The chat key doesn't change the estimate: it is always one key down and up on its own.
        var built = Build(text, VirtualKeys.T, layout, capsLockOn: false, settings);
        return built.CanType
            ? new TypingPreview([], layout.DisplayName, built.Script.EstimatedDuration)
            : new TypingPreview(built.UntypeableCharacters, layout.DisplayName, Estimate: null);
    }

    /// <summary>The Domain's invisible characters, plus surrogates: untypeable whatever the layout says.</summary>
    private static bool IsNeverTypeable(char c) => char.IsSurrogate(c) || c == '\uFFFE' || CharUnicodeInfo.GetUnicodeCategory(c)
        is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
