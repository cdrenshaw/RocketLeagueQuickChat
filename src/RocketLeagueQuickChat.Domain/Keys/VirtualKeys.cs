using System.Collections.Frozen;
using System.Globalization;

namespace RocketLeagueQuickChat.Domain.Keys;

/// <summary>
/// Windows virtual-key codes the domain reasons about, and a stable name for every key. Names are identifiers, not
/// display text: they appear in exported files, so they never change. A key without a name round-trips as VK_XX.
/// <see cref="DisplayName"/> is what the player reads.
/// </summary>
public static class VirtualKeys
{
    public const ushort Backspace = 0x08;
    public const ushort Tab = 0x09;
    public const ushort Enter = 0x0D;
    public const ushort Shift = 0x10;
    public const ushort Control = 0x11;
    public const ushort Alt = 0x12;
    public const ushort Pause = 0x13;
    public const ushort CapsLock = 0x14;
    public const ushort Escape = 0x1B;
    public const ushort Space = 0x20;
    public const ushort End = 0x23;
    public const ushort PrintScreen = 0x2C;
    public const ushort Delete = 0x2E;
    public const ushort LeftWindows = 0x5B;
    public const ushort RightWindows = 0x5C;
    public const ushort F1 = 0x70;
    public const ushort F4 = 0x73;
    public const ushort F12 = 0x7B;
    public const ushort F13 = 0x7C;
    public const ushort F24 = 0x87;
    public const ushort NumLock = 0x90;
    public const ushort ScrollLock = 0x91;
    public const ushort LeftShift = 0xA0;
    public const ushort RightShift = 0xA1;
    public const ushort LeftControl = 0xA2;
    public const ushort RightControl = 0xA3;
    public const ushort LeftAlt = 0xA4;
    public const ushort RightAlt = 0xA5;
    public const ushort ProcessKey = 0xE5;
    public const ushort Packet = 0xE7;

    public const ushort A = 0x41;
    public const ushort T = 0x54;
    public const ushort U = 0x55;
    public const ushort Y = 0x59;

    private const string UnnamedPrefix = "VK_";

    /// <summary>Only the keys whose <see cref="Name"/> a player wouldn't read at once, or that have none.</summary>
    private static readonly FrozenDictionary<ushort, string> DisplayNames = new Dictionary<ushort, string>
    {
        [0x0C] = "Clear",
        [0x21] = "Page Up",
        [0x22] = "Page Down",
        [0x25] = "Left arrow",
        [0x26] = "Up arrow",
        [0x27] = "Right arrow",
        [0x28] = "Down arrow",
        [PrintScreen] = "Print Screen",
        [0x5F] = "Sleep",
        [0x60] = "Num 0",
        [0x61] = "Num 1",
        [0x62] = "Num 2",
        [0x63] = "Num 3",
        [0x64] = "Num 4",
        [0x65] = "Num 5",
        [0x66] = "Num 6",
        [0x67] = "Num 7",
        [0x68] = "Num 8",
        [0x69] = "Num 9",
        [0x6A] = "Num *",
        [0x6B] = "Num +",
        [0x6D] = "Num -",
        [0x6E] = "Num .",
        [0x6F] = "Num /",
        [CapsLock] = "Caps Lock",
        [NumLock] = "Num Lock",
        [ScrollLock] = "Scroll Lock",
        [0xA6] = "Browser Back",
        [0xA7] = "Browser Forward",
        [0xA8] = "Browser Refresh",
        [0xA9] = "Browser Stop",
        [0xAA] = "Browser Search",
        [0xAB] = "Browser Favorites",
        [0xAC] = "Browser Home",
        [0xAD] = "Mute",
        [0xAE] = "Volume Down",
        [0xAF] = "Volume Up",
        [0xB0] = "Next Track",
        [0xB1] = "Previous Track",
        [0xB2] = "Stop Media",
        [0xB3] = "Play/Pause",
        [0xB4] = "Mail",
        [0xB5] = "Media Player",
        [0xB6] = "App 1",
        [0xB7] = "App 2",
        [0xDB] = "Left bracket",
        [0xDD] = "Right bracket",
        [0xE2] = "Key beside left Shift",
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<ushort, string> NamesByKey = BuildNames().ToFrozenDictionary();

    private static readonly FrozenDictionary<string, ushort> KeysByName =
        NamesByKey.ToFrozenDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Every key that has a name, for tests and pickers.</summary>
    public static IEnumerable<ushort> Named => NamesByKey.Keys;

    public static string Name(ushort key) =>
        NamesByKey.TryGetValue(key, out var name) ? name : $"{UnnamedPrefix}{key:X2}";

    /// <summary>What the player reads, such as "Page Up" or "Volume Down". Never stored, so it may change.</summary>
    public static string DisplayName(ushort key) => DisplayNames.TryGetValue(key, out var name) ? name : Name(key);

    public static bool TryParse(string text, out ushort key)
    {
        if (KeysByName.TryGetValue(text, out key))
        {
            return true;
        }

        if (text.StartsWith(UnnamedPrefix, StringComparison.OrdinalIgnoreCase)
            && ushort.TryParse(text.AsSpan(UnnamedPrefix.Length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code)
            && code is > 0x00 and < 0xFF)
        {
            key = code;
            return true;
        }

        key = 0;
        return false;
    }

    /// <summary>
    /// A key a keyboard can send: not a mouse button (below Backspace), not 0xFF, and not the pseudo-keys Windows uses
    /// for input methods and Unicode text.
    /// </summary>
    public static bool IsUsableKey(ushort key) => key is >= Backspace and < 0xFF and not ProcessKey and not Packet;

    /// <summary>Shift, Ctrl, Alt or Windows, generic or left/right.</summary>
    public static bool IsModifier(ushort key) => key is Shift or Control or Alt or LeftWindows or RightWindows
        or (>= LeftShift and <= RightAlt);

    /// <summary>
    /// Keys that type a character or move the caret: letters, digits, punctuation, Space, Tab, Backspace, arrows, the
    /// number pad. Bound without Ctrl or Alt, they would stop working in the game while it's in front.
    /// </summary>
    public static bool IsTypingKey(ushort key) => key is Space or Tab or Backspace
        or (>= 0x25 and <= 0x28)
        or (>= 0x30 and <= 0x39)
        or (>= 0x41 and <= 0x5A)
        or (>= 0x60 and <= 0x6F)
        or (>= 0xBA and <= 0xC0)
        or (>= 0xDB and <= 0xDF)
        or 0xE2;

    private static IEnumerable<KeyValuePair<ushort, string>> BuildNames()
    {
        for (ushort f = 1; f <= 24; f++)
        {
            yield return new((ushort)(F1 + f - 1), $"F{f}");
        }

        for (var c = 'A'; c <= 'Z'; c++)
        {
            yield return new(c, c.ToString());
        }

        for (var d = '0'; d <= '9'; d++)
        {
            yield return new(d, d.ToString());
            yield return new((ushort)(0x60 + d - '0'), $"Num{d}");
        }

        (ushort Key, string Name)[] others =
        [
            (Backspace, "Backspace"), (Tab, "Tab"), (Enter, "Enter"), (Shift, "Shift"), (Control, "Ctrl"), (Alt, "Alt"),
            (Pause, "Pause"), (CapsLock, "CapsLock"), (Escape, "Esc"), (Space, "Space"),
            (0x21, "PageUp"), (0x22, "PageDown"), (0x23, "End"), (0x24, "Home"),
            (0x25, "Left"), (0x26, "Up"), (0x27, "Right"), (0x28, "Down"),
            (PrintScreen, "PrintScreen"), (0x2D, "Insert"), (Delete, "Delete"),
            (LeftWindows, "LeftWindows"), (RightWindows, "RightWindows"), (0x5D, "Menu"),
            (0x6A, "NumMultiply"), (0x6B, "NumAdd"), (0x6D, "NumSubtract"), (0x6E, "NumDecimal"), (0x6F, "NumDivide"),
            (NumLock, "NumLock"), (ScrollLock, "ScrollLock"),
            (LeftShift, "LeftShift"), (RightShift, "RightShift"), (LeftControl, "LeftCtrl"), (RightControl, "RightCtrl"),
            (LeftAlt, "LeftAlt"), (RightAlt, "RightAlt"),
            (0xBA, "Semicolon"), (0xBB, "Equals"), (0xBC, "Comma"), (0xBD, "Minus"), (0xBE, "Period"), (0xBF, "Slash"),
            (0xC0, "Backtick"), (0xDB, "LeftBracket"), (0xDC, "Backslash"), (0xDD, "RightBracket"), (0xDE, "Quote"),
            (0xE2, "Oem102"),
        ];

        foreach (var (key, name) in others)
        {
            yield return new(key, name);
        }
    }
}
