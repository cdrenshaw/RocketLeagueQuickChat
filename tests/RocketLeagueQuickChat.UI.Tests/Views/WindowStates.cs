using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Application.Engine;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.UI.Tests.Views;

/// <summary>Everything the window can show, a few things at a time.</summary>
internal static class WindowStates
{
    private static readonly Dictionary<string, Func<Task<Harness>>> All = new(StringComparer.Ordinal)
    {
        ["first run"] = FirstRunAsync,
        ["empty"] = () => Harness.StartAsync(),
        ["list"] = ListAsync,
        ["adding"] = AddingAsync,
        ["editing"] = EditingAsync,
        ["not saved"] = NotSavedAsync,
        ["nothing typed"] = NothingTypedAsync,
        ["after a delete"] = AfterDeleteAsync,
        ["no Party key"] = NoPartyKeyAsync,
        ["settings"] = SettingsAsync,
        ["settings with problems"] = SettingsWithProblemsAsync,
        ["update ready"] = UpdateReadyAsync,
    };

    public static IEnumerable<string> Names => All.Keys;

    public static Task<Harness> StartAsync(string name) => All[name]();

    private static async Task<Harness> FirstRunAsync()
    {
        var app = await Harness.StartAsync(TestChats.Settings with { DisclosureAcceptedVersion = 0 });
        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.SetupNotFinished, 0, []));
        app.Ui.Run();
        return app;
    }

    private static async Task<Harness> ListAsync()
    {
        var app = await Harness.StartAsync(
            TestChats.Settings with { OnlyWhenGameFocused = false },
            TestChats.Chat("GG go!", TestChats.F13, sortOrder: 0),
            TestChats.Chat("Nice shot!", TestChats.F14, Channel.Team, sortOrder: 1),
            TestChats.Chat("Jolly good", channel: Channel.Party, enabled: false, sortOrder: 2),
            TestChats.Chat(new string('W', QuickChat.MaxMessageLength), TestChats.F15, sortOrder: 3));
        app.Hotkeys.ProbeResults[TestChats.F14] = ProbeResult.InUse;
        await app.Overview.CheckKeysAsync();
        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.ListeningEverywhere, 3, []));
        app.Typing.Begin(new TypingRun(Guid.NewGuid(), "GG go!", Channel.All));
        foreach (var kind in Enum.GetValues<ActivityKind>())
        {
            _ = app.Feed.Record(kind, $"{kind} \"GG go!\"");
        }

        app.Ui.Run();
        return app;
    }

    private static async Task<Harness> AddingAsync()
    {
        var app = await Harness.StartAsync(TestChats.Chat("GG go!", TestChats.F13));
        var editor = await app.AddAsync();
        editor.Key.StartCommand.Execute(null);
        editor.Key.ShowHeld(KeyModifiers.Control);
        return app;
    }

    private static async Task<Harness> EditingAsync()
    {
        var app = await Harness.StartAsync(TestChats.Chat("GG go!", TestChats.F13), TestChats.Chat("Nice shot!", sortOrder: 1));
        _ = await app.EditAsync("GG go!");
        return app;
    }

    /// <summary>Saving failed, the chat has no key yet, and the key just tried is taken. It still listens for another.</summary>
    private static async Task<Harness> NotSavedAsync()
    {
        var app = await Harness.StartAsync(TestChats.Chat("GG go!", TestChats.F13), TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 1));
        var editor = await app.EditAsync("GG go!");
        editor.Channel = Channel.Party;
        app.Repository.FailNext(new UserFacingException("The disk is full."));
        await editor.SaveCommand.ExecuteAsync(null);
        editor.Key.StartCommand.Execute(null);
        editor.Key.Press(TestChats.F14.Key, KeyModifiers.None, isWindowsKeyDown: false);
        return app;
    }

    /// <summary>The message is missing, and there is a notice about something else.</summary>
    private static async Task<Harness> NothingTypedAsync()
    {
        var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        await editor.SaveCommand.ExecuteAsync(null);
        app.Notice.ShowProblem("The disk is full.");
        return app;
    }

    private static async Task<Harness> NoPartyKeyAsync()
    {
        var app = await Harness.StartAsync(TestChats.Chat("GG go!", TestChats.F13));
        (await app.EditAsync("GG go!")).Channel = Channel.Party;
        return app;
    }

    private static async Task<Harness> SettingsAsync()
    {
        var app = await Harness.StartAsync(TestChats.Chat("GG go!", TestChats.F13));
        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.GameNotInFront, 0, []));
        app.Foreground.LastOtherWindow = TestWindows.Game;
        app.Foreground.SwitchTo(TestWindows.Self);
        app.Ui.Run();
        app.Shell.ShowSettingsCommand.Execute(null);
        return app;
    }

    /// <summary>Whatever can be wrong is, a key is being picked, and an editor waits on the other page.</summary>
    private static async Task<Harness> SettingsWithProblemsAsync()
    {
        var app = await Harness.StartAsync(TestChats.Settings with { OnlyWhenGameFocused = false }, TestChats.Chat("GG go!", TestChats.F13));
        _ = await app.EditAsync("GG go!");
        app.Autostart.State = AutostartState.DisabledInTaskManager;
        app.Foreground.LastOtherWindow = TestWindows.Notepad;
        app.Foreground.SwitchTo(TestWindows.Self);
        app.Ui.Run();
        await app.Shell.RefreshAsync();
        app.Shell.ShowSettingsCommand.Execute(null);

        var page = app.Page;
        foreach (var (setting, text) in new[]
        {
            (page.Typing.ChatOpenWait, "fast"),
            (page.Typing.BatchPause, "5000"),
            (page.GameDetection.ProcessName, "RocketLeague"),
            (page.GameDetection.TitlePrefix, new string('W', 300)),
        })
        {
            setting.Text = text;
            await setting.CommitCommand.ExecuteAsync(null);
        }

        var party = page.ChatKeys.Keys[2].Recorder;
        party.StartCommand.Execute(null);
        party.Press(TestChats.F13.Key, KeyModifiers.None, isWindowsKeyDown: false);
        return app;
    }

    private static async Task<Harness> UpdateReadyAsync()
    {
        var app = await Harness.StartAsync(updates => updates.ReadyVersion = "2.0.0-rc.1", TestChats.Chat("GG go!", TestChats.F13));
        app.Shell.ShowSettingsCommand.Execute(null);
        return app;
    }

    private static async Task<Harness> AfterDeleteAsync()
    {
        var app = await Harness.StartAsync(TestChats.Chat("GG go!", TestChats.F13), TestChats.Chat("Nice shot!", sortOrder: 1));
        await app.Card("GG go!").DeleteCommand.ExecuteAsync(null);
        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.SwitchedOff, 0, []));
        app.Ui.Run();
        return app;
    }
}
