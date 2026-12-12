using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Typing;

/// <summary>How a layout's answers become a mapping, for layouts a test can't load without changing the player's.</summary>
public sealed class Win32KeyLayoutTests
{
    private const ushort OemKey = 0xBA;

    private readonly FakeLayoutTranslator translator = new();

    [Fact]
    public void A_letter_follows_Caps_Lock()
    {
        var layout = Layout(translator.Key(0x41, 0x1E, 'a', 'A', 'A', 'a'));

        var key = new PhysicalKey(0x41, 0x1E, IsExtended: false);
        Assert.Equal(new CharacterMapping(key, Shift: false, CapsLockFlipsShift: true), layout.MapCharacter('a'));
        Assert.Equal(new CharacterMapping(key, Shift: true, CapsLockFlipsShift: true), layout.MapCharacter('A'));
    }

    [Fact]
    public void A_digit_doesnt_follow_Caps_Lock()
    {
        var layout = Layout(translator.Key(0x31, 0x02, '1', '!', '1', '!'));

        Assert.Equal(new CharacterMapping(new PhysicalKey(0x31, 0x02, IsExtended: false), Shift: true, CapsLockFlipsShift: false), layout.MapCharacter('!'));
    }

    [Fact]
    public void Space_never_gains_Shift_from_Caps_Lock()
    {
        var layout = Layout(translator.Key(0x20, 0x39, ' ', ' ', ' ', ' '));

        Assert.Equal(new CharacterMapping(new PhysicalKey(0x20, 0x39, IsExtended: false), Shift: false, CapsLockFlipsShift: false), layout.MapCharacter(' '));
    }

    // The French layout types its digits with Shift, and Caps Lock turns that round.
    [Fact]
    public void A_digit_that_needs_Shift_may_follow_Caps_Lock()
    {
        var layout = Layout(translator.Key(0x31, 0x02, '&', '1', '1', '&'));

        Assert.Equal(new CharacterMapping(new PhysicalKey(0x31, 0x02, IsExtended: false), Shift: true, CapsLockFlipsShift: true), layout.MapCharacter('1'));
    }

    // Swiss German: Caps Lock gives this key a third character, so neither Shift state types the first two.
    [Fact]
    public void A_key_with_a_third_character_under_Caps_Lock_is_mapped_for_Caps_Lock_off()
    {
        var layout = Layout(translator.Key(OemKey, 0x1A, 'ü', 'è', 'Ü', 'È'));

        Assert.Equal(new CharacterMapping(new PhysicalKey(OemKey, 0x1A, IsExtended: false), Shift: false, CapsLockFlipsShift: false), layout.MapCharacter('ü'));
    }

    // Turkish Q: AltGr+I types i too, and VkKeyScanExW answers with that. The key of its own is the one to press.
    [Fact]
    public void A_character_is_typed_by_the_key_that_needs_no_AltGr()
    {
        var layout = Layout(translator.Key(0x49, 0x17, 'ı', 'I', 'I', 'ı').Key(0xDE, 0x28, 'i', 'İ', 'İ', 'i'));

        Assert.Equal(new CharacterMapping(new PhysicalKey(0xDE, 0x28, IsExtended: false), Shift: false, CapsLockFlipsShift: true), layout.MapCharacter('i'));
    }

    // With Num Lock off, the scan code of the number pad's 5 presses Clear.
    [Fact]
    public void A_number_pad_digit_is_never_used()
    {
        var layout = Layout(translator.Key(0x0C, 0x4C, null, null, null, null).Key(0x65, 0x4C, '5', '5', '5', '5'));

        Assert.Null(layout.MapCharacter('5'));
    }

    [Fact]
    public void The_first_key_by_scan_code_wins()
    {
        var layout = Layout(translator.Key(0xE2, 0x56, '\\', '|', '\\', '|').Key(0xDC, 0x2B, '\\', '|', '\\', '|'));

        Assert.Equal(0x2B, Assert.NotNull(layout.MapCharacter('|')).Key.ScanCode);
    }

    [Fact]
    public void A_layout_read_while_a_dead_key_waits_is_read_again()
    {
        var layout = Layout(translator.Key(0x41, 0x1E, 'á', 'Á', 'Á', 'á'));
        Assert.Null(layout.MapCharacter(' '));

        _ = translator.Key(0x20, 0x39, ' ', ' ', ' ', ' ');

        Assert.NotNull(layout.MapCharacter(' '));
    }

    // Reading a layout takes milliseconds, too long to do for every character.
    [Fact]
    public void A_whole_layout_is_read_once()
    {
        var layout = Layout(translator.Key(0x20, 0x39, ' ', ' ', ' ', ' '));
        Assert.NotNull(layout.MapCharacter(' '));

        _ = translator.Key(0x41, 0x1E, 'a', 'A', 'A', 'a');

        Assert.Null(layout.MapCharacter('a'));
    }

    // US-International: the apostrophe's key types nothing until a letter follows.
    [Fact]
    public void A_dead_key_cant_be_typed()
    {
        var layout = Layout(translator.Key(0xDE, 0x28, null, null, null, null));

        Assert.Null(layout.MapCharacter('\''));
    }

    [Fact]
    public void A_character_the_layout_lacks_or_a_key_without_a_scan_code_cant_be_typed()
    {
        var layout = Layout(translator.Key(0x41, 0, 'a', 'A', 'A', 'a'));

        Assert.Null(layout.MapCharacter('é'));
        Assert.Null(layout.MapCharacter('a'));
    }

    [Theory]
    [InlineData(0xE04Fu, 0x4F, true)]
    [InlineData(0x4Fu, 0x4F, false)]
    [InlineData(0xE11Du, 0x1D, false)]
    [InlineData(0u, 0, false)]
    public void Only_an_E0_prefix_means_extended(uint scanCode, int expected, bool isExtended)
    {
        var layout = Layout(translator.Key(0x23, scanCode, null, null, null, null));

        Assert.Equal(new PhysicalKey(0x23, (ushort)expected, isExtended), layout.MapVirtualKey(0x23));
    }

    [Fact]
    public void The_name_is_read_once_and_only_when_asked_for()
    {
        var reads = 0;
        var layout = new Win32KeyLayout(translator, () => $"Layout {++reads}");
        Assert.Equal(0, reads);

        Assert.Equal("Layout 1", layout.DisplayName);
        Assert.Equal("Layout 1", layout.DisplayName);
    }

    private static Win32KeyLayout Layout(FakeLayoutTranslator translator) => new(translator, () => "Test");
}
