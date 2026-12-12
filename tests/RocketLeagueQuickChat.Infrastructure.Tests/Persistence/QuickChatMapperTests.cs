using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Persistence;

public sealed class QuickChatMapperTests
{
    private const string StoredId = "0F8FAD5B-D9CB-469F-A165-70867728950E";
    private const long Team = 1;
    private const KeyModifiers AllModifiers = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift;

    public static TheoryData<Channel, KeyModifiers?, bool, int> Chats
    {
        get
        {
            var data = new TheoryData<Channel, KeyModifiers?, bool, int>();
            foreach (var channel in Enum.GetValues<Channel>())
            {
                foreach (var modifiers in new KeyModifiers?[] { null, KeyModifiers.None, AllModifiers })
                {
                    foreach (var isEnabled in new[] { true, false })
                    {
                        foreach (var sortOrder in new[] { 0, int.MaxValue })
                        {
                            data.Add(channel, modifiers, isEnabled, sortOrder);
                        }
                    }
                }
            }

            return data;
        }
    }

    public static TheoryData<string, long, long, string> RowsNoQuickChatCanHave => new()
    {
        { StoredId.ToLowerInvariant(), Team, 0, "GG" },
        { "not-a-guid", Team, 0, "GG" },
        { "00000000-0000-0000-0000-000000000000", Team, 0, "GG" },
        { StoredId, 3, 0, "GG" },
        { StoredId, -1, 0, "GG" },
        { StoredId, Team, -1, "GG" },
        { StoredId, Team, int.MaxValue + 1L, "GG" },
        { StoredId, Team, 0, "" },
        { StoredId, Team, 0, new string('a', QuickChat.MaxMessageLength + 1) },
        { StoredId, Team, 0, "G\tG" },
        { StoredId, Team, 0, "G\uFFFEG" },
    };

    [Theory]
    [MemberData(nameof(Chats))]
    public void A_chat_maps_to_a_row_and_back_unchanged(Channel channel, KeyModifiers? modifiers, bool isEnabled, int sortOrder)
    {
        KeyChord? trigger = modifiers is { } held ? new KeyChord(VirtualKeys.F13, held) : null;
        var chat = QuickChat.Create(Guid.NewGuid(), "GG", channel, trigger, isEnabled, sortOrder).Value;

        var row = QuickChatMapper.ToRow(chat);
        var stored = QuickChatMapper.FromRow(row);

        Assert.Equal(StoredCodes.IdText(chat.Id), row.Id);
        Assert.Equal(chat, stored.Chat);
        Assert.False(stored.TriggerDropped);
    }

    [Theory]
    [MemberData(nameof(RowsNoQuickChatCanHave))]
    public void A_row_no_quick_chat_can_have_is_unreadable(string id, long channel, long sortOrder, string message)
    {
        var row = new QuickChatRow
        {
            Id = id,
            Message = message,
            Channel = channel,
            Trigger = new KeyChord(VirtualKeys.F13).Pack(),
            IsEnabled = true,
            SortOrder = sortOrder,
        };

        var stored = QuickChatMapper.FromRow(row);

        Assert.Null(stored.Chat);
        Assert.False(stored.TriggerDropped);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(8L << 16)]
    public void A_trigger_that_cannot_unpack_is_dropped_and_the_chat_kept(long trigger)
    {
        Assert.False(KeyChord.TryUnpack(trigger, out _));

        var stored = QuickChatMapper.FromRow(Row(trigger));

        Assert.Equal(Expected(), stored.Chat);
        Assert.True(stored.TriggerDropped);
    }

    [Fact]
    public void A_trigger_that_breaks_a_current_rule_is_dropped_and_the_chat_kept()
    {
        // KeyChord.CheckAsTrigger refuses F12 ("Windows reserves F12 for debuggers"). If that changes, pick a key it refuses.
        var refused = new KeyChord(VirtualKeys.F12);
        Assert.NotEmpty(refused.CheckAsTrigger(QuickChat.TriggerField));

        var stored = QuickChatMapper.FromRow(Row(refused.Pack()));

        Assert.Equal(Expected(), stored.Chat);
        Assert.True(stored.TriggerDropped);
    }

    private static QuickChatRow Row(long trigger) => new()
    {
        Id = StoredId,
        Message = "GG",
        Channel = Team,
        Trigger = trigger,
        IsEnabled = true,
        SortOrder = 3,
    };

    private static QuickChat Expected() => QuickChat.Create(Guid.Parse(StoredId), "GG", Channel.Team, null, isEnabled: true, sortOrder: 3).Value;
}
