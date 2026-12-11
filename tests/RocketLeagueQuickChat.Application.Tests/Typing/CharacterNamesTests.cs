using System.Globalization;
using RocketLeagueQuickChat.Application.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Typing;

public class CharacterNamesTests
{
    [Theory]
    [InlineData('é', "'é'")]
    [InlineData('a', "'a'")]
    [InlineData('!', "'!'")]
    public void A_visible_character_is_shown_in_quotes(char character, string expected) =>
        Assert.Equal(expected, CharacterNames.Describe(character));

    // Code points, not chars: theory data is serialized as UTF-8, which would replace a lone surrogate.
    [Theory]
    [InlineData(0x00A0)]
    [InlineData(0x0020)]
    [InlineData(0x0009)]
    [InlineData(0x0303)]
    [InlineData(0x20DD)]
    [InlineData(0x200B)]
    [InlineData(0xD83D)]
    public void An_invisible_character_is_shown_by_its_code(int code) =>
        Assert.Equal(string.Create(CultureInfo.InvariantCulture, $"U+{code:X4}"), CharacterNames.Describe((char)code));

    [Theory]
    [InlineData("é", "'é'")]
    [InlineData("éñ", "'é' or 'ñ'")]
    [InlineData("éñß", "'é', 'ñ' or 'ß'")]
    [InlineData("éñßøå", "'é', 'ñ', 'ß' and 2 more")]
    public void Lists_read_plainly(string characters, string expected) =>
        Assert.Equal(expected, CharacterNames.DescribeAll(characters.ToCharArray()));
}
