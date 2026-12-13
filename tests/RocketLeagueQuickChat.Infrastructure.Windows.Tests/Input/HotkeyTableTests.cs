using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;
using static RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support.TestBindings;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Input;

public sealed class HotkeyTableTests
{
    private readonly FakeHotkeyRegistrar registrar = new();
    private readonly FakeKeyboard keyboard = new();
    private readonly ListLogger<HotkeyTable> logger = new();
    private readonly HotkeyTable table;

    public HotkeyTableTests() => table = new HotkeyTable(registrar, keyboard, logger);

    [Fact]
    public void Nothing_is_registered_until_the_rule_is_armed()
    {
        table.SetBindings([Bind(1, F13)]);

        _ = table.Reconcile(gameInFront: true);
        Assert.Equal((ArmingVerdict.SetupNotFinished, 0), (table.Status.Verdict, table.Status.Registered));

        table.SetArmingInputs(InGame);
        _ = table.Reconcile(gameInFront: false);
        Assert.Equal(ArmingVerdict.GameNotInFront, table.Status.Verdict);
        Assert.Empty(registrar.Log);

        _ = table.Reconcile(gameInFront: true);
        Assert.Equal(["+1 F13"], registrar.Log);
        Assert.Equal((ArmingVerdict.Armed, 1), (table.Status.Verdict, table.Status.Registered));
    }

    [Fact]
    public void Every_hotkey_goes_when_the_game_leaves_the_front()
    {
        Arm(Bind(1, F13), Bind(2, F14));

        _ = table.Reconcile(gameInFront: false);

        Assert.Empty(registrar.Held);
        Assert.Equal(0, table.Status.Registered);
    }

    // A trigger that's a typing key has to reach the message box, and nothing is ever typed into our own window.
    [Fact]
    public void Nothing_is_registered_while_our_own_window_is_in_front_even_when_listening_everywhere()
    {
        table.SetArmingInputs(Everywhere);
        table.SetBindings([Bind(1, F13)]);
        _ = table.Reconcile(gameInFront: false);
        Assert.Equal((ArmingVerdict.ListeningEverywhere, 1), (table.Status.Verdict, table.Status.Registered));

        _ = table.Reconcile(gameInFront: false, ownWindowInFront: true);
        Assert.Empty(registrar.Held);
        Assert.Equal((ArmingVerdict.ListeningEverywhere, 0), (table.Status.Verdict, table.Status.Registered));

        _ = table.Reconcile(gameInFront: false);
        Assert.Equal([F13], registrar.Held.Values);
    }

    // The player reads that another app has the key, closes that app, and comes back.
    [Fact]
    public void A_refused_chord_is_asked_for_again_after_our_own_window_was_in_front()
    {
        registrar.HoldElsewhere(F13);
        table.SetArmingInputs(Everywhere);
        table.SetBindings([Bind(1, F13)]);
        _ = table.Reconcile(gameInFront: false);
        Assert.Single(table.Status.Failed);

        registrar.ReleaseElsewhere(F13);
        _ = table.Reconcile(gameInFront: false, ownWindowInFront: true);
        Assert.Empty(table.Status.Failed);

        Assert.Empty(table.Reconcile(gameInFront: false));
        Assert.Equal([F13], registrar.Held.Values);
    }

    [Fact]
    public void A_chord_moving_between_quick_chats_is_freed_first()
    {
        Arm(Bind(1, F13));

        table.SetBindings([Bind(2, F13)]);
        var failures = table.Reconcile(gameInFront: true);

        Assert.Empty(failures);
        Assert.Equal(["+1 F13", "-1", "+2 F13"], registrar.Log);
    }

    [Fact]
    public void A_press_queued_before_its_chord_was_unregistered_finds_nothing()
    {
        Arm(Bind(1, F13));
        var oldId = registrar.IdOf(F13);

        table.SetBindings([Bind(2, F13)]);
        _ = table.Reconcile(gameInFront: true);

        Assert.False(table.TryGetBinding(oldId, out _));
        Assert.True(table.TryGetBinding(registrar.IdOf(F13), out var binding));
        Assert.Equal(Bind(2, F13), binding);
    }

    [Fact]
    public void Ids_stay_in_the_range_for_applications_and_skip_any_still_registered()
    {
        Arm(Bind(1, F13));

        // One id each time, all the way around.
        for (var i = 0; i < HotkeyTable.MaxId; i++)
        {
            Assert.Equal(ProbeResult.Free, table.Probe(F14));
        }

        var ids = registrar.Log.Where(l => l.EndsWith(" F14", StringComparison.Ordinal)).Select(l => int.Parse(l.AsSpan(1, l.Length - 5), provider: null)).ToList();
        Assert.Equal(HotkeyTable.MaxId, ids.Max());
        Assert.Equal(2, ids.Min());
        Assert.DoesNotContain(1, ids);
        Assert.Equal(2, ids[^1]);
    }

    [Fact]
    public void A_refused_chord_is_reported_once_and_asked_for_again_only_after_it_left()
    {
        registrar.HoldElsewhere(F13);
        table.SetArmingInputs(InGame);
        table.SetBindings([Bind(1, F13), Bind(2, F14)]);

        Assert.Equal([new RegistrationFailure(Bind(1, F13), FakeHotkeyRegistrar.AlreadyRegistered)], table.Reconcile(gameInFront: true));
        Assert.Equal((1, 1), (table.Status.Registered, table.Status.Failed.Count));
        Assert.Empty(table.Reconcile(gameInFront: true));
        Assert.Single(registrar.Log, "!1 F13");

        registrar.ReleaseElsewhere(F13);
        _ = table.Reconcile(gameInFront: false);
        Assert.Empty(table.Status.Failed);
        Assert.Empty(table.Reconcile(gameInFront: true));
        Assert.Equal(2, table.Status.Registered);
    }

    [Fact]
    public void Suspending_a_key_frees_it_with_any_modifiers_and_nothing_else()
    {
        Arm(Bind(1, F13), Bind(2, CtrlF13), Bind(3, F14));

        table.Suspend([F13.Key]);
        _ = table.Reconcile(gameInFront: true);
        Assert.Equal([F14], registrar.Held.Values);

        table.ClearSuspended();
        _ = table.Reconcile(gameInFront: true);
        Assert.Equal(3, table.Status.Registered);
    }

    [Fact]
    public void A_key_that_is_down_becomes_a_hotkey_once_its_up()
    {
        keyboard.Press(F13.Key);
        Arm(Bind(1, F13), Bind(2, CtrlF13), Bind(3, F14));
        Assert.Equal([F14], registrar.Held.Values);
        Assert.True(table.IsWaitingForRelease);

        keyboard.Release(F13.Key);
        Assert.Empty(table.Reconcile(gameInFront: true));
        Assert.Equal(3, table.Status.Registered);
        Assert.False(table.IsWaitingForRelease);
    }

    [Fact]
    public void Pressing_a_hotkey_doesnt_take_it_away()
    {
        Arm(Bind(1, F13));

        keyboard.Press(F13.Key);
        _ = table.Reconcile(gameInFront: true);

        Assert.Equal(["+1 F13"], registrar.Log);
        Assert.False(table.IsWaitingForRelease);
    }

    [Fact]
    public void Nothing_waits_for_a_key_that_isnt_wanted_any_more()
    {
        keyboard.Press(F13.Key);
        Arm(Bind(1, F13));

        _ = table.Reconcile(gameInFront: false);

        Assert.False(table.IsWaitingForRelease);
    }

    [Fact]
    public void Choosing_a_key_pauses_every_hotkey()
    {
        Arm(Bind(1, F13));

        table.SetCapturing(true);
        _ = table.Reconcile(gameInFront: true);
        Assert.Equal((ArmingVerdict.CapturingKey, 0), (table.Status.Verdict, table.Status.Registered));

        table.SetCapturing(false);
        _ = table.Reconcile(gameInFront: true);
        Assert.Equal(1, table.Status.Registered);
    }

    [Fact]
    public void The_status_object_stays_the_same_while_nothing_changes()
    {
        Arm(Bind(1, F13));
        var before = table.Status;

        _ = table.Reconcile(gameInFront: true);

        Assert.Same(before, table.Status);
    }

    [Fact]
    public void The_status_follows_the_count_and_the_refused_chords_under_the_same_verdict()
    {
        registrar.HoldElsewhere(F13);
        registrar.HoldElsewhere(F14);
        table.SetArmingInputs(InGame);
        table.SetBindings([]);
        _ = table.Reconcile(gameInFront: true);
        Assert.Equal(ArmingVerdict.NoKeys, table.Status.Verdict);

        table.SetBindings([Bind(1, F13)]);
        _ = table.Reconcile(gameInFront: true);
        var first = table.Status;
        table.SetBindings([Bind(1, F14)]);
        _ = table.Reconcile(gameInFront: true);
        Assert.Equal([Bind(1, F13)], first.Failed);
        Assert.Equal([Bind(1, F14)], table.Status.Failed);

        table.SetBindings([Bind(1, F14), Bind(2, CtrlF13)]);
        _ = table.Reconcile(gameInFront: true);
        Assert.Equal(1, table.Status.Registered);
    }

    // MOD_NOREPEAT should keep the repeats back, but some seem to get through after the app has typed (ADR 0005).
    [Fact]
    public void A_held_key_counts_once_until_it_has_come_up()
    {
        Arm(Bind(1, F13), Bind(2, F14));
        keyboard.Press(F13.Key);
        Assert.True(table.IsNewPress(F13.Key));
        Assert.True(table.IsWaitingForRelease);

        _ = table.Reconcile(gameInFront: true);
        Assert.False(table.IsNewPress(F13.Key));
        Assert.True(table.IsNewPress(F14.Key));
        Assert.Equal([F13, F14], registrar.Held.Values);

        keyboard.Release(F13.Key);
        _ = table.Reconcile(gameInFront: true);
        Assert.False(table.IsWaitingForRelease);
        keyboard.Press(F13.Key);
        Assert.True(table.IsNewPress(F13.Key));
    }

    // The input thread may get to a quick tap only once it's over.
    [Fact]
    public void A_press_that_is_over_already_never_holds_back_the_next_one()
    {
        Arm(Bind(1, F13));

        Assert.True(table.IsNewPress(F13.Key));
        Assert.False(table.IsWaitingForRelease);

        keyboard.Press(F13.Key);
        Assert.True(table.IsNewPress(F13.Key));
    }

    [Fact]
    public void A_probe_lets_the_chord_go_again()
    {
        Assert.Equal(ProbeResult.Free, table.Probe(F13));
        Assert.Equal(["+1 F13", "-1"], registrar.Log);
    }

    [Fact]
    public void A_probe_finds_a_chord_another_app_holds_but_not_our_own()
    {
        registrar.HoldElsewhere(F14);
        Arm(Bind(1, F13));

        Assert.Equal(ProbeResult.InUse, table.Probe(F14));
        Assert.Equal(ProbeResult.Free, table.Probe(F13));
        Assert.Equal([F13], registrar.Held.Values);
    }

    [Fact]
    public void A_probe_of_our_own_key_with_other_modifiers_asks_Windows()
    {
        Arm(Bind(1, F13));
        registrar.HoldElsewhere(CtrlF13);

        Assert.Equal(ProbeResult.InUse, table.Probe(CtrlF13));
    }

    // It's about to be typed, so it must not become a hotkey even for the moment of a probe.
    [Fact]
    public void A_probe_never_registers_a_suspended_key()
    {
        Arm(Bind(1, F13));
        table.Suspend([F13.Key, F14.Key]);
        _ = table.Reconcile(gameInFront: true);

        Assert.Equal(ProbeResult.Free, table.Probe(F13));
        Assert.Equal(ProbeResult.Free, table.Probe(CtrlF13));
        Assert.Equal(ProbeResult.Free, table.Probe(F14));

        Assert.Equal(["+1 F13", "-1"], registrar.Log);
    }

    [Fact]
    public void A_probe_refused_for_another_reason_leaves_the_error_in_the_log()
    {
        registrar.HoldElsewhere(F13);
        Assert.Equal(ProbeResult.InUse, table.Probe(F13));
        Assert.Empty(logger.Entries);

        registrar.RegisterError = 5;
        Assert.Equal(ProbeResult.InUse, table.Probe(F14));
        Assert.Equal((4014, LogLevel.Debug), (Assert.Single(logger.Entries).EventId.Id, logger.Entries[0].Level));
    }

    [Fact]
    public void Closing_unregisters_everything_for_good()
    {
        Arm(Bind(1, F13), Bind(2, F14));

        table.Close();
        _ = table.Reconcile(gameInFront: true);

        Assert.Empty(registrar.Held);
        Assert.Same(HotkeyStatus.Initial, table.Status);
        Assert.Equal(ArmingVerdict.NotRunning, table.Status.Verdict);
        Assert.Equal(ProbeResult.Free, table.Probe(F13));
        Assert.Equal(4, registrar.Log.Count);
    }

    [Fact]
    public void A_chord_Windows_doesnt_know_any_more_is_logged_and_forgotten()
    {
        Arm(Bind(1, F13));
        registrar.UnregisterError = FakeHotkeyRegistrar.NotRegistered;

        _ = table.Reconcile(gameInFront: false);

        Assert.Equal(0, table.Status.Registered);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal((4011, LogLevel.Warning), (entry.EventId.Id, entry.Level));
    }

    // The player isn't told, because there's nothing to do about it: it's only logged.
    [Fact]
    public void A_chord_Windows_wont_let_go_is_silent_and_tried_again()
    {
        Arm(Bind(1, F13));
        var id = registrar.IdOf(F13);
        registrar.UnregisterError = 5;

        table.Suspend([F13.Key]);
        Assert.Empty(table.Reconcile(gameInFront: true));
        Assert.Equal([4011], logger.EventIds);
        Assert.False(table.SuspendedAreFree);
        Assert.False(table.TryGetBinding(id, out _));
        Assert.Equal(1, table.Status.Registered);

        registrar.UnregisterError = 0;
        Assert.Empty(table.Reconcile(gameInFront: true));
        Assert.True(table.SuspendedAreFree);
        Assert.Empty(registrar.Held);
    }

    private void Arm(params HotkeyBinding[] bindings)
    {
        table.SetArmingInputs(InGame);
        table.SetBindings(bindings);
        Assert.Empty(table.Reconcile(gameInFront: true));
    }
}
