using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Chats;

public sealed class QuickChatOverviewTests
{
    [Fact]
    public async Task Each_problem_has_its_words()
    {
        using var app = await Harness.StartAsync(
            TestChats.Chat("Fine", TestChats.F13),
            TestChats.Chat("Held", TestChats.F14),
            TestChats.Chat("Party on", TestChats.F15, Channel.Party),
            TestChats.Chat("Olé"),
            TestChats.Chat("No key"));
        app.Hotkeys.ProbeResults[TestChats.F14] = ProbeResult.InUse;

        await app.Overview.CheckKeysAsync();

        Assert.Equal(
            [null, "Another app is using F14.", "Party chat has no key yet.", "Your keyboard layout (US) can't type 'é'.", null],
            InOrder(app, "Fine", "Held", "Party on", "Olé", "No key"));
        Assert.Equal(new ChatReadiness(1, 4), app.Overview.Readiness);
    }

    [Fact]
    public async Task A_key_another_app_holds_comes_first()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("Olé", TestChats.F13, Channel.Party));
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;

        await app.Overview.CheckKeysAsync();

        Assert.Equal("Another app is using F13.", app.Card("Olé").Problem);
    }

    [Fact]
    public async Task Quick_chats_turned_off_are_neither_ready_nor_in_need()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("Off", TestChats.F13, enabled: false), TestChats.Chat("Off too", enabled: false));

        Assert.Equal(default, app.Overview.Readiness);
    }

    [Fact]
    public async Task Changed_keys_are_checked_without_being_asked()
    {
        using var app = await Harness.StartAsync();
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;

        _ = await app.Service.SaveAsync(new QuickChatDraft(null, "GG", Channel.All, TestChats.F13), Harness.Token);
        app.Ui.Run();

        Assert.Equal("Another app is using F13.", app.Card("GG").Problem);
    }

    [Fact]
    public async Task A_change_that_touches_no_key_checks_none()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        await app.Overview.CheckKeysAsync();
        var probes = app.Hotkeys.ProbeCount;

        _ = await app.Settings.SetEnabledAsync(false, Harness.Token);
        app.Ui.Run();

        Assert.Equal(probes, app.Hotkeys.ProbeCount);
    }

    [Fact]
    public async Task An_answer_about_a_key_the_quick_chat_no_longer_has_is_not_held_against_it()
    {
        var chat = TestChats.Chat("GG", TestChats.F13);
        using var app = await Harness.StartAsync(chat);
        List<string> problems = [];
        var card = app.Card("GG");
        card.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(QuickChatCardViewModel.Problem) && card.Problem is { } problem)
            {
                problems.Add(problem);
            }
        };
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        app.Hotkeys.ProbeGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var check = app.Overview.CheckKeysAsync();

        // The save probes its key too, so it isn't done before the gate opens. What it publishes is what counts here.
        var save = app.Service.SaveAsync(new QuickChatDraft(chat.Id, "GG", Channel.All, TestChats.F14), Harness.Token);
        while (app.Ui.Pending == 0)
        {
            await Task.Delay(1, Harness.Token);
        }

        app.Ui.Run();
        app.Hotkeys.ProbeGate.SetResult();
        await check;
        _ = await save;
        app.Ui.Run();

        Assert.Equal("F14", card.KeyText);
        Assert.Empty(problems);
    }

    [Fact]
    public async Task Asking_during_a_check_makes_one_more_follow_it()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Hotkeys.ProbeGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = app.Overview.CheckKeysAsync();
        var second = app.Overview.CheckKeysAsync();
        var third = app.Overview.CheckKeysAsync();
        Assert.Equal(1, app.Hotkeys.ProbeCount);

        app.Hotkeys.ProbeGate.SetResult();
        await Task.WhenAll(first, second, third);
        Assert.Equal(2, app.Hotkeys.ProbeCount);
    }

    [Fact]
    public async Task A_check_that_fails_is_logged_and_changes_nothing()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        await app.Overview.CheckKeysAsync();

        app.Hotkeys.ProbeFailure = new InvalidOperationException("The input thread is gone.");
        await app.Overview.CheckKeysAsync();
        app.Overview.Refresh();
        Assert.Equal([5002], app.OverviewLog.EventIds);
        Assert.NotNull(app.Card("GG").Problem);

        // And the next one still runs.
        app.Hotkeys.ProbeFailure = null;
        app.Hotkeys.ProbeResults.Clear();
        await app.Overview.CheckKeysAsync();
        Assert.Null(app.Card("GG").Problem);
    }

    [Fact]
    public async Task Messages_are_judged_by_the_games_layout_if_the_player_came_from_it()
    {
        using var app = await Harness.StartAsync();
        app.Layouts.Clear();

        app.Overview.Refresh();
        app.Foreground.LastOtherWindow = TestWindows.Game;
        app.Overview.Refresh();
        app.Foreground.LastOtherWindow = TestWindows.Notepad;
        app.Overview.Refresh();

        Assert.Equal([0u, TestWindows.Game.ThreadId, 0u], app.Layouts.ThreadIds);
    }

    private static string?[] InOrder(Harness app, params string[] messages) => [.. messages.Select(m => app.Card(m).Problem)];
}
