using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Domain.Tests.Chats;

public class QuickChatSetTests
{
    private static readonly ChannelKeyBindings Keys = ChannelKeyBindings.Default;

    private static readonly KeyChord F13 = new(VirtualKeys.F13);
    private static readonly KeyChord F14 = new((ushort)(VirtualKeys.F13 + 1));

    [Fact]
    public void Chats_are_kept_in_list_order()
    {
        var set = QuickChatSet.Create([Chat("Third", sortOrder: 2), Chat("First", sortOrder: 0), Chat("Second", sortOrder: 1)], Keys).Value;

        Assert.Equal(["First", "Second", "Third"], set.Chats.Select(c => c.Message));
    }

    [Fact]
    public void Chats_with_the_same_sort_order_are_listed_by_id_however_they_arrive()
    {
        var low = QuickChat.Create(Guid.Parse("10000000-0000-0000-0000-000000000001"), "Low", Channel.All, null, true, 0).Value;
        var high = QuickChat.Create(Guid.Parse("A0000000-0000-0000-0000-000000000001"), "High", Channel.All, null, true, 0).Value;

        Assert.Equal([low, high], QuickChatSet.Create([low, high], Keys).Value.Chats);
        Assert.Equal([low, high], QuickChatSet.Create([high, low], Keys).Value.Chats);
        Assert.Equal([low, high], QuickChatSet.Empty.Save(high, Keys).Value.Save(low, Keys).Value.Chats);
    }

    [Fact]
    public void The_next_sort_order_follows_the_last_chat_and_never_wraps()
    {
        Assert.Equal(0, QuickChatSet.Empty.NextSortOrder);
        Assert.Equal(5, QuickChatSet.Create([Chat("Last", sortOrder: 4), Chat("First", sortOrder: 0)], Keys).Value.NextSortOrder);
        Assert.Equal(int.MaxValue, QuickChatSet.Create([Chat("GG", sortOrder: int.MaxValue)], Keys).Value.NextSortOrder);
    }

    [Fact]
    public void Two_chats_cannot_share_a_trigger()
    {
        var problem = Assert.Single(QuickChatSet.Create([Chat("GG", F13), Chat("Nice shot!", F13)], Keys).Problems);

        Assert.Equal(QuickChat.TriggerField, problem.Field);
        Assert.Equal("F13 is already used by \"GG\".", problem.Message);
    }

    [Fact]
    public void The_same_key_with_different_modifiers_is_a_different_trigger() =>
        Assert.True(QuickChatSet.Create([Chat("GG", F13), Chat("Nice shot!", new KeyChord(VirtualKeys.F13, KeyModifiers.Control))], Keys).IsValid);

    [Fact]
    public void Any_number_of_chats_may_have_no_trigger() =>
        Assert.True(QuickChatSet.Create([Chat("GG"), Chat("Nice shot!"), Chat("What a save!")], Keys).IsValid);

    [Fact]
    public void A_chat_key_pressed_alone_cannot_be_a_trigger()
    {
        var problem = Assert.Single(QuickChatSet.Create([Chat("GG", new KeyChord(VirtualKeys.T))], Keys).Problems);

        Assert.Equal(QuickChat.TriggerField, problem.Field);
        Assert.Equal("T opens All chat in Rocket League, so it can't also be a quick chat key.", problem.Message);
    }

    [Fact]
    public void A_chat_key_held_with_a_modifier_can_be_a_trigger() =>
        Assert.True(QuickChatSet.Create([Chat("GG", new KeyChord(VirtualKeys.T, KeyModifiers.Control))], Keys).IsValid);

    [Fact]
    public void The_Party_key_counts_only_once_it_is_set()
    {
        var u = new KeyChord(VirtualKeys.U);
        var withParty = ChannelKeyBindings.Create(VirtualKeys.T, VirtualKeys.Y, VirtualKeys.U).Value;

        Assert.True(QuickChatSet.Create([Chat("GG", u)], Keys).IsValid);
        Assert.False(QuickChatSet.Create([Chat("GG", u)], withParty).IsValid);
    }

    [Fact]
    public void A_set_holds_at_most_two_hundred_chats()
    {
        Assert.True(QuickChatSet.Create(Chats(QuickChatSet.MaxCount), Keys).IsValid);

        var problem = Assert.Single(QuickChatSet.Create(Chats(QuickChatSet.MaxCount + 1), Keys).Problems);
        Assert.Equal(QuickChatSet.ListField, problem.Field);
    }

    [Fact]
    public void The_same_chat_twice_is_a_programming_error()
    {
        var chat = Chat("GG");

        Assert.Throws<ArgumentException>(() => QuickChatSet.Create([chat, chat], Keys));
    }

    [Fact]
    public void Saving_a_new_chat_adds_it()
    {
        var set = QuickChatSet.Empty.Save(Chat("GG", F13), Keys).Value.Save(Chat("Nice shot!", F14, sortOrder: 1), Keys).Value;

        Assert.Equal(["GG", "Nice shot!"], set.Chats.Select(c => c.Message));
    }

    [Fact]
    public void Saving_a_chat_again_replaces_it_and_it_may_keep_its_own_trigger()
    {
        var original = Chat("GG", F13);
        var set = QuickChatSet.Empty.Save(original, Keys).Value;

        var edited = QuickChat.Create(original.Id, "Good game!", Channel.All, F13, true, 0).Value;
        var saved = set.Save(edited, Keys).Value;

        Assert.Equal("Good game!", Assert.Single(saved.Chats).Message);
    }

    [Fact]
    public void Saving_a_chat_with_another_chats_trigger_is_rejected_and_names_that_chat()
    {
        var set = QuickChatSet.Empty.Save(Chat("GG", F13), Keys).Value;

        var problem = Assert.Single(set.Save(Chat("Nice shot!", F13), Keys).Problems);

        Assert.Equal("F13 is already used by \"GG\".", problem.Message);
    }

    [Fact]
    public void Saving_a_chat_whose_trigger_is_a_chat_key_is_rejected() =>
        Assert.False(QuickChatSet.Empty.Save(Chat("GG", new KeyChord(VirtualKeys.Y)), Keys).IsValid);

    [Fact]
    public void A_full_set_rejects_a_new_chat_but_still_saves_edits()
    {
        var full = QuickChatSet.Create(Chats(QuickChatSet.MaxCount), Keys).Value;
        var first = full.Chats[0];

        Assert.Equal(QuickChatSet.ListField, Assert.Single(full.Save(Chat("One more"), Keys).Problems).Field);
        Assert.True(full.Save(first.WithEnabled(false), Keys).IsValid);
    }

    [Fact]
    public void Saving_or_removing_leaves_the_original_set_unchanged()
    {
        var set = QuickChatSet.Empty.Save(Chat("GG"), Keys).Value;

        var added = set.Save(Chat("Nice shot!"), Keys).Value;
        var removed = set.Remove(set.Chats[0].Id);

        Assert.Single(set.Chats);
        Assert.Equal(2, added.Chats.Count);
        Assert.Empty(removed.Chats);
    }

    [Fact]
    public void Removing_an_unknown_chat_changes_nothing()
    {
        var set = QuickChatSet.Empty.Save(Chat("GG"), Keys).Value;

        Assert.Same(set, set.Remove(Guid.NewGuid()));
    }

    [Fact]
    public void A_trigger_conflict_ignores_the_chat_being_edited()
    {
        var chat = Chat("GG", F13);
        var set = QuickChatSet.Empty.Save(chat, Keys).Value;

        Assert.Null(set.TriggerConflict(F13, chat.Id, Keys));
        Assert.NotNull(set.TriggerConflict(F13, null, Keys));
        Assert.Null(set.TriggerConflict(F14, null, Keys));
    }

    [Fact]
    public void Chats_are_found_by_id_and_by_trigger()
    {
        var chat = Chat("GG", F13);
        var set = QuickChatSet.Empty.Save(chat, Keys).Value;

        Assert.Equal(chat, set.Find(chat.Id));
        Assert.Equal(chat, set.FindByTrigger(F13));
        Assert.Null(set.FindByTrigger(F14));
    }

    // The rule from the other side: a chat key can't change to a key a quick chat already uses alone.
    [Fact]
    public void Changing_a_chat_key_to_a_quick_chats_trigger_is_rejected_and_names_that_chat()
    {
        var set = QuickChatSet.Empty.Save(Chat("GG", new KeyChord(VirtualKeys.U)), Keys).Value;
        var keys = ChannelKeyBindings.Create(VirtualKeys.T, VirtualKeys.Y, VirtualKeys.U).Value;

        var problem = Assert.Single(set.CheckChannelKeys(keys));

        Assert.Equal(ChannelKeyBindings.PartyField, problem.Field);
        Assert.Equal("The quick chat \"GG\" uses U. Give it a different key first.", problem.Message);
    }

    [Fact]
    public void Changing_a_chat_key_to_a_key_quick_chats_use_only_with_modifiers_is_allowed()
    {
        var set = QuickChatSet.Empty.Save(Chat("GG", new KeyChord(VirtualKeys.U, KeyModifiers.Control)), Keys).Value;
        var keys = ChannelKeyBindings.Create(VirtualKeys.U, VirtualKeys.Y, null).Value;

        Assert.Empty(set.CheckChannelKeys(keys));
    }

    private static QuickChat Chat(string message, KeyChord? trigger = null, int sortOrder = 0) =>
        QuickChat.Create(Guid.NewGuid(), message, Channel.All, trigger, true, sortOrder).Value;

    private static IEnumerable<QuickChat> Chats(int count) =>
        Enumerable.Range(0, count).Select(i => Chat($"Chat {i}", sortOrder: i));
}
