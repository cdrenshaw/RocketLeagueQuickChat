using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// A US QWERTY subset with set-1 scan codes: letters, digits, Space and US punctuation, with '1' and '!' on one key.
/// Letters flip Shift under Caps Lock. Some scan codes equal virtual-key codes the script rules care about ('h' is scan
/// 0x23 like End's virtual key, '=' 0x0D like Enter's, ']' 0x1B like Esc's, 't' 0x14 like Caps Lock's), so a check that
/// looks at the wrong field fails.
/// </summary>
internal sealed class FakeKeyLayout : IKeyLayout
{
    public const ushort LeftShiftScanCode = 0x2A;

    private static readonly Entry[] Entries = BuildEntries();

    private readonly Lock gate = new();
    private readonly HashSet<char> extended = [];
    private readonly HashSet<char> noScanCode = [];
    private readonly List<char> asked = [];

    public string DisplayName => "US";

    /// <summary>Maps '\r', '\x1b', '\t' and '\b' to Enter, Esc, Tab and Backspace, the way VkKeyScanExW does.</summary>
    public bool MapControlCharacters { get; init; }

    /// <summary>Every character <see cref="MapCharacter"/> was asked about, in order.</summary>
    public IReadOnlyList<char> Asked
    {
        get
        {
            lock (gate)
            {
                return [.. asked];
            }
        }
    }

    /// <summary>Puts <paramref name="character"/> on an extended key, which the builder can't type by scan code.</summary>
    public void MarkExtended(char character)
    {
        lock (gate)
        {
            extended.Add(character);
        }
    }

    /// <summary>Leaves <paramref name="character"/>'s key with no scan code, which the builder can't type by scan code.</summary>
    public void MarkNoScanCode(char character)
    {
        lock (gate)
        {
            noScanCode.Add(character);
        }
    }

    public CharacterMapping? MapCharacter(char character)
    {
        bool isExtended;
        bool hasNoScanCode;
        lock (gate)
        {
            asked.Add(character);
            isExtended = extended.Contains(character);
            hasNoScanCode = noScanCode.Contains(character);
        }

        if (MapControlCharacters && ControlKey(character) is { } control)
        {
            return new CharacterMapping(control, Shift: false, CapsLockFlipsShift: false);
        }

        foreach (var entry in Entries)
        {
            if (entry.Unshifted == character || entry.Shifted == character)
            {
                return new CharacterMapping(
                    new PhysicalKey(entry.VirtualKey, hasNoScanCode ? (ushort)0 : entry.ScanCode, isExtended),
                    Shift: entry.Shifted == character,
                    CapsLockFlipsShift: entry.IsLetter);
            }
        }

        return null;
    }

    public PhysicalKey MapVirtualKey(ushort virtualKey) => virtualKey switch
    {
        VirtualKeys.T => new(virtualKey, 0x14, false),
        VirtualKeys.Y => new(virtualKey, 0x15, false),
        VirtualKeys.U => new(virtualKey, 0x16, false),
        0x23 => new(virtualKey, 0x4F, true),
        VirtualKeys.Enter => new(virtualKey, 0x1C, false),
        VirtualKeys.Escape => new(virtualKey, 0x01, false),
        VirtualKeys.LeftShift => new(virtualKey, LeftShiftScanCode, false),
        VirtualKeys.CapsLock => new(virtualKey, 0x3A, false),
        _ => new(virtualKey, 0, false),
    };

    /// <summary>The character a key-down of <paramref name="scanCode"/> types, or null for a key this layout has no character on.</summary>
    public static char? CharFor(ushort scanCode, bool shift, bool capsLockOn)
    {
        foreach (var entry in Entries)
        {
            if (entry.ScanCode == scanCode)
            {
                var shifted = entry.IsLetter ? shift ^ capsLockOn : shift;
                return shifted && entry.Shifted is { } upper ? upper : entry.Unshifted;
            }
        }

        return null;
    }

    private static PhysicalKey? ControlKey(char character) => character switch
    {
        '\r' => new PhysicalKey(VirtualKeys.Enter, 0x1C, false),
        '\x1b' => new PhysicalKey(VirtualKeys.Escape, 0x01, false),
        '\t' => new PhysicalKey(VirtualKeys.Tab, 0x0F, false),
        '\b' => new PhysicalKey(VirtualKeys.Backspace, 0x0E, false),
        _ => null,
    };

    private static Entry[] BuildEntries()
    {
        List<Entry> entries = [new(' ', null, VirtualKeys.Space, 0x39, false)];

        // Letters by keyboard row, with their set-1 scan codes.
        (string Letters, ushort FirstScanCode)[] rows = [("qwertyuiop", 0x10), ("asdfghjkl", 0x1E), ("zxcvbnm", 0x2C)];
        foreach (var (letters, first) in rows)
        {
            for (var i = 0; i < letters.Length; i++)
            {
                var letter = letters[i];
                var upper = char.ToUpperInvariant(letter);
                entries.Add(new(letter, upper, upper, (ushort)(first + i), true));
            }
        }

        const string digits = "1234567890";
        const string shiftedDigits = "!@#$%^&*()";
        for (var i = 0; i < digits.Length; i++)
        {
            entries.Add(new(digits[i], shiftedDigits[i], digits[i], (ushort)(0x02 + i), false));
        }

        entries.AddRange(
        [
            new('-', '_', 0xBD, 0x0C, false),
            new('=', '+', 0xBB, 0x0D, false),
            new('[', '{', 0xDB, 0x1A, false),
            new(']', '}', 0xDD, 0x1B, false),
            new(';', ':', 0xBA, 0x27, false),
            new('\'', '"', 0xDE, 0x28, false),
            new('`', '~', 0xC0, 0x29, false),
            new('\\', '|', 0xDC, 0x2B, false),
            new(',', '<', 0xBC, 0x33, false),
            new('.', '>', 0xBE, 0x34, false),
            new('/', '?', 0xBF, 0x35, false),
        ]);

        return [.. entries];
    }

    private readonly record struct Entry(char Unshifted, char? Shifted, ushort VirtualKey, ushort ScanCode, bool IsLetter);
}
