using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Domain.Tests.Chats;

public class ChannelKeyBindingsTests
{
    private const ushort U = VirtualKeys.U;

    [Fact]
    public void By_default_T_opens_All_chat_Y_opens_Team_chat_and_Party_chat_has_no_key()
    {
        var keys = ChannelKeyBindings.Default;

        Assert.Equal(VirtualKeys.T, keys.KeyFor(Channel.All));
        Assert.Equal(VirtualKeys.Y, keys.KeyFor(Channel.Team));
        Assert.Null(keys.KeyFor(Channel.Party));
    }

    [Fact]
    public void The_Party_key_is_optional() => Assert.True(ChannelKeyBindings.Create(VirtualKeys.T, VirtualKeys.Y, null).IsValid);

    [Fact]
    public void Each_key_maps_back_to_its_chat()
    {
        var keys = ChannelKeyBindings.Create(VirtualKeys.T, VirtualKeys.Y, U).Value;

        Assert.Equal(Channel.All, keys.ChannelOf(VirtualKeys.T));
        Assert.Equal(Channel.Team, keys.ChannelOf(VirtualKeys.Y));
        Assert.Equal(Channel.Party, keys.ChannelOf(U));
        Assert.Null(keys.ChannelOf(VirtualKeys.F13));
    }

    [Fact]
    public void A_key_with_no_chat_maps_to_none_even_when_Party_has_no_key() =>
        Assert.Null(ChannelKeyBindings.Default.ChannelOf(U));

    [Theory]
    [InlineData(VirtualKeys.T, VirtualKeys.T, null, ChannelKeyBindings.TeamField)]
    [InlineData(VirtualKeys.T, VirtualKeys.Y, VirtualKeys.T, ChannelKeyBindings.PartyField)]
    [InlineData(VirtualKeys.T, VirtualKeys.Y, VirtualKeys.Y, ChannelKeyBindings.PartyField)]
    public void Two_chats_cannot_share_a_key(ushort all, ushort team, ushort? party, string field)
    {
        var outcome = ChannelKeyBindings.Create(all, team, party);

        Assert.Equal(field, Assert.Single(outcome.Problems).Field);
    }

    [Theory]
    [InlineData((ushort)0x00)]
    [InlineData((ushort)0x02)]
    [InlineData(VirtualKeys.Shift)]
    [InlineData(VirtualKeys.LeftControl)]
    [InlineData(VirtualKeys.RightWindows)]
    [InlineData(VirtualKeys.CapsLock)]
    [InlineData(VirtualKeys.PrintScreen)]
    [InlineData(VirtualKeys.Pause)]
    [InlineData(VirtualKeys.Enter)]
    [InlineData(VirtualKeys.Escape)]
    [InlineData(VirtualKeys.End)]
    public void A_chat_key_cannot_be_a_modifier_a_lock_key_a_key_Windows_handles_or_a_key_typing_presses(ushort key)
    {
        Assert.Equal(ChannelKeyBindings.AllField, Assert.Single(ChannelKeyBindings.Create(key, VirtualKeys.Y, null).Problems).Field);
        Assert.Equal(ChannelKeyBindings.TeamField, Assert.Single(ChannelKeyBindings.Create(VirtualKeys.T, key, null).Problems).Field);
        Assert.Equal(ChannelKeyBindings.PartyField, Assert.Single(ChannelKeyBindings.Create(VirtualKeys.T, VirtualKeys.Y, key).Problems).Field);
    }

    [Fact]
    public void End_cannot_open_chat_because_long_messages_press_it() =>
        Assert.Equal(
            "RL Quick Chat presses End to keep long messages in order, so End can't open chat.",
            Assert.Single(ChannelKeyBindings.Create(VirtualKeys.End, VirtualKeys.Y, null).Problems).Message);

    [Theory]
    [InlineData(Channel.All, ChannelKeyBindings.AllField)]
    [InlineData(Channel.Team, ChannelKeyBindings.TeamField)]
    [InlineData(Channel.Party, ChannelKeyBindings.PartyField)]
    public void Each_chat_has_its_own_field(Channel channel, string field) => Assert.Equal(field, ChannelKeyBindings.FieldFor(channel));
}
