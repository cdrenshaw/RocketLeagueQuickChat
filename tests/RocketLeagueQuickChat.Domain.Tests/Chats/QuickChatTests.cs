using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Domain.Tests.Chats;

public class QuickChatTests
{
    private static readonly Guid Id = Guid.Parse("6f1c2d6e-0d5b-4c3a-9a51-2a7b8c9d0e1f");

    private static readonly KeyChord F13 = new(VirtualKeys.F13);

    [Fact]
    public void A_quick_chat_keeps_what_it_was_given()
    {
        var chat = QuickChat.Create(Id, "Go for it!", Channel.Team, F13, isEnabled: true, sortOrder: 3).Value;

        Assert.Equal(Id, chat.Id);
        Assert.Equal("Go for it!", chat.Message);
        Assert.Equal(Channel.Team, chat.Channel);
        Assert.Equal(F13, chat.Trigger);
        Assert.True(chat.IsEnabled);
        Assert.Equal(3, chat.SortOrder);
    }

    [Fact]
    public void The_message_is_trimmed_and_accents_are_composed()
    {
        var chat = QuickChat.Create(Id, "  Cafe\u0301 ole\u0301! \t", Channel.All, null, true, 0).Value;

        Assert.Equal("Caf\u00E9 ol\u00E9!", chat.Message);
    }

    [Fact]
    public void TidyMessage_trims_and_composes_accents_like_a_saved_chat()
    {
        const string typed = "  Cafe\u0301 ole\u0301! \t";

        Assert.Equal("Caf\u00E9 ol\u00E9!", QuickChat.TidyMessage(typed));
        Assert.Equal(QuickChat.Create(Id, typed, Channel.All, null, true, 0).Value.Message, QuickChat.TidyMessage(typed));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void A_blank_message_is_rejected(string message)
    {
        var problem = Assert.Single(QuickChat.Create(Id, message, Channel.All, null, true, 0).Problems);

        Assert.Equal(QuickChat.MessageField, problem.Field);
        Assert.Equal("Type a message.", problem.Message);
    }

    [Fact]
    public void A_message_can_be_as_long_as_the_limit_but_no_longer()
    {
        Assert.True(QuickChat.Create(Id, new string('a', QuickChat.MaxMessageLength), Channel.All, null, true, 0).IsValid);

        var problem = Assert.Single(QuickChat.Create(Id, new string('a', QuickChat.MaxMessageLength + 1), Channel.All, null, true, 0).Problems);
        Assert.Equal(QuickChat.MessageField, problem.Field);
    }

    [Fact]
    public void The_length_limit_applies_after_trimming() =>
        Assert.True(QuickChat.Create(Id, $"  {new string('a', QuickChat.MaxMessageLength)}  ", Channel.All, null, true, 0).IsValid);

    [Theory]
    [InlineData("Nice\tshot")]
    [InlineData("Nice\nshot")]
    [InlineData("Nice\u0007shot")]
    [InlineData("Nice\u200Bshot")]
    [InlineData("Nice\u2028shot")]
    public void Line_breaks_tabs_and_invisible_characters_are_rejected(string message) =>
        Assert.Equal(QuickChat.MessageField, Assert.Single(QuickChat.Create(Id, message, Channel.All, null, true, 0).Problems).Field);

    [Fact]
    public void Emoji_are_rejected() =>
        Assert.Equal(QuickChat.MessageField, Assert.Single(QuickChat.Create(Id, "GG \U0001F600", Channel.All, null, true, 0).Problems).Field);

    // Built here, not passed as theory data: test data is serialized as UTF-8, which replaces a lone surrogate.
    [Fact]
    public void A_surrogate_with_no_partner_is_rejected_rather_than_crashing()
    {
        foreach (var message in new[] { "GG " + '\uD83D', '\uDE00' + " GG" })
        {
            Assert.True(char.IsSurrogate(message, message.Length - 1) || char.IsSurrogate(message, 0));
            Assert.Equal("Emoji and similar symbols can't be typed into chat.", Assert.Single(QuickChat.CheckMessage(message)).Message);
            Assert.Equal(QuickChat.MessageField, Assert.Single(QuickChat.Create(Id, message, Channel.All, null, true, 0).Problems).Field);
        }
    }

    // Normalizing throws on U+FFFE, the only character besides a lone surrogate it refuses.
    [Fact]
    public void A_message_with_U_FFFE_is_rejected_rather_than_crashing()
    {
        const string message = "GG\uFFFEgo";

        Assert.Equal("A message can't contain line breaks, tabs or invisible characters.", Assert.Single(QuickChat.CheckMessage(message)).Message);
        Assert.Equal(QuickChat.MessageField, Assert.Single(QuickChat.Create(Id, message, Channel.All, null, true, 0).Problems).Field);
    }

    [Fact]
    public void Accents_typed_as_two_characters_are_stored_as_one() =>
        Assert.Equal("Olé", QuickChat.Create(Id, "Olé", Channel.All, null, true, 0).Value.Message);

    [Theory]
    [InlineData("What a save!")]
    [InlineData("¡Olé! Ça va? 100% <3")]
    [InlineData("gg ez... jk :)")]
    public void Ordinary_text_with_punctuation_and_accents_is_allowed(string message) =>
        Assert.Empty(QuickChat.CheckMessage(message));

    [Fact]
    public void An_undefined_channel_is_rejected() =>
        Assert.Equal(QuickChat.ChannelField, Assert.Single(QuickChat.Create(Id, "GG", (Channel)7, null, true, 0).Problems).Field);

    [Fact]
    public void The_trigger_must_be_usable_as_a_trigger()
    {
        var problem = Assert.Single(QuickChat.Create(Id, "GG", Channel.All, new KeyChord(VirtualKeys.Enter), true, 0).Problems);

        Assert.Equal(QuickChat.TriggerField, problem.Field);
    }

    [Fact]
    public void A_quick_chat_may_have_no_trigger() => Assert.Null(QuickChat.Create(Id, "GG", Channel.All, null, true, 0).Value.Trigger);

    [Fact]
    public void Every_problem_is_reported_at_once()
    {
        var problems = QuickChat.Create(Id, "", (Channel)7, new KeyChord(VirtualKeys.Escape), true, 0).Problems;

        Assert.Equal([QuickChat.MessageField, QuickChat.ChannelField, QuickChat.TriggerField], problems.Select(p => p.Field));
    }

    [Fact]
    public void An_empty_id_or_a_negative_position_is_a_programming_error()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QuickChat.Create(Guid.Empty, "GG", Channel.All, null, true, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuickChat.Create(Id, "GG", Channel.All, null, true, -1));
    }

    [Fact]
    public void The_label_is_the_message_shortened_to_forty_characters()
    {
        Assert.Equal("GG", QuickChat.Create(Id, "GG", Channel.All, null, true, 0).Value.Label);

        var label = QuickChat.Create(Id, new string('a', 100), Channel.All, null, true, 0).Value.Label;
        Assert.Equal(40, label.Length);
        Assert.EndsWith("…", label, StringComparison.Ordinal);
    }

    [Fact]
    public void Disabling_or_unbinding_changes_only_that()
    {
        var chat = QuickChat.Create(Id, "GG", Channel.Team, F13, true, 2).Value;

        var disabled = chat.WithEnabled(false);
        var unbound = chat.WithoutTrigger();

        Assert.Equal(QuickChat.Create(Id, "GG", Channel.Team, F13, false, 2).Value, disabled);
        Assert.Equal(QuickChat.Create(Id, "GG", Channel.Team, null, true, 2).Value, unbound);
    }
}
