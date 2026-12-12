using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Typing;

/// <summary>
/// The real layout functions, which change nothing. The US checks skip on a PC whose own layout isn't US, because a test
/// never loads one. On CI they fail instead, so nobody can miss that they don't run there.
/// </summary>
public sealed class Win32KeyboardLayoutMapperTests
{
    private const uint UsLayout = 0x04090409;

    private readonly Win32KeyboardLayoutMapper mapper = new();

    [Fact]
    public void The_US_layout_maps_every_printable_ASCII_character()
    {
        var layout = UsOrSkip();

        for (var character = ' '; character <= '~'; character++)
        {
            var mapping = Assert.NotNull(layout.MapCharacter(character));
            Assert.NotEqual(0, mapping.Key.ScanCode);
            Assert.False(mapping.Key.IsExtended);
            Assert.Equal(char.IsAsciiLetter(character), mapping.CapsLockFlipsShift);
            Assert.Equal(char.IsAsciiLetterUpper(character) || "~!@#$%^&*()_+{}|:\"<>?".Contains(character, StringComparison.Ordinal), mapping.Shift);
        }

        Assert.Null(layout.MapCharacter('é'));
        Assert.Null(layout.MapCharacter('€'));
        Assert.Null(layout.MapCharacter('\uD83D'));
    }

    [Fact]
    public void The_US_layout_has_the_scan_codes_the_game_was_tested_with()
    {
        var layout = UsOrSkip();

        Assert.Equal(new CharacterMapping(new PhysicalKey(0x47, 0x22, IsExtended: false), Shift: true, CapsLockFlipsShift: true), layout.MapCharacter('G'));
        Assert.Equal(new CharacterMapping(new PhysicalKey(0x20, 0x39, IsExtended: false), Shift: false, CapsLockFlipsShift: false), layout.MapCharacter(' '));
        Assert.Equal("US", layout.DisplayName);
    }

    // These keys sit in the same place on every layout. Windows gives End the number pad's scan code with no E0 prefix, and
    // that is what moved the caret in the game.
    [Fact]
    public void The_keys_typing_needs_have_their_scan_codes()
    {
        var layout = mapper.LayoutFor(0);

        Assert.Equal(new PhysicalKey(VirtualKeys.End, 0x4F, IsExtended: false), layout.MapVirtualKey(VirtualKeys.End));
        Assert.Equal(new PhysicalKey(VirtualKeys.Enter, 0x1C, IsExtended: false), layout.MapVirtualKey(VirtualKeys.Enter));
        Assert.Equal(new PhysicalKey(VirtualKeys.Escape, 0x01, IsExtended: false), layout.MapVirtualKey(VirtualKeys.Escape));
        Assert.Equal(new PhysicalKey(VirtualKeys.LeftShift, 0x2A, IsExtended: false), layout.MapVirtualKey(VirtualKeys.LeftShift));
        Assert.Equal(new PhysicalKey(VirtualKeys.RightControl, 0x1D, IsExtended: true), layout.MapVirtualKey(VirtualKeys.RightControl));
        Assert.Equal(new PhysicalKey(0xFF, 0, IsExtended: false), layout.MapVirtualKey(0xFF));
    }

    [Fact]
    public void A_thread_that_is_gone_uses_the_calling_threads_layout()
    {
        var gone = 0u;
        var thread = new Thread(() => gone = Interop.CurrentThreadId());
        thread.Start();
        thread.Join();

        Assert.Same(mapper.LayoutFor(0), mapper.LayoutFor(gone));
        Assert.Same(mapper.LayoutFor(0), mapper.LayoutFor(uint.MaxValue - 2));
    }

    [Fact]
    public void Each_thread_has_the_layout_Windows_names_for_it_at_that_moment()
    {
        var layouts = new Dictionary<uint, nint> { [0] = 0x04090409, [7] = 0x04070407 };
        var switching = new Win32KeyboardLayoutMapper(threadId => layouts.GetValueOrDefault(threadId));

        var german = switching.LayoutFor(7);
        Assert.Equal("German", german.DisplayName);
        Assert.Equal("US", switching.LayoutFor(0).DisplayName);
        Assert.Same(switching.LayoutFor(0), switching.LayoutFor(8));

        layouts[7] = 0x08090809;
        Assert.Equal("United Kingdom", switching.LayoutFor(7).DisplayName);

        layouts[7] = 0x04070407;
        Assert.Same(german, switching.LayoutFor(7));
    }

    // Windows answers nothing for a layout it hasn't loaded, so an answer here would come from another layout.
    [Fact]
    public void A_layout_this_PC_hasnt_loaded_types_nothing()
    {
        var translator = new Win32LayoutTranslator(new HKL(unchecked((nint)0xFFFFFFFFFABC0409)));

        Assert.Equal(0, translator.KeyAt(0x1E));
        Assert.Equal(0u, translator.ScanCodeFor(0x41));
        Assert.Null(translator.CharacterOf(0x41, 0x1E, shift: false, capsLock: false));
    }

    private IKeyLayout UsOrSkip()
    {
        var isUs = (nint)PInvoke.GetKeyboardLayout(0) == (nint)UsLayout;
        Assert.SkipUnless(isUs || Environment.GetEnvironmentVariable("CI") == "true", "This PC's keyboard layout isn't US.");
        return mapper.LayoutFor(0);
    }
}
