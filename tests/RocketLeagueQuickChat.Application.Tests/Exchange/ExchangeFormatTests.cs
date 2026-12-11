using System.Globalization;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Exchange;

public class ExchangeFormatTests
{
    private static readonly Guid Id = Guid.Parse("0e6a3d9f-1b7c-4f52-8d3e-5a9b2c7d1e40");

    [Fact]
    public void Channel_names_are_lowercase_all_team_and_party() =>
        Assert.Equal(["all", "team", "party"], Enum.GetValues<Channel>().Select(ExchangeFormat.ChannelName));

    [Theory]
    [InlineData(" Team ", Channel.Team)]
    [InlineData("PARTY", Channel.Party)]
    [InlineData("all", Channel.All)]
    public void Channel_names_parse_ignoring_case_and_spaces(string name, Channel expected)
    {
        Assert.True(ExchangeFormat.TryParseChannel(name, out var channel));
        Assert.Equal(expected, channel);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("global")]
    [InlineData("1")]
    public void An_unknown_or_missing_channel_name_does_not_parse(string? name) =>
        Assert.False(ExchangeFormat.TryParseChannel(name, out _));

    [Fact]
    public void A_chat_becomes_an_item_with_its_key_name()
    {
        var bound = QuickChat.Create(Id, "GG", Channel.Team, new KeyChord(VirtualKeys.F13, KeyModifiers.Control), true, 0).Value;
        var unbound = QuickChat.Create(Id, "Nice shot!", Channel.All, null, false, 1).Value;

        Assert.Equal(new ExchangeItem("GG", "team", "Ctrl+F13", true), ExchangeFormat.ToItem(bound));
        Assert.Equal(new ExchangeItem("Nice shot!", "all", null, false), ExchangeFormat.ToItem(unbound));
    }

    [Fact]
    public void The_suggested_file_name_uses_an_invariant_date()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            // Thai uses the Buddhist calendar, so a culture-sensitive date would read 2569.
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");

            Assert.Equal("quick-chats-2026-12-11.json", ExchangeFormat.SuggestedFileName(new DateOnly(2026, 12, 11)));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
