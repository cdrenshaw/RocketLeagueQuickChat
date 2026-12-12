using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Typing;

namespace RocketLeagueQuickChat.Application.Tests.Typing;

public class TypingPreviewTests
{
    [Fact]
    public void A_typeable_message_gives_an_estimate_and_no_problem_characters()
    {
        var preview = Preview("GG go!");

        Assert.True(preview.CanType);
        Assert.Empty(preview.UntypeableCharacters);
        Assert.Equal("US", preview.LayoutName);
        Assert.Equal(TimeSpan.FromMilliseconds(44), preview.Estimate);
        Assert.Equal("Takes about 0.1 s", preview.EstimateText);
        Assert.Null(preview.ProblemText);
    }

    [Fact]
    public void Untypeable_characters_are_named_and_no_estimate_is_given()
    {
        var preview = Preview("Olé señor");

        Assert.False(preview.CanType);
        Assert.Equal(['é', 'ñ'], preview.UntypeableCharacters);
        Assert.Equal("US", preview.LayoutName);
        Assert.Null(preview.Estimate);
        Assert.Null(preview.EstimateText);
    }

    [Fact]
    public void Preview_tidies_text_the_way_a_saved_chat_does() =>
        Assert.Equal(['\u00E9'], Preview("  Ole\u0301  ").UntypeableCharacters);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    [InlineData("\u200B")]
    public void Blank_text_gives_an_empty_preview(string message)
    {
        var preview = Preview(message);

        Assert.Same(TypingPreview.None, preview);
        Assert.Empty(preview.UntypeableCharacters);
        Assert.Null(preview.Estimate);
        Assert.Null(preview.ProblemText);
    }

    [Fact]
    public void Surrogates_and_invisible_characters_are_left_to_the_message_rules()
    {
        // Only "GG" is previewed: 2 events for the chat key, 8 for the text, and 25 ms for chat to open.
        foreach (var message in new[] { "GG\t\U0001F600", "GG\uFFFE" })
        {
            var preview = Preview(message);

            Assert.True(preview.CanType);
            Assert.Empty(preview.UntypeableCharacters);
            Assert.Equal(TimeSpan.FromMilliseconds(35), preview.Estimate);
        }
    }

    [Fact]
    public void The_problem_text_names_the_characters_and_the_layout() =>
        Assert.Equal("Your keyboard layout (US) can't type 'é' or 'ñ'.", Preview("Olé señor").ProblemText);

    [Fact]
    public void An_invisible_untypeable_character_is_shown_by_its_code() =>
        Assert.Equal("Your keyboard layout (US) can't type U+00A0.", Preview("GG\u00A0go").ProblemText);

    private static TypingPreview Preview(string message) =>
        TypingScriptBuilder.Preview(message, new FakeKeyLayout(), TypingSettings.Default);
}
