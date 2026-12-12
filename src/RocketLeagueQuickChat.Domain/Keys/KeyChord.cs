using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Domain.Keys;

/// <summary>
/// A key and the modifiers held with it, such as Ctrl+F13. Any key and modifiers make a chord, because the same type
/// also describes what the player pressed. Whether a chord can trigger a quick chat is a separate check,
/// <see cref="CheckAsTrigger"/>.
/// </summary>
public readonly record struct KeyChord
{
    private const KeyModifiers AllModifiers = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift;

    public KeyChord(ushort key, KeyModifiers modifiers = KeyModifiers.None)
    {
        if ((modifiers & ~AllModifiers) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(modifiers), modifiers, "Only Ctrl, Alt and Shift are modifiers.");
        }

        Key = key;
        Modifiers = modifiers;
    }

    /// <summary>The Windows virtual-key code.</summary>
    public ushort Key { get; }

    public KeyModifiers Modifiers { get; }

    /// <summary>What the player reads: "Ctrl+Page Up", with <see cref="VirtualKeys.DisplayName"/>.</summary>
    public string DisplayText => WithModifiers(VirtualKeys.DisplayName(Key));

    /// <summary>
    /// "Ctrl+Alt+Shift+F13": modifiers in that order, then the key's name from <see cref="VirtualKeys"/>. Exported files
    /// hold this text, so it never changes. <see cref="DisplayText"/> is for the player.
    /// </summary>
    public override string ToString() => WithModifiers(VirtualKeys.Name(Key));

    /// <summary>Reads what <see cref="ToString"/> writes, with modifiers in any order and any letter case.</summary>
    public static bool TryParse(string? text, out KeyChord chord)
    {
        chord = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = KeyModifiers.None;
        foreach (var part in parts[..^1])
        {
            KeyModifiers modifier = part.ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => KeyModifiers.Control,
                "ALT" => KeyModifiers.Alt,
                "SHIFT" => KeyModifiers.Shift,
                _ => KeyModifiers.None,
            };

            if (modifier == KeyModifiers.None || modifiers.HasFlag(modifier))
            {
                return false;
            }

            modifiers |= modifier;
        }

        if (!VirtualKeys.TryParse(parts[^1], out var key))
        {
            return false;
        }

        chord = new KeyChord(key, modifiers);
        return true;
    }

    /// <summary>One integer for storage: the modifiers above the low 16 bits, the key below.</summary>
    public int Pack() => ((int)Modifiers << 16) | Key;

    public static bool TryUnpack(long packed, out KeyChord chord)
    {
        if (packed is < 0 or > (((int)AllModifiers << 16) | 0xFFFF))
        {
            chord = default;
            return false;
        }

        chord = new KeyChord((ushort)(packed & 0xFFFF), (KeyModifiers)(packed >> 16));
        return true;
    }

    /// <summary>
    /// What stops this chord from triggering a quick chat. Windows or the app itself needs some keys, and some can't be
    /// registered as hotkeys at all.
    /// </summary>
    public IReadOnlyList<Problem> CheckAsTrigger(string field)
    {
        string? message = Key switch
        {
            _ when !VirtualKeys.IsUsableKey(Key) => "This key can't be used.",
            _ when VirtualKeys.IsModifier(Key) => "Pick a key to go with the modifier. Shift, Ctrl, Alt or Windows alone can't be a quick chat key.",
            VirtualKeys.CapsLock or VirtualKeys.NumLock or VirtualKeys.ScrollLock => "Lock keys can't be quick chat keys.",
            VirtualKeys.PrintScreen or VirtualKeys.Pause => "Windows uses this key, so it can't be a quick chat key.",
            VirtualKeys.F12 => "Windows reserves F12 for debuggers, so it can't be a quick chat key.",
            VirtualKeys.Enter => "RL Quick Chat presses Enter to send each message, so Enter can't be a quick chat key.",
            VirtualKeys.Escape => "RL Quick Chat presses Esc to close chat if typing stops, so Esc can't be a quick chat key.",
            _ => ReservedChord(),
        };

        return message is null ? [] : [new Problem(field, message)];
    }

    /// <summary>
    /// Allowed, but likely regretted: a key that types or moves the caret, pressed without Ctrl or Alt. While Rocket League
    /// is in front, the hotkey takes the key from the game, including when the player types in chat.
    /// </summary>
    public IReadOnlyList<Problem> WarningsAsTrigger(string field)
    {
        var plain = (Modifiers & ~KeyModifiers.Shift) == KeyModifiers.None;
        return plain && VirtualKeys.IsTypingKey(Key) && CheckAsTrigger(field).Count == 0
            ?
            [
                new Problem(
                    field,
                    $"While Rocket League is in front, {DisplayText} only types this quick chat, so you can't use it in the game or type it in chat. "
                    + "F13 to F24 avoid this if your controller's software offers them; otherwise pick a key you don't use in Rocket League."),
            ]
            : [];
    }

    private string WithModifiers(string text)
    {
        if (Modifiers.HasFlag(KeyModifiers.Shift))
        {
            text = "Shift+" + text;
        }

        if (Modifiers.HasFlag(KeyModifiers.Alt))
        {
            text = "Alt+" + text;
        }

        if (Modifiers.HasFlag(KeyModifiers.Control))
        {
            text = "Ctrl+" + text;
        }

        return text;
    }

    private string? ReservedChord()
    {
        var alt = Modifiers.HasFlag(KeyModifiers.Alt);
        return Key switch
        {
            VirtualKeys.Tab when alt => "Windows uses Alt+Tab to switch apps, so it can't be a quick chat key.",
            VirtualKeys.F4 when alt => "Windows uses Alt+F4 to close apps, so it can't be a quick chat key.",
            VirtualKeys.Space when alt => "Windows uses Alt+Space for the window menu, so it can't be a quick chat key.",
            VirtualKeys.Delete when alt && Modifiers.HasFlag(KeyModifiers.Control) => "Windows reserves Ctrl+Alt+Delete, so it can't be a quick chat key.",
            _ => null,
        };
    }
}
