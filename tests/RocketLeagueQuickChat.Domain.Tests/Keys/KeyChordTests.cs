using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Domain.Tests.Keys;

public class KeyChordTests
{
    private const string Field = "Trigger";

    private static readonly KeyModifiers[] EveryModifierCombination = [.. Enumerable.Range(0, 8).Select(m => (KeyModifiers)m)];

    [Fact]
    public void Text_puts_Ctrl_then_Alt_then_Shift_before_the_key() =>
        Assert.Equal("Ctrl+Alt+Shift+F13", new KeyChord(VirtualKeys.F13, KeyModifiers.Shift | KeyModifiers.Alt | KeyModifiers.Control).ToString());

    [Fact]
    public void A_plain_key_is_just_its_name() => Assert.Equal("F2", new KeyChord(0x71).ToString());

    [Fact]
    public void Every_named_key_with_every_modifier_combination_round_trips_through_text()
    {
        foreach (var key in VirtualKeys.Named)
        {
            foreach (var modifiers in EveryModifierCombination)
            {
                var chord = new KeyChord(key, modifiers);
                Assert.True(KeyChord.TryParse(chord.ToString(), out var parsed), chord.ToString());
                Assert.Equal(chord, parsed);
            }
        }
    }

    [Theory]
    [InlineData("shift+ctrl+f13")]
    [InlineData("Control + Shift + F13")]
    [InlineData("SHIFT+CTRL+F13")]
    public void Modifiers_parse_in_any_order_and_letter_case(string text)
    {
        Assert.True(KeyChord.TryParse(text, out var chord));
        Assert.Equal(new KeyChord(VirtualKeys.F13, KeyModifiers.Control | KeyModifiers.Shift), chord);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("+F1")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Ctrl+F1")]
    [InlineData("Win+F1")]
    [InlineData("Hyper+F1")]
    [InlineData("F25")]
    public void Malformed_text_does_not_parse(string? text) => Assert.False(KeyChord.TryParse(text, out _));

    [Fact]
    public void Packing_round_trips_every_key_and_modifier_combination()
    {
        for (var key = 0; key <= 0xFF; key++)
        {
            foreach (var modifiers in EveryModifierCombination)
            {
                var chord = new KeyChord((ushort)key, modifiers);
                Assert.True(KeyChord.TryUnpack(chord.Pack(), out var unpacked));
                Assert.Equal(chord, unpacked);
            }
        }
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0x8_0000L)]
    [InlineData(0x1_0000_0001L)]
    [InlineData(long.MaxValue)]
    public void Values_that_no_chord_packs_to_do_not_unpack(long packed) => Assert.False(KeyChord.TryUnpack(packed, out _));

    [Fact]
    public void Windows_is_not_a_modifier_a_chord_can_hold() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new KeyChord(VirtualKeys.F1, (KeyModifiers)8));

    [Theory]
    [InlineData(VirtualKeys.F13, KeyModifiers.None)]
    [InlineData(VirtualKeys.F24, KeyModifiers.None)]
    [InlineData(VirtualKeys.F1, KeyModifiers.None)]
    [InlineData(VirtualKeys.F1, KeyModifiers.Control)]
    [InlineData(VirtualKeys.T, KeyModifiers.Control | KeyModifiers.Shift)]
    [InlineData(VirtualKeys.Tab, KeyModifiers.Control)]
    [InlineData(VirtualKeys.F4, KeyModifiers.Control)]
    [InlineData(VirtualKeys.Delete, KeyModifiers.None)]
    [InlineData(VirtualKeys.Delete, KeyModifiers.Control)]
    [InlineData(VirtualKeys.Space, KeyModifiers.None)]
    [InlineData((ushort)0x60, KeyModifiers.None)]
    public void Ordinary_keys_can_be_triggers(ushort key, KeyModifiers modifiers) =>
        Assert.Empty(new KeyChord(key, modifiers).CheckAsTrigger(Field));

    [Theory]
    [InlineData((ushort)0x00, KeyModifiers.None)]
    [InlineData((ushort)0x01, KeyModifiers.None)]
    [InlineData((ushort)0xFF, KeyModifiers.None)]
    [InlineData(VirtualKeys.Packet, KeyModifiers.None)]
    [InlineData(VirtualKeys.Shift, KeyModifiers.None)]
    [InlineData(VirtualKeys.LeftControl, KeyModifiers.Control)]
    [InlineData(VirtualKeys.RightAlt, KeyModifiers.None)]
    [InlineData(VirtualKeys.LeftWindows, KeyModifiers.None)]
    [InlineData(VirtualKeys.CapsLock, KeyModifiers.None)]
    [InlineData(VirtualKeys.NumLock, KeyModifiers.Control)]
    [InlineData(VirtualKeys.ScrollLock, KeyModifiers.None)]
    [InlineData(VirtualKeys.PrintScreen, KeyModifiers.None)]
    [InlineData(VirtualKeys.Pause, KeyModifiers.None)]
    [InlineData(VirtualKeys.F12, KeyModifiers.None)]
    [InlineData(VirtualKeys.F12, KeyModifiers.Control)]
    [InlineData(VirtualKeys.Enter, KeyModifiers.None)]
    [InlineData(VirtualKeys.Enter, KeyModifiers.Control)]
    [InlineData(VirtualKeys.Escape, KeyModifiers.None)]
    [InlineData(VirtualKeys.Escape, KeyModifiers.Control)]
    [InlineData(VirtualKeys.Escape, KeyModifiers.Alt)]
    [InlineData(VirtualKeys.Escape, KeyModifiers.Control | KeyModifiers.Shift)]
    [InlineData(VirtualKeys.Tab, KeyModifiers.Alt)]
    [InlineData(VirtualKeys.Tab, KeyModifiers.Alt | KeyModifiers.Shift)]
    [InlineData(VirtualKeys.F4, KeyModifiers.Alt)]
    [InlineData(VirtualKeys.Space, KeyModifiers.Alt)]
    [InlineData(VirtualKeys.Delete, KeyModifiers.Control | KeyModifiers.Alt)]
    public void Keys_that_Windows_or_the_app_needs_cannot_be_triggers(ushort key, KeyModifiers modifiers)
    {
        var problem = Assert.Single(new KeyChord(key, modifiers).CheckAsTrigger(Field));
        Assert.Equal(Field, problem.Field);
    }

    [Theory]
    [InlineData(VirtualKeys.A, KeyModifiers.None)]
    [InlineData(VirtualKeys.A, KeyModifiers.Shift)]
    [InlineData(VirtualKeys.Space, KeyModifiers.None)]
    [InlineData(VirtualKeys.Tab, KeyModifiers.None)]
    [InlineData(VirtualKeys.Backspace, KeyModifiers.None)]
    [InlineData((ushort)0x26, KeyModifiers.None)]
    [InlineData((ushort)0x31, KeyModifiers.Shift)]
    [InlineData((ushort)0x65, KeyModifiers.None)]
    public void Keys_that_type_warn_that_the_game_loses_them(ushort key, KeyModifiers modifiers)
    {
        var chord = new KeyChord(key, modifiers);
        var warning = Assert.Single(chord.WarningsAsTrigger(Field));

        Assert.Equal(Field, warning.Field);
        Assert.Contains(chord.DisplayText, warning.Message, StringComparison.Ordinal);
        Assert.Contains("F13 to F24", warning.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(VirtualKeys.A, KeyModifiers.Control)]
    [InlineData(VirtualKeys.A, KeyModifiers.Alt | KeyModifiers.Shift)]
    [InlineData(VirtualKeys.F13, KeyModifiers.None)]
    [InlineData(VirtualKeys.F1, KeyModifiers.Shift)]
    [InlineData(VirtualKeys.Delete, KeyModifiers.None)]
    [InlineData(VirtualKeys.Space, KeyModifiers.Alt)]
    public void Keys_held_with_Ctrl_or_Alt_and_keys_that_do_not_type_have_no_warning(ushort key, KeyModifiers modifiers) =>
        Assert.Empty(new KeyChord(key, modifiers).WarningsAsTrigger(Field));
}
