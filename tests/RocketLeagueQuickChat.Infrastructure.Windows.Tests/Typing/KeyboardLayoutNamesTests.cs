using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Typing;

/// <summary>Names from this PC's own list of layouts, which every Windows ships in full. Nothing is loaded.</summary>
public sealed class KeyboardLayoutNamesTests
{
    [Theory]
    [InlineData(0x04090409, "US")]
    [InlineData(0x08090809, "United Kingdom")]
    [InlineData(0x04070407, "German")]
    [InlineData(0x04070409, "German")]
    [InlineData(0xF0010409, "United States-International")]
    public void A_layout_has_the_name_Windows_gives_it(long layout, string expected) =>
        Assert.Equal(expected, KeyboardLayoutNames.NameOf((nint)layout));

    [Fact]
    public void An_unknown_layout_falls_back_to_its_language() =>
        Assert.Equal("English (United States)", KeyboardLayoutNames.NameOf(unchecked((nint)0xFFFF0409)));

    [Fact]
    public void Even_a_made_up_language_has_some_name() =>
        Assert.NotEmpty(KeyboardLayoutNames.NameOf(unchecked((nint)0xFFFFFFFF)));
}
