using System.Collections.Frozen;
using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>One keyboard layout. Its characters and its name are each read once, when first asked for.</summary>
internal sealed class Win32KeyLayout(ILayoutTranslator translator, Func<string> readName) : IKeyLayout
{
    /// <summary>Above this, a scan code's high bit means a key going up.</summary>
    private const ushort LastScanCode = 0x7F;

    private readonly Lazy<string> name = new(readName);
    private FrozenDictionary<char, CharacterMapping>? characters;

    public string DisplayName => name.Value;

    /// <summary>
    /// The first key, by scan code, that types the character plain or with Shift. Not VkKeyScanExW: it answers with the
    /// first place a character has in the layout's own tables, which is AltGr+I for a Turkish i that has a key to itself.
    /// </summary>
    public CharacterMapping? MapCharacter(char character)
    {
        var known = characters;
        if (known is null)
        {
            known = ReadCharacters(translator);

            // Every layout types a space. Without one, a dead key was waiting for its letter, so read again next time.
            if (known.ContainsKey(' '))
            {
                characters = known;
            }
        }

        return known.TryGetValue(character, out var mapping) ? mapping : null;
    }

    /// <summary>
    /// Exactly what Windows answers. The MapVirtualKeyEx page promises an E0 prefix for an extended key, but End, Home,
    /// Insert, Delete, Page Up, Page Down and the arrow keys get none, so they come out without the extended flag. That is
    /// how End was proven in the game (ADR 0005): don't add it.
    /// </summary>
    public PhysicalKey MapVirtualKey(ushort virtualKey) => ToKey(virtualKey, translator.ScanCodeFor(virtualKey));

    /// <summary>
    /// Characters go by scan code alone, so the key asked about is the one the scan code presses. The number pad's digits
    /// and decimal point never match: with Num Lock off, their scan codes are End, Delete and so on.
    /// </summary>
    private static FrozenDictionary<char, CharacterMapping> ReadCharacters(ILayoutTranslator translator)
    {
        Dictionary<char, CharacterMapping> found = [];
        for (ushort scanCode = 1; scanCode <= LastScanCode; scanCode++)
        {
            var virtualKey = translator.KeyAt(scanCode);
            if (virtualKey == 0)
            {
                continue;
            }

            foreach (var shift in (ReadOnlySpan<bool>)[false, true])
            {
                if (translator.CharacterOf(virtualKey, scanCode, shift, capsLock: false) is not { } character)
                {
                    continue;
                }

                // Space types a space either way, so it must not count as flipped, or Caps Lock would add Shift to it.
                var capsLockFlipsShift = translator.CharacterOf(virtualKey, scanCode, shift, capsLock: true) != character
                    && translator.CharacterOf(virtualKey, scanCode, !shift, capsLock: true) == character;
                _ = found.TryAdd(character, new CharacterMapping(ToKey(virtualKey, scanCode), shift, capsLockFlipsShift));
            }
        }

        return found.ToFrozenDictionary();
    }

    private static PhysicalKey ToKey(ushort virtualKey, uint scanCode) =>
        new(virtualKey, (ushort)(scanCode & 0xFF), IsExtended: (scanCode & 0xFF00) == 0xE000);
}
