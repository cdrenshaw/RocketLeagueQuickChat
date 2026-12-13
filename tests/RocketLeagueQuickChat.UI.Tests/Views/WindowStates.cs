using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Activity;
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
        ["first run"] = () => Harness.StartAsync(TestChats.Settings with { DisclosureAcceptedVersion = 0 }),
        ["empty"] = () => Harness.StartAsync(),
        ["list"] = ListAsync,
        ["adding"] = AddingAsync,
        ["editing"] = EditingAsync,
        ["not saved"] = NotSavedAsync,
        ["nothing typed"] = NothingTypedAsync,
        ["after a delete"] = AfterDeleteAsync,
    };

    public static IEnumerable<string> Names => All.Keys;

    public static Task<Harness> StartAsync(string name) => All[name]();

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

    private static async Task<Harness> AfterDeleteAsync()
    {
        var app = await Harness.StartAsync(TestChats.Chat("GG go!", TestChats.F13), TestChats.Chat("Nice shot!", sortOrder: 1));
        await app.Card("GG go!").DeleteCommand.ExecuteAsync(null);
        app.Hotkeys.RaiseStatus(new HotkeyStatus(ArmingVerdict.SwitchedOff, 0, []));
        app.Ui.Run();
        return app;
    }
}
