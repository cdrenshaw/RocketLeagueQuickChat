using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Input;

public class HotkeyPlanTests
{
    private static readonly HashSet<ushort> NoneSuspended = [];
    private static readonly HotkeyBinding A13 = new(Guid.NewGuid(), TestChats.F13);
    private static readonly HotkeyBinding B14 = new(Guid.NewGuid(), TestChats.F14);
    private static readonly HotkeyBinding C15 = new(Guid.NewGuid(), TestChats.F15);

    [Fact]
    public void Bindings_include_only_enabled_chats_with_a_key()
    {
        var bound = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var off = TestChats.Chat("Off", TestChats.F14, enabled: false, sortOrder: 1);
        var keyless = TestChats.Chat("No key", sortOrder: 2);

        var bindings = HotkeyPlan.BindingsFor(Set(bound, off, keyless));

        Assert.Equal([new HotkeyBinding(bound.Id, TestChats.F13)], bindings);
    }

    [Fact]
    public void Bindings_follow_list_order()
    {
        var third = TestChats.Chat("Third", TestChats.F13, sortOrder: 7);
        var first = TestChats.Chat("First", TestChats.F14, sortOrder: 1);
        var second = TestChats.Chat("Second", TestChats.F15, sortOrder: 4);

        var bindings = HotkeyPlan.BindingsFor(Set(third, first, second));

        Assert.Equal([first.Id, second.Id, third.Id], bindings.Select(b => b.ChatId));
    }

    [Fact]
    public void A_Party_chat_without_a_Party_key_is_still_bound()
    {
        var party = TestChats.Chat("GG", TestChats.F13, Channel.Party);
        Assert.Null(ChannelKeyBindings.Default.Party);

        var bindings = HotkeyPlan.BindingsFor(Set(party));

        Assert.Equal([new HotkeyBinding(party.Id, TestChats.F13)], bindings);
    }

    [Fact]
    public void Nothing_is_desired_when_disarmed()
    {
        Assert.Empty(HotkeyPlan.Desired([A13, B14], armed: false, NoneSuspended));
        Assert.Equal([A13, B14], HotkeyPlan.Desired([A13, B14], armed: true, NoneSuspended));
    }

    [Fact]
    public void Suspended_keys_are_left_out_whatever_their_modifiers()
    {
        var ctrl13 = new HotkeyBinding(Guid.NewGuid(), new KeyChord(VirtualKeys.F13, KeyModifiers.Control));
        var shiftAlt13 = new HotkeyBinding(Guid.NewGuid(), new KeyChord(VirtualKeys.F13, KeyModifiers.Shift | KeyModifiers.Alt));

        var desired = HotkeyPlan.Desired([A13, ctrl13, B14, shiftAlt13], armed: true, new HashSet<ushort> { VirtualKeys.F13 });

        Assert.Equal([B14], desired);
    }

    [Fact]
    public void Diff_unregisters_what_is_no_longer_desired()
    {
        var changes = HotkeyPlan.Diff(desired: [A13], registered: [A13, B14, C15], failed: []);

        Assert.Equal([B14, C15], changes.Unregister);
        Assert.Empty(changes.Register);
        Assert.Empty(changes.ForgetFailed);
        Assert.False(changes.IsEmpty);
    }

    [Fact]
    public void Diff_registers_what_is_desired_and_not_registered()
    {
        var changes = HotkeyPlan.Diff(desired: [C15, A13, B14], registered: [A13], failed: []);

        Assert.Empty(changes.Unregister);
        Assert.Equal([C15, B14], changes.Register);
        Assert.Empty(changes.ForgetFailed);
    }

    [Fact]
    public void Diff_does_not_retry_a_failure_while_it_stays_desired()
    {
        var changes = HotkeyPlan.Diff(desired: [A13, B14], registered: [A13], failed: [B14]);

        Assert.True(changes.IsEmpty);
    }

    [Fact]
    public void Diff_forgets_a_failure_once_it_leaves_the_desired_set()
    {
        // The game went to the background: nothing is desired, so the refused key is forgotten...
        var disarmed = HotkeyPlan.Diff(desired: [], registered: [A13], failed: [B14]);

        Assert.Equal([A13], disarmed.Unregister);
        Assert.Empty(disarmed.Register);
        Assert.Equal([B14], disarmed.ForgetFailed);

        // ...and tried again when the game comes back.
        var rearmed = HotkeyPlan.Diff(desired: [A13, B14], registered: [], failed: []);

        Assert.Equal([A13, B14], rearmed.Register);
    }

    [Fact]
    public void A_key_moving_to_another_chat_is_unregistered_then_registered()
    {
        var moved = new HotkeyBinding(Guid.NewGuid(), TestChats.F13);

        var changes = HotkeyPlan.Diff(desired: [moved], registered: [A13], failed: []);

        Assert.Equal([A13], changes.Unregister);
        Assert.Equal([moved], changes.Register);
    }

    [Fact]
    public void Nothing_changes_when_desired_equals_registered()
    {
        var changes = HotkeyPlan.Diff(desired: [A13, B14], registered: [B14, A13], failed: []);

        Assert.True(changes.IsEmpty);
        Assert.Empty(changes.Unregister);
        Assert.Empty(changes.Register);
        Assert.Empty(changes.ForgetFailed);
    }

    private static QuickChatSet Set(params QuickChat[] chats) => QuickChatSet.Create(chats, ChannelKeyBindings.Default).Value;
}
