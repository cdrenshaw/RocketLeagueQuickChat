using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Domain.Tests.Keys;

public class VirtualKeysTests
{
    [Fact]
    public void Every_named_key_parses_back_from_its_name()
    {
        foreach (var key in VirtualKeys.Named)
        {
            Assert.True(VirtualKeys.TryParse(VirtualKeys.Name(key), out var parsed), VirtualKeys.Name(key));
            Assert.Equal(key, parsed);
        }
    }

    // Names appear in exported files, so they must never change.
    [Theory]
    [InlineData((ushort)0x08, "Backspace")]
    [InlineData((ushort)0x11, "Ctrl")]
    [InlineData((ushort)0x1B, "Esc")]
    [InlineData((ushort)0x20, "Space")]
    [InlineData((ushort)0x30, "0")]
    [InlineData((ushort)0x41, "A")]
    [InlineData((ushort)0x60, "Num0")]
    [InlineData((ushort)0x70, "F1")]
    [InlineData((ushort)0x7C, "F13")]
    [InlineData((ushort)0x87, "F24")]
    [InlineData((ushort)0xA2, "LeftCtrl")]
    [InlineData((ushort)0xBA, "Semicolon")]
    [InlineData((ushort)0xC0, "Backtick")]
    [InlineData((ushort)0xDB, "LeftBracket")]
    [InlineData((ushort)0xE2, "Oem102")]
    public void A_key_keeps_its_published_name(ushort key, string name) => Assert.Equal(name, VirtualKeys.Name(key));

    [Theory]
    [InlineData(VirtualKeys.F13, "F13")]
    [InlineData(VirtualKeys.A, "A")]
    [InlineData(0x21, "Page Up")]
    [InlineData(0x61, "Num 1")]
    [InlineData(0xAF, "Volume Up")]
    [InlineData(0xB3, "Play/Pause")]
    [InlineData(0xE8, "VK_E8")]
    public void A_key_has_a_name_the_player_can_read(ushort key, string name) => Assert.Equal(name, VirtualKeys.DisplayName(key));

    // Two keys with one name would make "X is already used by ..." a riddle.
    [Fact]
    public void No_two_keys_share_a_display_name()
    {
        var names = Enumerable.Range(1, 0xFE).Select(k => VirtualKeys.DisplayName((ushort)k)).ToList();

        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Names_parse_in_any_letter_case()
    {
        Assert.True(VirtualKeys.TryParse("esc", out var key));
        Assert.Equal(VirtualKeys.Escape, key);
    }

    [Fact]
    public void A_key_without_a_name_round_trips_as_its_code()
    {
        Assert.Equal("VK_A6", VirtualKeys.Name(0xA6));
        Assert.True(VirtualKeys.TryParse("VK_A6", out var key));
        Assert.Equal((ushort)0xA6, key);
    }

    [Theory]
    [InlineData("")]
    [InlineData("F25")]
    [InlineData("VK_")]
    [InlineData("VK_00")]
    [InlineData("VK_FF")]
    [InlineData("VK_100")]
    [InlineData("VK_-1")]
    public void Unknown_names_do_not_parse(string text) => Assert.False(VirtualKeys.TryParse(text, out _));

    [Theory]
    [InlineData(VirtualKeys.Shift)]
    [InlineData(VirtualKeys.Control)]
    [InlineData(VirtualKeys.Alt)]
    [InlineData(VirtualKeys.LeftShift)]
    [InlineData(VirtualKeys.RightAlt)]
    [InlineData(VirtualKeys.LeftWindows)]
    [InlineData(VirtualKeys.RightWindows)]
    public void Shift_Ctrl_Alt_and_Windows_are_modifiers(ushort key) => Assert.True(VirtualKeys.IsModifier(key));

    [Theory]
    [InlineData(VirtualKeys.F13)]
    [InlineData(VirtualKeys.T)]
    [InlineData(VirtualKeys.CapsLock)]
    public void Other_keys_are_not_modifiers(ushort key) => Assert.False(VirtualKeys.IsModifier(key));

    [Theory]
    [InlineData(VirtualKeys.A)]
    [InlineData((ushort)0x39)]
    [InlineData(VirtualKeys.Space)]
    [InlineData(VirtualKeys.Tab)]
    [InlineData(VirtualKeys.Backspace)]
    [InlineData((ushort)0x25)]
    [InlineData((ushort)0x60)]
    [InlineData((ushort)0xBA)]
    [InlineData((ushort)0xDE)]
    [InlineData((ushort)0xE2)]
    public void Keys_that_type_or_move_the_caret_are_typing_keys(ushort key) => Assert.True(VirtualKeys.IsTypingKey(key));

    [Theory]
    [InlineData(VirtualKeys.F1)]
    [InlineData(VirtualKeys.F13)]
    [InlineData(VirtualKeys.Enter)]
    [InlineData(VirtualKeys.Escape)]
    [InlineData(VirtualKeys.Delete)]
    [InlineData(VirtualKeys.LeftControl)]
    public void Function_and_control_keys_are_not_typing_keys(ushort key) => Assert.False(VirtualKeys.IsTypingKey(key));

    [Theory]
    [InlineData((ushort)0x00)]
    [InlineData((ushort)0x01)]
    [InlineData((ushort)0x06)]
    [InlineData((ushort)0xFF)]
    [InlineData(VirtualKeys.ProcessKey)]
    [InlineData(VirtualKeys.Packet)]
    public void Mouse_buttons_and_pseudo_keys_are_not_usable(ushort key) => Assert.False(VirtualKeys.IsUsableKey(key));
}
