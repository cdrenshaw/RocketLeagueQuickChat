using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Shell;

public sealed class ShellViewModelTests
{
    [Fact]
    public async Task Open_shows_the_window()
    {
        using var app = await Harness.StartAsync();

        app.Shell.OpenCommand.Execute(null);

        Assert.Equal(1, app.App.ShowCount);
    }

    [Fact]
    public async Task Exit_ends_the_app_without_showing_anything()
    {
        using var app = await Harness.StartAsync();

        await app.Shell.ExitCommand.ExecuteAsync(null);

        Assert.Equal(1, app.App.ExitCount);
        Assert.Equal(0, app.App.ShowCount);
        Assert.Equal(0, app.Dialogs.AskedCount);
    }

    [Theory]
    [InlineData(SaveChoice.Cancel, 0)]
    [InlineData(SaveChoice.Discard, 1)]
    [InlineData(SaveChoice.Save, 1)]
    public async Task Exit_with_unsaved_changes_shows_the_window_and_asks(SaveChoice answer, int exits)
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG"));
        var editor = await app.EditAsync("GG");
        editor.Message = "Well played";
        app.Dialogs.Answer = answer;

        await app.Shell.ExitCommand.ExecuteAsync(null);

        Assert.Equal(1, app.App.ShowCount);
        Assert.Equal(1, app.Dialogs.AskedCount);
        Assert.Equal(exits, app.App.ExitCount);
        Assert.Equal(answer == SaveChoice.Save ? "Well played" : "GG", Assert.Single(app.Stored).Message);
    }

    [Fact]
    public async Task Coming_back_reads_the_keyboard_layout_again()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Layouts.Clear();
        app.Foreground.LastOtherWindow = TestWindows.Game;

        await app.Shell.RefreshAsync();

        Assert.Equal([TestWindows.Game.ThreadId], app.Layouts.ThreadIds);
    }

    [Fact]
    public async Task Coming_back_checks_the_keys_again()
    {
        using var app = await Harness.StartAsync(TestChats.Chat("GG", TestChats.F13));
        app.Hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;

        await app.Shell.RefreshAsync();
        Assert.Equal("Another app is using F13.", app.Card("GG").Problem);

        app.Hotkeys.ProbeResults.Clear();
        await app.Shell.RefreshAsync();
        Assert.Null(app.Card("GG").Problem);
    }
}
